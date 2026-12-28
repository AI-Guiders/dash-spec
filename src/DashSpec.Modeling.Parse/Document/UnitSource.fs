namespace DashSpec.Modeling.Parse.Document

open System
open System.IO
open System.Reflection
open System.Text.RegularExpressions
open AIGuiders.Platform.Modeling.Paths

/// <summary>Unit files (language/syntax/single-unit-file-type): one unit per file, `module &lt;kind&gt; &lt;id&gt;`, header lines `namespace` and `import` directly after it (language/document/import-namespaces).</summary>
module UnitSource =

    let private namespaceLine = Regex(@"^\s*namespace\s+([A-Za-z_][\w.]*)\s*$", RegexOptions.Compiled)

    let private isHeaderLine (line: string) =
        let trimmed = line.Trim()

        trimmed = ""
        || trimmed.StartsWith("namespace ", StringComparison.Ordinal)
        || trimmed.StartsWith("import ", StringComparison.Ordinal)
        || trimmed.StartsWith("from ", StringComparison.Ordinal)

    let private moduleIndex (lines: string[]) =
        lines |> Array.tryFindIndex (fun line -> line.TrimStart().StartsWith("module ", StringComparison.Ordinal))

    /// Header lines follow the `module` line. Unit parsers see them as blanks of equal length, so offsets stay put.
    let blankHeader (text: string) =
        let lines = text.Split('\n')

        match moduleIndex lines with
        | None -> text
        | Some start ->
            let headerEnd =
                start + 1 + (lines |> Array.skip (start + 1) |> Array.takeWhile isHeaderLine |> Array.length)

            lines
            |> Array.mapi (fun index line -> if index > start && index < headerEnd then String.replicate line.Length " " else line)
            |> String.concat "\n"

    /// Embedded units (stdlib, language/document/file-includes-and-stdlib): product content ships inside the assembly and
    /// is registered here by the owner (Execution.Core reads its manifest — well-known
    /// logical names <c>stdlib/&lt;folder&gt;/&lt;name&gt;.ds</c> are the unit paths). Registered
    /// units flow through the same pipeline as files on disk; the registry stores RAW
    /// text — headers are blanked per-read (same as files).
    let private embeddedUnits = System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)

    let private normalizeKey (path: string) = (LogicalPath.Create path).Value

    let registerEmbeddedUnits (units: seq<string * string>) =
        for (path, text) in units do
            embeddedUnits.[normalizeKey path] <- text

    let embeddedUnitPaths () : string list = List.ofSeq embeddedUnits.Keys

    /// <summary>True when the unit comes from an embedded source (stdlib or a plugin resource), not from a file on disk.</summary>
    let isEmbedded (path: string) = embeddedUnits.ContainsKey(normalizeKey path)

    let existsUnit (path: string) = embeddedUnits.ContainsKey(normalizeKey path) || File.Exists path

    /// Raw unit text (header intact) — for index/metadata reads; parsers get readUnit.
    let tryReadRaw (path: string) =
        match embeddedUnits.TryGetValue(normalizeKey path) with
        | true, text -> Some text
        | false, _ -> if File.Exists path then Some(File.ReadAllText path) else None

    let readUnit (path: string) =
        match tryReadRaw path with
        | Some text -> text
        | None -> raise (FileNotFoundException($"module file not found: '{path}'.", path))

    /// Module id of a unit file: the third word of the `module <kind> <id>` line.
    let moduleIdOf (text: string) : string option =
        let lines = text.Split('\n')

        match moduleIndex lines with
        | None -> None
        | Some start ->
            let parts = lines.[start].Trim().Split([| ' '; '\t' |], StringSplitOptions.RemoveEmptyEntries)
            if parts.Length >= 3 then Some parts.[2] else None

    /// Unit kind keyword of a unit file (`module <kind> <id>`), or None for a mixed module (`module <name>`).
    let moduleKindOf (text: string) : string option =
        let lines = text.Split('\n')

        match moduleIndex lines with
        | None -> None
        | Some start ->
            let parts = lines.[start].Trim().Split([| ' '; '\t' |], StringSplitOptions.RemoveEmptyEntries)

            if
                parts.Length >= 2
                && DashSpec.Modeling.Core.ImportKindRegistry.isUnitKeyword parts.[1]
            then
                Some(parts.[1].ToLowerInvariant())
            else
                None

    /// Kind and id of a unit header in a C#-friendly shape: empty strings when the file declares neither.
    let tryKindAndId (text: string) : string * string =
        let lines = text.Split('\n')

        match moduleIndex lines with
        | None -> "", ""
        | Some start ->
            let parts = lines.[start].Trim().Split([| ' '; '\t' |], StringSplitOptions.RemoveEmptyEntries)

            // Raw module keyword: `host`, `catalog`, `dashboard` and `section` are module roots too,
            // so dispatch by kind must not be limited to the importable kinds.
            if parts.Length >= 3 then parts.[1].ToLowerInvariant(), parts.[2] else "", ""

    /// Namespace declared in the header of a unit file, if any.
    let namespaceOf (text: string) : string option =
        let lines = text.Split('\n')

        match moduleIndex lines with
        | None -> None
        | Some start ->
            lines
            |> Array.skip (start + 1)
            |> Array.takeWhile isHeaderLine
            |> Array.tryPick (fun line ->
                let m = namespaceLine.Match(line)
                if m.Success then Some m.Groups.[1].Value else None)

    /// Namespace shipped with the product: the stdlib folder (language/document/file-includes-and-stdlib).
    [<Literal>]
    let StandardNamespace = "DashSpec.Std"

    let mutable private stdlibRootOverride: string option = None

    let setStdlibRootForTests (path: string option) = stdlibRootOverride <- path

    let stdlibRoot () : string =
        match stdlibRootOverride with
        | Some path when not (String.IsNullOrWhiteSpace path) -> path
        | _ ->
            let assemblyDir =
                Path.GetDirectoryName(Reflection.Assembly.GetExecutingAssembly().Location)
            if not (String.IsNullOrWhiteSpace assemblyDir) then
                let nextToAssembly = Path.Combine(assemblyDir, "stdlib")
                if Directory.Exists nextToAssembly then nextToAssembly
                else
                    let dir = DirectoryInfo(AppContext.BaseDirectory)
                    let mutable current: DirectoryInfo option = Some dir
                    let mutable found = None
                    while current.IsSome && found.IsNone do
                        let d = current.Value
                        let candidate = Path.Combine(d.FullName, "stdlib")
                        if Directory.Exists candidate then
                            found <- Some candidate
                        else
                            let coreCandidate = Path.Combine(d.FullName, "src", "DashSpec.Execution.Core", "stdlib")
                            if Directory.Exists coreCandidate then
                                found <- Some coreCandidate
                            else
                                current <- if isNull d.Parent then None else Some d.Parent
                    match found with
                    | Some path -> path
                    | None -> raise (InvalidOperationException("DashSpec stdlib directory was not found."))
            else
                raise (InvalidOperationException("DashSpec stdlib directory was not found."))

namespace DashSpec.Modeling.Core

open System
open System.IO
open System.Reflection

/// <summary>Module <c>import &lt;kind&gt; from …</c> partition (language/document/import-namespaces). Loaded from <c>stdlib/units/units.ds</c>.</summary>
[<RequireQualifiedAccess>]
type ImportKind =
    | Registries
    | Defaults
    | Texts
    | Runtimes
    | Diagrams
    | Layouts
    | Presentations
    | Tooltips
    | Types
    | Flows
    | Palettes
    | Transforms
    | Sections
    | Dashboards
    | Catalogs
    | Hotkeys
    | Templates
    | Documentations
    /// <summary>A kind declared by a plugin or by the language builtins (language/document/module-kinds-by-plugins).</summary>
    | Declared of moduleKeyword: string

[<RequireQualifiedAccess>]
type UnitManifestRole =
    | Declaration
    | Consumer
    | Root

type UnitManifestEntry =
    { UnitKeyword: string
      ImportKeyword: string option
      ImportKind: ImportKind option
      Role: UnitManifestRole }

/// <summary>Single registry for unit and import keywords loaded from embedded <c>stdlib/units/units.ds</c>.</summary>
module ImportKindRegistry =

    type ImportKindDefinition =
        { Kind: ImportKind
          /// Import keyword: `import <keyword> from …`.
          Keyword: string
          /// Unit file keyword: `module <module-keyword> <id>`.
          ModuleKeyword: string }

    let private tryMapImportKind (unitKw: string) =
        match unitKw.ToLowerInvariant() with
        | "registry" -> Some ImportKind.Registries
        | "defaults" -> Some ImportKind.Defaults
        | "texts" -> Some ImportKind.Texts
        | "runtime" -> Some ImportKind.Runtimes
        | "diagram" -> Some ImportKind.Diagrams
        | "layout" -> Some ImportKind.Layouts
        | "presentation" -> Some ImportKind.Presentations
        | "tooltip" -> Some ImportKind.Tooltips
        | "types" -> Some ImportKind.Types
        | "flow" -> Some ImportKind.Flows
        | "palette" -> Some ImportKind.Palettes
        | "transform" -> Some ImportKind.Transforms
        | "section" -> Some ImportKind.Sections
        | "dashboard" -> Some ImportKind.Dashboards
        | "catalog" -> Some ImportKind.Catalogs
        | "hotkeys" -> Some ImportKind.Hotkeys
        | "template" -> Some ImportKind.Templates
        | "documentation" -> Some ImportKind.Documentations
        | other -> Some(ImportKind.Declared other)

    let private parseRole (raw: string) =
        match raw.Trim().ToLowerInvariant() with
        | "declaration" -> UnitManifestRole.Declaration
        | "root" -> UnitManifestRole.Root
        | _ -> UnitManifestRole.Consumer

    let unitManifest : UnitManifestEntry[] =
        let assembly = Assembly.GetExecutingAssembly()
        use stream = assembly.GetManifestResourceStream("stdlib/units/units.ds")
        if isNull stream then
            [||]
        else
            use reader = new StreamReader(stream)
            let lines =
                reader.ReadToEnd().Split([| '\r'; '\n' |], StringSplitOptions.RemoveEmptyEntries)
                |> Array.map (fun l -> l.Trim())
                |> Array.filter (fun l -> l.StartsWith('|'))

            if lines.Length <= 1 then
                [||]
            else
                lines.[1..]
                |> Array.choose (fun line ->
                    let cells = line.Split('|', StringSplitOptions.RemoveEmptyEntries ||| StringSplitOptions.TrimEntries)
                    if cells.Length >= 3 && not (cells.[0] |> Seq.forall (fun c -> c = '-')) then
                        let unitKw = cells.[0].Trim()
                        let impKw = if cells.[1] = "-" || String.IsNullOrWhiteSpace cells.[1] then None else Some(cells.[1].Trim())
                        Some
                            { UnitKeyword = unitKw
                              ImportKeyword = impKw
                              ImportKind = (if impKw.IsSome then tryMapImportKind unitKw else None)
                              Role = parseRole cells.[2] }
                    else
                        None)

    let private builtinDefinitions: ImportKindDefinition[] =
        unitManifest
        |> Array.choose (fun entry ->
            match entry.ImportKind, entry.ImportKeyword with
            | Some kind, Some impKw ->
                Some
                    { Kind = kind
                      Keyword = impKw
                      ModuleKeyword = entry.UnitKeyword }
            | _ -> None)

    let private gate = obj ()
    let mutable private declaredEntries: UnitManifestEntry[] = [||]
    let mutable private declaredDefinitions: ImportKindDefinition[] = [||]

    /// <summary>Declares a module kind. A keyword already in the embedded manifest keeps its manifest entry; otherwise the entry is added, and declaring the same keyword again replaces it.</summary>
    let declare (moduleKeyword: string) (importKeyword: string option) (role: UnitManifestRole) : ImportKind option =
        if String.IsNullOrWhiteSpace moduleKeyword then
            invalidArg "moduleKeyword" "Module keyword is required."

        let moduleKw = moduleKeyword.Trim()
        let inManifest =
            unitManifest
            |> Array.tryFind (fun e -> String.Equals(e.UnitKeyword, moduleKw, StringComparison.OrdinalIgnoreCase))
        match inManifest with
        | Some entry -> entry.ImportKind
        | None ->
        let kind = importKeyword |> Option.map (fun _ -> ImportKind.Declared moduleKw)
        lock gate (fun () ->
            let sameUnit (e: UnitManifestEntry) = String.Equals(e.UnitKeyword, moduleKw, StringComparison.OrdinalIgnoreCase)
            declaredEntries <-
                Array.append
                    (declaredEntries |> Array.filter (sameUnit >> not))
                    [| { UnitKeyword = moduleKw
                         ImportKeyword = importKeyword
                         ImportKind = kind
                         Role = role } |]
            declaredDefinitions <-
                declaredEntries
                |> Array.choose (fun e ->
                    match e.ImportKind, e.ImportKeyword with
                    | Some k, Some impKw ->
                        Some
                            { Kind = k
                              Keyword = impKw
                              ModuleKeyword = e.UnitKeyword }
                    | _ -> None))
        kind

    let allEntries () : UnitManifestEntry[] = Array.append unitManifest declaredEntries

    let allDefinitions () : ImportKindDefinition[] = Array.append builtinDefinitions declaredDefinitions

    let isUnitKeyword (keyword: string) =
        not (String.IsNullOrWhiteSpace keyword)
        && allEntries () |> Array.exists (fun e -> String.Equals(e.UnitKeyword, keyword.Trim(), StringComparison.OrdinalIgnoreCase))

    let tryFindUnitEntry (unitKeyword: string) =
        allEntries ()
        |> Array.tryFind (fun e -> String.Equals(e.UnitKeyword, unitKeyword, StringComparison.OrdinalIgnoreCase))

    let tryFindByKeyword (keyword: string) =
        allDefinitions ()
        |> Array.tryFind (fun d -> String.Equals(d.Keyword, keyword, StringComparison.OrdinalIgnoreCase))
        |> Option.map (fun d -> d.Kind)

    let keyword (kind: ImportKind) =
        allDefinitions ()
        |> Array.find (fun d -> d.Kind = kind)
        |> fun d -> d.Keyword

    /// Unit file keyword of the kind, as written after <c>module</c>.
    let moduleKeyword (kind: ImportKind) =
        allDefinitions ()
        |> Array.find (fun d -> d.Kind = kind)
        |> fun d -> d.ModuleKeyword

    let tryFindByModuleKeyword (keyword: string) =
        allDefinitions ()
        |> Array.tryFind (fun d -> String.Equals(d.ModuleKeyword, keyword, StringComparison.OrdinalIgnoreCase))
        |> Option.map (fun d -> d.Kind)

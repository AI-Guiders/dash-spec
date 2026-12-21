namespace DashSpec.Modeling.Parse.Tests

open System
open System.Collections.Generic
open System.IO
open Xunit
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse
open DashSpec.Modeling.Parse.Diagram
open DashSpec.Modeling.Parse.Document
open DashSpec.Modeling.Parse.Lexing

/// <summary>
/// language/block-grammar/diagram-block-from-tree: a diagram block is read from the syntax tree, not from tokens —
/// and it reads exactly as the token reader used to read it.
/// </summary>
[<Xunit.Collection("GridDefault")>]
module DiagramBlockTests =

    // A kind with one property of every kind this step cares about: a list in brackets and a single value.
    let private declareListKind () =
        DataFamilyRegistry.declare
            { Id = "test_bracket_list"; Properties = []; FullWidth = false; InputOnly = false }

        DiagramKindRegistry.register
            { Id = "test_bracket_list"
              DataFamily = "test_bracket_list"
              Properties =
                [ { PropertySchemas.Name = "target"; PropertySchemas.ValueType = PropertySchemas.PropertyValueType.BracketList }
                  { PropertySchemas.Name = "single"; PropertySchemas.ValueType = PropertySchemas.PropertyValueType.Scalar } ]
              RequiredRoles = []
              SupportsTopLimit = false
              AllowExtensionProperties = false }

    let private report (kind: string) (diagramBody: string) =
        [ "module dashboard demo"
          "report \"Diagrams\""
          "  type R"
          "    date d"
          "    string a"
          "    decimal v"
          "  end type"
          "  card c as \"C\""
          sprintf "    diagram %s" kind
          diagramBody
          sprintf "    end %s" kind
          "    data flow { src [rows] -> [rows] __diagram__ }"
          "  end card"
          "end report"
          "end dashboard" ]
        |> String.concat "\n"

    let private compile (text: string) =
        DashboardComposer.parse text None DashSpecParseOptions.defaultOptions

    let private diagram (kind: string) (body: string) : DiagramDefinition =
        (compile (report kind body)).Cards.[0].Diagram

    [<Fact>]
    let ``a diagram block reads bindings, aliases, scalars and comments from the tree`` () =
        let block =
            diagram "heatmap"
                "// a comment the reader used to skip\n      x = d as \"Day\"\n      y = a\n      value = v as \"Value\"\n      height = 240\n      color_scale = warm"

        Assert.Equal("heatmap", block.Kind)
        let expected =
            [ "x", "d"; "x_as", "Day"; "y", "a"; "value", "v"; "value_as", "Value"; "height", "240"; "color_scale", "warm" ]
        for key, value in expected do
            Assert.Equal(value, block.Properties.[key])

    /// <summary>An unknown property of a diagram block (`x_format` of a line) is read as a scalar, the way the token
    /// reader read it: a dotted name keeps its dots. `date . short` is not a format, and a date formatted with it
    /// comes out as `14aAe . 012orA`.</summary>
    [<Fact>]
    let ``an unknown property keeps a dotted name as one word`` () =
        let block =
            diagram "line" "      x = d\n      y = v\n      x_format = date.short\n      y_format = dd.MM\n      scale_y = integer"

        Assert.Equal("date.short", block.Properties.["x_format"])
        Assert.Equal("dd.MM", block.Properties.["y_format"])
        Assert.Equal("integer", block.Properties.["scale_y"])

    [<Fact>]
    let ``a list in brackets is stored as its items`` () =
        declareListKind ()

        let block = diagram "test_bracket_list" "      target = [pie, donut, doughnut]\n      single = one"

        Assert.Equal("pie, donut, doughnut", block.Properties.["target"])
        Assert.Equal("one", block.Properties.["single"])

    [<Fact>]
    let ``an empty list in brackets is an empty value`` () =
        declareListKind ()

        Assert.Equal("", (diagram "test_bracket_list" "      target = []").Properties.["target"])

    [<Fact>]
    let ``a bracket list without brackets is an error that names the property`` () =
        declareListKind ()

        let ex = Assert.ThrowsAny<DashSpecParseException>(fun () -> compile (report "test_bracket_list" "      target = pie, donut") |> ignore)

        Assert.Contains("target", ex.Message)
        Assert.Contains("brackets", ex.Message)

    [<Fact>]
    let ``a single value does not take a list in brackets`` () =
        declareListKind ()

        Assert.ThrowsAny<DashSpecParseException>(fun () -> compile (report "test_bracket_list" "      single = [a, b]") |> ignore)
        |> ignore

    [<Fact>]
    let ``an error inside a diagram block keeps its rule and points into the source`` () =
        // The number kind takes no extension properties: an unknown one is an error at its own offset.
        let text = report "number" "      value = v\n      nonsense = 1"
        let expected = text.IndexOf("nonsense", StringComparison.Ordinal)

        let ex = Assert.ThrowsAny<DashSpecParseException>(fun () -> compile text |> ignore)

        Assert.Contains("nonsense", ex.Message)
        Assert.Equal(expected, ex.SourceOffset.Value)

    [<Fact>]
    let ``a line with several assignments is an error that asks for one property per line`` () =
        let ex =
            Assert.ThrowsAny<DashSpecParseException>(fun () -> compile (report "heatmap" "      x = d y = a") |> ignore)

        Assert.Contains("one property per line", ex.Message, StringComparison.OrdinalIgnoreCase)
        Assert.Contains("x = d y = a", ex.Message)

    [<Fact>]
    let ``an unclosed diagram block is still an error`` () =
        let text =
            [ "module dashboard demo"
              "report \"Diagrams\""
              "  card c as \"C\""
              "    diagram heatmap"
              "      x = d"
              "  end card"
              "end report"
              "end dashboard" ]
            |> String.concat "\n"

        let ex = Assert.ThrowsAny<DashSpecParseException>(fun () -> compile text |> ignore)

        Assert.Contains("end heatmap", ex.Message)

    // ---- the corpus: every diagram block reads the same from the tree as the token reader read it ----

    let private repoRoot =
        Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))

    /// <summary>Spec files of the repository; <c>DASHSPEC_DIAGRAM_CORPUS</c> adds directories (separated by
    /// <c>;</c>) that are not part of the repository.</summary>
    let private corpusFiles () =
        let parts =
            [ "samples"; "src/DashSpec.Execution.Core/stdlib"; "plugins"; "tests" ]
            |> List.map (fun part -> Path.Combine(repoRoot, part))

        let extra =
            match Environment.GetEnvironmentVariable "DASHSPEC_DIAGRAM_CORPUS" with
            | null -> []
            | value -> value.Split(';', StringSplitOptions.RemoveEmptyEntries) |> List.ofArray

        seq {
            for root in parts @ extra do
                if Directory.Exists root then
                    for file in Directory.EnumerateFiles(root, "*.ds", SearchOption.AllDirectories) do
                        if not (file.Split('/', '\\') |> Array.exists (fun part -> part = "bin" || part = "obj" || part = "node_modules")) then
                            yield file
        }
        |> Seq.sort

    /// <summary>A block opens at the start of its line. A kind word after something else on the line is a value
    /// (`fill = area`), and `diagram` after `module` opens nothing.</summary>
    let private opensLine (text: string) (offset: int) =
        let lineStart = if offset = 0 then 0 else text.LastIndexOf('\n', offset - 1) + 1
        String.IsNullOrWhiteSpace(text.Substring(lineStart, offset - lineStart))

    /// <summary>Every diagram block of a text with its name and exact source: `diagram &lt;name&gt; … end &lt;name&gt;`
    /// in a card, or a diagram module's `&lt;kind&gt; … end &lt;kind&gt;</c>.</summary>
    let private diagramBlocks (text: string) : (string * string) list =
        let reader = ParserUtilities.createReader text
        let blocks = ResizeArray<string * string>()

        while not reader.IsEof do
            let saved = reader.SavePosition()
            let word = reader.TryPeekIdent() |> Option.map (fun w -> w.ToLowerInvariant()) |> Option.defaultValue ""
            let isDiagram = word = "diagram"
            let isKind, _ = DiagramKindRegistry.tryResolve word

            if not (isDiagram || isKind) || not (opensLine text reader.CurrentOffset) then
                reader.Advance()
            else
                let start = reader.CurrentOffset

                try
                    let name =
                        if isDiagram then
                            let fork = reader.Fork()
                            fork.ReadIdent() |> ignore
                            let kind = fork.ReadIdentSameLine()
                            reader.ReadIdent() |> ignore
                            kind
                        else
                            reader.ReadIdent()

                    BlockSyntax.beginBlock reader
                    while not reader.IsEof && not (BlockSyntax.isBlockEnd reader name None) do
                        reader.Advance()
                    // The block together with its closer (`end <name>` or `}`): a road reads a block only up to its end,
                    // and a block cut short is refused by both roads for the harness's sake — not for the block's.
                    BlockSyntax.expectBlockEnd reader name None
                    let stop = reader.CurrentOffset
                    blocks.Add(name, text.Substring(start, stop - start))
                with _ ->
                    // `diagram ref …` and other lines that are no block of their own.
                    reader.RestorePosition saved
                    reader.Advance()

        List.ofSeq blocks

    let private sorted (properties: IReadOnlyDictionary<string, string>) =
        properties
        |> Seq.map (fun pair -> pair.Key, pair.Value)
        |> Seq.sortBy fst
        |> List.ofSeq

    /// <summary>The road the block used to take: the token reader, as the other blocks of a card still do.</summary>
    let private byReader (reader: TokenReader) (name: string) =
        match DiagramKindRegistry.tryResolve name with
        | true, spec ->
            let properties =
                PropertyBlockParser.parse reader (DiagramKindRegistry.getProperties name) $"diagram {name}" spec.AllowExtensionProperties false
            { Kind = name; Properties = properties :> IReadOnlyDictionary<_, _>; UsePreset = None }
        | false, _ ->
            // A diagram by preset: its properties are any binding property of any kind.
            let properties =
                if reader.IsOnNewline() || reader.IsEof then
                    Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) :> IReadOnlyDictionary<_, _>
                else
                    PropertyBlockParser.parse reader (DiagramKindRegistry.allBindingProperties ()) $"diagram {name}" true false
                    :> IReadOnlyDictionary<_, _>
            { Kind = ""; Properties = properties; UsePreset = Some name }

    type private Reading =
        | Read of kind: string * properties: (string * string) list
        | Refused of message: string

    /// <summary>What a road makes of one block, and whether it stopped exactly at the block's end. The roads
    /// start right after the diagram's name, wherever it stood: after <c>diagram</c> or first on the line.</summary>
    let private read (road: TokenReader -> string -> DiagramDefinition) (text: string) =
        let reader = ParserUtilities.createReader text
        let first = reader.ReadIdent()
        let name =
            if first.Equals("diagram", StringComparison.OrdinalIgnoreCase) then reader.ReadIdent() else first

        try
            let diagram = road reader name
            Read(diagram.Kind, sorted diagram.Properties), reader.IsEof
        with ex ->
            Refused ex.Message, true

    [<Fact>]
    let ``every diagram block of the corpus reads the same from the tree as the token reader read it`` () =
        let differences = ResizeArray<string>()
        let mutable count = 0

        for file in corpusFiles () do
            for name, text in diagramBlocks (File.ReadAllText file) do
                // The column table of the table kind stays on the token reader in this step.
                if not (name.Equals("table", StringComparison.OrdinalIgnoreCase)) then
                    count <- count + 1
                    let old, oldStopped = read byReader text
                    let now, nowStopped = read DiagramParser.parseAfterKindIdent text

                    match old, now with
                    | Read (oldKind, oldProperties), Read (nowKind, nowProperties)
                        when oldKind = nowKind && oldProperties = nowProperties && oldStopped = nowStopped -> ()
                    | Refused oldMessage, Refused _ when oldMessage.StartsWith("Expected end", StringComparison.Ordinal) ->
                        differences.Add($"{Path.GetRelativePath(repoRoot, file)}: diagram {name}: both roads refused a whole block: {old}")
                    | Refused _, Refused _ -> ()
                    | _ ->
                        differences.Add($"{Path.GetRelativePath(repoRoot, file)}: diagram {name}: {old} / {now}")

        Assert.True(count > 40, $"the corpus yielded only {count} diagram blocks")
        Assert.True(
            differences.Count = 0,
            String.Join(Environment.NewLine, $"{differences.Count} diagram block(s) read differently:" :: List.ofSeq differences))

    [<Fact>]
    let ``the diagram parser no longer reads values from tokens`` () =
        let path = Path.Combine(repoRoot, "src/DashSpec.Modeling.Parse/Diagram/DiagramParser.fs")
        let text = File.ReadAllText path

        for forbidden in [ "PropertyBlockParser.parse"; "BlockGrammar.parseKeywordContainer"; "MemberGrammar.readTypedValue" ] do
            Assert.DoesNotContain(forbidden, text)

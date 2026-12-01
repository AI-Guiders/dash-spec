namespace DashSpec.Modeling.Parse.Import

open System
open System.Collections.Generic
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse
open DashSpec.Modeling.Parse.Diagram
open DashSpec.Modeling.Parse.Presentation
open DashSpec.Modeling.Parse.Tooltip
open DashSpec.Modeling.Parse.Transform

/// Resolved diagram / presentation / transform / tooltip fragment of one unit file.
[<CLIMutable>]
type UnitFragment =
    { Diagram: DiagramDefinition option
      Presentation: PresentationBlock option
      SeriesTransform: SeriesTransformBlock option
      Tooltips: IReadOnlyDictionary<string, TooltipDefinition> option
      Inspect: InspectPresentation option }

module UnitFragmentResolver =

    let emptyFragment =
        { Diagram = None
          Presentation = None
          SeriesTransform = None
          Tooltips = None
          Inspect = None }

    let private mergeDiagram (left: DiagramDefinition option) (right: DiagramDefinition option) =
        match right with
        | None -> left
        | Some r ->
            match left with
            | None -> Some r
            | Some l when String.IsNullOrWhiteSpace l.Kind && l.UsePreset.IsNone -> Some r
            | Some l ->
                let props = Dictionary<string, string>(l.Properties, StringComparer.OrdinalIgnoreCase)
                for kv in r.Properties do
                    props.[kv.Key] <- kv.Value
                let kind = if String.IsNullOrWhiteSpace r.Kind then l.Kind else r.Kind
                let preset = r.UsePreset |> Option.orElse l.UsePreset
                let rCols = TableColumnsBridge.get r
                let cols = if rCols.Count > 0 then rCols else TableColumnsBridge.get l
                let merged = { Kind = kind; Properties = props :> IReadOnlyDictionary<_, _>; UsePreset = preset }
                Some(TableColumnsBridge.attach merged cols)

    let private mergePresentation (left: PresentationBlock option) (right: PresentationBlock option) =
        match right with
        | None -> left
        | Some r ->
            match left with
            | None -> Some r
            | Some l ->
                let inlineProps = Dictionary<string, string>(l.Properties, StringComparer.OrdinalIgnoreCase)
                for kv in r.Properties do
                    inlineProps.[kv.Key] <- kv.Value
                Some { UsePreset = r.UsePreset |> Option.orElse l.UsePreset; Properties = inlineProps :> IReadOnlyDictionary<_, _> }

    let private mergeSeriesTransform (left: SeriesTransformBlock option) (right: SeriesTransformBlock option) =
        match right with
        | None -> left
        | Some r ->
            match left with
            | None -> Some r
            | Some l ->
                Some
                    { UsePreset = r.UsePreset |> Option.orElse l.UsePreset
                      Max = r.Max |> Option.orElse l.Max
                      OtherLabel = r.OtherLabel |> Option.orElse l.OtherLabel }

    let private mergeTooltips
        (left: IReadOnlyDictionary<string, TooltipDefinition> option)
        (right: IReadOnlyDictionary<string, TooltipDefinition> option)
        =
        match right with
        | None -> left
        | Some r when r.Count = 0 -> left
        | Some r ->
            match left with
            | None -> Some r
            | Some l when l.Count = 0 -> Some r
            | Some l ->
                let merged = Dictionary<string, TooltipDefinition>(l, StringComparer.OrdinalIgnoreCase)
                for kv in r do
                    merged.[kv.Key] <- kv.Value
                Some(merged :> IReadOnlyDictionary<_, _>)

    let merge (current: UnitFragment) (incoming: UnitFragment) =
        { Diagram = mergeDiagram current.Diagram incoming.Diagram
          Presentation = mergePresentation current.Presentation incoming.Presentation
          SeriesTransform = mergeSeriesTransform current.SeriesTransform incoming.SeriesTransform
          Tooltips = mergeTooltips current.Tooltips incoming.Tooltips
          Inspect = InspectPresentationParser.merge current.Inspect incoming.Inspect }

    let private foldDiagramStatements (statements: IReadOnlyList<DiagramFragmentStatement>) =
        let mutable fragment = emptyFragment
        let mutable hasDiagram = false

        for statement in statements do
            match statement with
            | DiagramStatement diagram ->
                hasDiagram <- true
                fragment <- merge fragment { emptyFragment with Diagram = Some diagram }
            | PresentationStatement presentation ->
                fragment <- merge fragment { emptyFragment with Presentation = Some presentation }
            | SeriesTransformStatement transform ->
                fragment <- merge fragment { emptyFragment with SeriesTransform = Some transform }
            | TooltipStatement(id, definition) ->
                let map = Dictionary<string, TooltipDefinition>(StringComparer.OrdinalIgnoreCase)
                map.[id] <- definition
                fragment <- merge fragment { emptyFragment with Tooltips = Some(map :> IReadOnlyDictionary<_, _>) }
            | InspectStatement inspect ->
                fragment <- merge fragment { emptyFragment with Inspect = Some inspect }

        if not hasDiagram && fragment.Diagram.IsNone then
            raise (DashSpecParseException("Diagram module requires a chart kind block (e.g. heatmap … end heatmap)."))

        fragment

    let private toPresentationBlock (props: IDictionary<string, string>) =
        let usePreset =
            match props.TryGetValue "use" with
            | true, value -> Some value
            | false, _ -> None
        let inlineProps =
            let map = Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            for kv in props do
                if not (kv.Key.Equals("use", StringComparison.OrdinalIgnoreCase)) then
                    map.[kv.Key] <- kv.Value
            map :> IReadOnlyDictionary<_, _>
        { UsePreset = usePreset; Properties = inlineProps }

    let private parseChartChrome (reader: DashSpec.Modeling.Parse.Lexing.TokenReader) blockName =
        let props =
            PropertyBlockParser.parse reader (PropertySchemas.presentation ()) blockName false false
        toPresentationBlock props

    let private parseSeriesTransform (reader: DashSpec.Modeling.Parse.Lexing.TokenReader) : SeriesTransformBlock =
        let props =
            PropertyBlockParser.parse reader PropertySchemas.seriesTransform "series" false false
        let usePreset =
            match props.TryGetValue "use" with
            | true, value -> Some value
            | false, _ -> None
        let max =
            match props.TryGetValue "max" with
            | true, raw ->
                let mutable parsed = 0
                if Int32.TryParse(raw, &parsed) && parsed > 0 then Some parsed else None
            | false, _ -> None
        let other =
            match props.TryGetValue "other" with
            | true, value -> Some value
            | false, _ -> None
        { UsePreset = usePreset; Max = max; OtherLabel = other }

    let private tryParseSeriesTransform (reader: DashSpec.Modeling.Parse.Lexing.TokenReader) =
        if reader.TryKeyword "series" then Some(parseSeriesTransform reader)
        elif not (reader.TryKeyword "transform") then None
        elif not (reader.TryKeyword "series") then
            raise (DashSpecParseException("Expected 'series' after transform."))
        else
            Some(parseSeriesTransform reader)

    let private tryParseDiagramKindBlock (reader: DashSpec.Modeling.Parse.Lexing.TokenReader) =
        reader.SkipNewlines()
        if reader.IsEof then None
        elif reader.TryKeyword "diagram" then Some(DiagramParser.parse reader)
        else
            match reader.TryPeekIdent() with
            | Some kind when fst (DiagramKindRegistry.tryResolve kind) -> Some(DiagramParser.parse reader)
            | _ -> None

    let private parseDiagramModuleWithId (text: string) : string * DiagramModuleDocument =
        if String.IsNullOrWhiteSpace text then invalidArg "text" "Diagram text is required."
        let reader = ParserUtilities.createReader text
        reader.SkipFileDirectives()
        reader.ExpectKeyword "module"
        reader.ExpectKeyword "diagram"
        let id = reader.ReadIdent()
        if String.IsNullOrWhiteSpace id then
            raise (DashSpecParseException("Diagram module requires @diagram <id>."))
        reader.SkipNewlines()
        let statements = ResizeArray<DiagramFragmentStatement>()
        let mutable hasDiagram = false

        while not reader.IsEof do
            reader.SkipNewlines()
            if reader.IsEof then ()
            else
                match tryParseDiagramKindBlock reader with
                | Some diagram ->
                    hasDiagram <- true
                    statements.Add(DiagramStatement diagram)
                    reader.SkipNewlines()
                | None ->
                    if reader.TryKeyword "presentation" then
                        statements.Add(PresentationStatement(parseChartChrome reader "presentation"))
                        reader.SkipNewlines()
                    elif reader.TryKeyword "chrome" then
                        statements.Add(PresentationStatement(parseChartChrome reader "chrome"))
                        reader.SkipNewlines()
                    elif
                        match tryParseSeriesTransform reader with
                        | Some transform ->
                            statements.Add(SeriesTransformStatement transform)
                            reader.SkipNewlines()
                            true
                        | None -> false
                    then
                        ()
                    elif reader.TryKeyword "tooltip" then
                        let tooltipId = reader.ReadIdent()
                        if String.IsNullOrWhiteSpace tooltipId then
                            raise (DashSpecParseException("Inline tooltip requires an id."))
                        let definition = TooltipProjector.parseInline reader tooltipId
                        statements.Add(TooltipStatement(tooltipId, definition))
                        reader.SkipNewlines()
                    elif reader.TryKeyword "inspect" then
                        statements.Add(InspectStatement(InspectPresentationParser.parse reader "diagram module"))
                        reader.SkipNewlines()
                    elif reader.TryKeyword "namespace" || reader.TryKeyword "import" || reader.TryKeyword "from" then
                        let mutable braceDepth = 0
                        while (not (reader.IsOnNewline()) || braceDepth > 0) && not reader.IsEof do
                            if reader.IsAt DashSpec.Modeling.Parse.Lexing.TokenKind.LBrace then braceDepth <- braceDepth + 1
                            elif reader.IsAt DashSpec.Modeling.Parse.Lexing.TokenKind.RBrace then braceDepth <- max 0 (braceDepth - 1)
                            reader.Advance()
                        reader.SkipNewlines()
                    elif BlockSyntax.isBlockEnd reader "diagram" None then
                        while not reader.IsEof do
                            reader.Advance()
                    else
                        raise (reader.Unexpected())

        if not hasDiagram then
            raise (DashSpecParseException("Diagram module requires a chart kind block (e.g. heatmap … end heatmap)."))

        let doc = { Id = id; Statements = statements :> IReadOnlyList<_> }
        doc.Id, doc

    let foldDiagramModule (text: string) : UnitFragment =
        let _, doc = parseDiagramModuleWithId text
        foldDiagramStatements doc.Statements

    let foldDiagramModuleWithId (text: string) : string * UnitFragment =
        let id, doc = parseDiagramModuleWithId text
        id, foldDiagramStatements doc.Statements

    let parsePresentationBlock (text: string) : PresentationBlock =
        (UnitGrammar.parseUnit DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.Presentation PresentationProjector.projectEnvelope text).Local
        |> Option.defaultWith (fun () -> raise (DashSpecParseException("@presentation module requires at least one property.")))

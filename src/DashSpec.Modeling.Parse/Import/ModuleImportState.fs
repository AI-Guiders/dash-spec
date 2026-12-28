namespace DashSpec.Modeling.Parse.Import

open System
open System.Collections.Generic
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse.Diagram
open DashSpec.Modeling.Parse.Layout
open DashSpec.Modeling.Parse.Presentation
open DashSpec.Modeling.Parse.Palette
open DashSpec.Modeling.Parse.Tooltip
open DashSpec.Modeling.Parse.Transform
open DashSpec.Modeling.Parse.DataFlow
open DashSpec.Modeling.Parse
open DashSpec.Modeling.Parse.Defaults
open DashSpec.Modeling.Parse.Texts
open DashSpec.Modeling.Parse.Runtime
open DashSpec.Modeling.Parse.Hotkeys
open DashSpec.Modeling.Parse.Syntax

type ModuleImportState() =
    let diagrams = Dictionary<string, UnitFragment>(StringComparer.OrdinalIgnoreCase)
    let chartChromePresets = Dictionary<string, PresentationBlock>(StringComparer.OrdinalIgnoreCase)
    let seriesTransformPresets = Dictionary<string, SeriesTransformBlock>(StringComparer.OrdinalIgnoreCase)
    let tooltips = Dictionary<string, TooltipDefinition>(StringComparer.OrdinalIgnoreCase)
    let rowTypes = Dictionary<string, RowTypeDef>(StringComparer.OrdinalIgnoreCase)
    let mutable dataFlowModule: DataFlowModule option = None
    let mutable dataFlowPath: string option = None
    let flowImportQualifiers = HashSet<string>(StringComparer.OrdinalIgnoreCase)

    let mutable layoutBoard: LayoutBoardDefinition option = None
    let mutable toolbarBoard: LayoutBoardDefinition option = None
    let cardLayoutBoards = Dictionary<string, LayoutBoardDefinition>(StringComparer.OrdinalIgnoreCase)
    let rowLayoutBoards = Dictionary<string, LayoutBoardDefinition>(StringComparer.OrdinalIgnoreCase)
    let slotLayoutBoards = Dictionary<string, LayoutBoardDefinition>(StringComparer.OrdinalIgnoreCase)
    let aliases = Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    let palettes = Dictionary<string, PaletteDocument>(StringComparer.OrdinalIgnoreCase)
    let sectionModules = Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    let runtimes = Dictionary<string, RuntimeDocument>(StringComparer.OrdinalIgnoreCase)
    let runtimePaths = Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    let defaultsDocs = Dictionary<string, DefaultsDocument>(StringComparer.OrdinalIgnoreCase)
    let textBindings = ResizeArray<TextBinding>()
    let units = Dictionary<string, Dictionary<string, obj>>(StringComparer.OrdinalIgnoreCase)
    let templates = Dictionary<string, TemplateDocument>(StringComparer.OrdinalIgnoreCase)
    let hotkeysDocs = Dictionary<string, HotkeysDocument>(StringComparer.OrdinalIgnoreCase)
    let symbolDocs = ResizeArray<DashSpecSymbolDoc>()

    member _.RegisterHotkeys(id: string, doc: HotkeysDocument) =
        hotkeysDocs.[id] <- doc

    member _.Hotkeys = hotkeysDocs :> IReadOnlyDictionary<string, HotkeysDocument>

    member _.RegisterTemplate(id: string, doc: TemplateDocument) =
        templates.[id] <- doc

    member _.Templates = templates :> IReadOnlyDictionary<string, TemplateDocument>

    member this.RegisterUnitDocsFromTree(sourcePath: string option, tree: ParseTree) =
        for d in DashSpecDocumentationExtractor.extractFromTree sourcePath this.TryResolveRawText tree do
            symbolDocs.Add d

    member this.RegisterUnitDocs(sourcePath: string option, text: string) =
        for d in DashSpecDocumentationExtractor.extractFromText sourcePath this.TryResolveRawText text do
            symbolDocs.Add d

    member _.ExportDocumentation() : IReadOnlyDictionary<LanguageObjectRef, DashSpecSymbolDoc> =
        DashSpecDocumentationExtractor.indexBySymbol symbolDocs

    /// <summary>Stores the projection result of a declared module kind under its keyword and unit id.</summary>
    member _.RegisterUnit(keyword: string, id: string, result: obj) =
        match units.TryGetValue keyword with
        | true, byId -> byId.[id] <- result
        | false, _ ->
            let byId = Dictionary<string, obj>(StringComparer.OrdinalIgnoreCase)
            byId.[id] <- result
            units.[keyword] <- byId

    /// <summary>The results of every unit of the declared kind, typed by the kind's own key.</summary>
    member _.TryGetUnits<'T>(key: UnitKey<'T>) : IReadOnlyDictionary<string, 'T> =
        let typed = Dictionary<string, 'T>(StringComparer.OrdinalIgnoreCase)
        match units.TryGetValue key.Keyword with
        | true, byId ->
            for kv in byId do
                typed.[kv.Key] <- unbox<'T> kv.Value
        | false, _ -> ()
        typed :> IReadOnlyDictionary<string, 'T>

    member _.RegisterDefaults(id: string, doc: DefaultsDocument) =
        defaultsDocs.[id] <- doc

    member _.Defaults = defaultsDocs :> IReadOnlyDictionary<string, DefaultsDocument>

    member _.RegisterTexts(doc: TextsDocument) =
        for b in doc.Bindings do
            textBindings.Add b

    member _.TextBindings = textBindings :> IReadOnlyList<TextBinding>

    member _.TryResolveRawText(rawKey: string) : string option =
        if String.IsNullOrWhiteSpace rawKey then
            None
        else
            let parsed = LanguageObjectRef.parse rawKey
            textBindings
            |> Seq.rev
            |> Seq.tryPick (fun b ->
                if b.Target = parsed || String.Equals(b.Target.ToString(), rawKey, StringComparison.OrdinalIgnoreCase) then
                    Some b.Label
                else
                    None)

    member _.TryResolveText(kind: LanguageObjectKind, path: DotSyntax) : string option =
        let fullText = path.Text
        let leafName = path.MemberName

        // 1. Exact kind + full DotSyntax path match
        textBindings
        |> Seq.tryPick (fun b ->
            if b.Target.Kind = Some kind && String.Equals(b.Target.Path.Text, fullText, StringComparison.OrdinalIgnoreCase) then
                Some b.Label
            else
                None)
        // 2. Exact kind + leaf name match (e.g. `field.app_name` matching `demo.v_events.app_name`)
        |> Option.orElseWith (fun () ->
            textBindings
            |> Seq.tryPick (fun b ->
                if b.Target.Kind = Some kind && String.Equals(b.Target.LeafName, leafName, StringComparison.OrdinalIgnoreCase) then
                    Some b.Label
                else
                    None))
        // 3. Unqualified LanguageObjectRef (`Kind = None`) matching path or leaf name
        |> Option.orElseWith (fun () ->
            textBindings
            |> Seq.tryPick (fun b ->
                if b.Target.Kind.IsNone
                   && (String.Equals(b.Target.Path.Text, fullText, StringComparison.OrdinalIgnoreCase)
                       || String.Equals(b.Target.LeafName, leafName, StringComparison.OrdinalIgnoreCase)) then
                    Some b.Label
                else
                    None))

    member this.TryResolveText(kind: LanguageObjectKind, rawId: string) : string option =
        if String.IsNullOrWhiteSpace rawId then
            None
        else
            this.TryResolveText(kind, DotSyntax.parse rawId)

    member _.RegisterRuntime(id: string, path: string, doc: RuntimeDocument) =
        runtimes.[id] <- doc
        runtimePaths.[id] <- path

    member _.Runtimes = runtimes :> IReadOnlyDictionary<string, RuntimeDocument>
    member _.RuntimePaths = runtimePaths :> IReadOnlyDictionary<string, string>

    member _.RegisterPalette(id: string, palette: PaletteDocument) =
        if palettes.ContainsKey id then
            raise (DashSpecParseException($"palette '{id}' is imported twice."))

        palettes.[id] <- palette

    member _.ResolvePalette(id: string) : PaletteDocument =
        match palettes.TryGetValue id with
        | true, palette -> palette
        | false, _ -> raise (DashSpecParseException($"palette '{id}' is not imported; add 'import palettes from <Namespace>'."))

    member _.RegisterSectionModule(id: string, path: string) =
        if sectionModules.ContainsKey id then
            raise (DashSpecParseException($"section '{id}' is imported twice."))

        sectionModules.[id] <- path

    member _.TryGetSectionModule(id: string) =
        match sectionModules.TryGetValue id with
        | true, path -> Some path
        | false, _ -> None

    member _.LayoutBoard = layoutBoard
    member _.ToolbarBoard = toolbarBoard

    member _.Aliases = aliases :> IReadOnlyDictionary<string, string>

    member _.RegisterAliases(entries: Map<string, string>) =
        for kv in entries do
            if aliases.ContainsKey kv.Key then
                raise (DashSpecParseException($"alias '{kv.Key}' is already declared in this module."))
            aliases.[kv.Key] <- kv.Value

    member _.ResolveName(name: string) =
        match aliases.TryGetValue name with
        | true, target -> target
        | false, _ -> name

    member _.TryGetDiagram(id: string, fragment: outref<UnitFragment>) =
        match diagrams.TryGetValue id with
        | true, value ->
            fragment <- value
            true
        | false, _ -> false

    member this.RegisterDiagram(id: string, fragment: UnitFragment) =
        if String.IsNullOrWhiteSpace id then invalidArg "id" "Diagram id is required."
        if diagrams.ContainsKey id then
            raise (DashSpecParseException($"Duplicate diagram id '{id}' in module imports."))
        diagrams.[id] <- fragment

    member this.RegisterTooltip(id: string, definition: TooltipDefinition) =
        if String.IsNullOrWhiteSpace id then invalidArg "id" "Tooltip id is required."
        if tooltips.ContainsKey id then
            raise (DashSpecParseException($"Duplicate tooltip id '{id}' in module imports."))
        tooltips.[id] <- definition

    member this.RegisterChartChromePreset(id: string, block: PresentationBlock) =
        if String.IsNullOrWhiteSpace id then invalidArg "id" "Preset id is required."
        chartChromePresets.[id] <- block

    member this.RegisterSeriesTransformPreset(id: string, block: SeriesTransformBlock) =
        if String.IsNullOrWhiteSpace id then invalidArg "id" "Transform preset id is required."
        seriesTransformPresets.[id] <- block

    member this.TryGetSeriesTransformPreset(id: string) =
        match seriesTransformPresets.TryGetValue id with
        | true, value -> Some value
        | false, _ -> None

    member _.TryGetChartChromePreset(id: string, block: outref<PresentationBlock>) =
        match chartChromePresets.TryGetValue id with
        | true, value ->
            block <- value
            true
        | false, _ -> false

    member this.AssignLayoutBoard(board: LayoutBoardDefinition, context: string) =
        if layoutBoard.IsSome then
            raise (DashSpecParseException($"{context} declares more than one card layout board."))
        LayoutModuleScopeValidator.ensureMatchesImportSite board LayoutScope.Section context
        layoutBoard <- Some board

    member this.AssignToolbarBoard(board: LayoutBoardDefinition, context: string) =
        if toolbarBoard.IsSome then
            raise (DashSpecParseException($"{context} declares more than one toolbar layout board."))
        LayoutModuleScopeValidator.ensureMatchesImportSite board LayoutScope.Toolbar context
        toolbarBoard <- Some board

    member _.RegisterCardLayoutBoard(id: string, board: LayoutBoardDefinition) =
        if not (String.IsNullOrWhiteSpace id) then
            cardLayoutBoards.[id] <- board

    member _.TryGetCardLayoutBoard(id: string) : LayoutBoardDefinition option =
        match cardLayoutBoards.TryGetValue id with
        | true, board -> Some board
        | false, _ -> None

    /// <summary>Row templates by module id; a later import with the same id replaces the earlier one (presentation/layout/row-template).</summary>
    member _.RegisterRowLayoutBoard(id: string, board: LayoutBoardDefinition) =
        if not (String.IsNullOrWhiteSpace id) then
            rowLayoutBoards.[id] <- board

    member _.TryGetRowLayoutBoard(id: string) : LayoutBoardDefinition option =
        match rowLayoutBoards.TryGetValue id with
        | true, board -> Some board
        | false, _ -> None

    member _.ExportRowLayouts() = rowLayoutBoards :> IReadOnlyDictionary<_, _>

    /// <summary>Slot boards by module id; the scope is modeled now and waits for its first consumer (presentation/layout/row-template).</summary>
    member _.RegisterSlotLayoutBoard(id: string, board: LayoutBoardDefinition) =
        if not (String.IsNullOrWhiteSpace id) then
            slotLayoutBoards.[id] <- board

    member _.TryGetSlotLayoutBoard(id: string) : LayoutBoardDefinition option =
        match slotLayoutBoards.TryGetValue id with
        | true, board -> Some board
        | false, _ -> None

    member this.RegisterRowType(definition: RowTypeDef) =
        if String.IsNullOrWhiteSpace definition.Name then invalidArg "definition" "Row type name is required."
        if rowTypes.ContainsKey definition.Name then
            raise (DashSpecParseException($"Duplicate row type '{definition.Name}' in module imports."))
        rowTypes.[definition.Name] <- definition

    member _.DataFlowModule = dataFlowModule
    member _.DataFlowPath = dataFlowPath

    member _.RegisterDataFlow(module': DataFlowModule, path: string) =
        if dataFlowModule.IsSome then
            raise (DashSpecParseException("Module imports declare more than one flow graph."))

        dataFlowModule <- Some module'
        dataFlowPath <- Some path

    member _.FlowImportQualifiers = flowImportQualifiers

    member _.RegisterFlowImportQualifier(qualifier: string) =
        if not (String.IsNullOrWhiteSpace qualifier) then
            flowImportQualifiers.Add qualifier |> ignore

    member _.ExportChartChromePresets() = chartChromePresets :> IReadOnlyDictionary<_, _>
    member _.ExportTooltips() = tooltips :> IReadOnlyDictionary<_, _>
    member _.ExportRowTypes() = rowTypes :> IReadOnlyDictionary<_, _>
    member _.Diagrams = diagrams :> IReadOnlyDictionary<_, _>

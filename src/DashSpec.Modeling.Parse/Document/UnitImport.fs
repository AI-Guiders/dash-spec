namespace DashSpec.Modeling.Parse.Document

open System
open System.Collections.Generic
open System.IO
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse
open DashSpec.Modeling.Parse.Diagram
open DashSpec.Modeling.Parse.Import
open DashSpec.Modeling.Parse.Layout
open DashSpec.Modeling.Parse.Lexing
open DashSpec.Modeling.Parse.Presentation
open DashSpec.Modeling.Parse.Tooltip
open DashSpec.Modeling.Parse.Types
open DashSpec.Modeling.Parse.DataFlow

module UnitImport =

    let private assignLayoutBoard (board: LayoutBoardDefinition) (moduleKind: DocumentModuleKind) (state: ModuleImportState) =
        match moduleKind with
        | DocumentModuleKind.Dashboard ->
            state.AssignToolbarBoard(board, "layout (dashboard toolbar)")
        | DocumentModuleKind.Section ->
            state.AssignLayoutBoard(board, "layout (section board)")

    /// <summary>Resolve a <c>use &lt;preset&gt;</c> chain against the registered
    /// chart chrome presets (language/document/import-namespaces symbol table). The compiler owns resolution:
    /// preset chains fold here — in one place, at unit registration — so consumers
    /// (cards, view slots, runtime chrome) receive an effective property bag and
    /// never re-resolve names. Unknown preset or a <c>use</c> cycle is loud.</summary>
    let private resolveChartChromeChain (state: ModuleImportState) (path: string) (origin: string) (presetId: string) =
        let merged = Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        let visited = HashSet<string>(StringComparer.OrdinalIgnoreCase)
        let mutable current = Some presetId

        while current.IsSome do
            let presetName = current.Value

            if not (visited.Add presetName) then
                raise (
                    DashSpecParseException($"'{path}': {origin} preset chain cycles through '{presetName}'.")
                )

            let mutable preset = Unchecked.defaultof<PresentationBlock>

            if not (state.TryGetChartChromePreset(presetName, &preset)) then
                raise (
                    DashSpecParseException(
                        $"'{path}': {origin} preset '{presetName}' is not declared — import its presentation module (module presentation {presetName})."
                    )
                )

            for entry in preset.Properties do
                merged[entry.Key] <- entry.Value

            current <- preset.UsePreset

        merged :> IReadOnlyDictionary<string, string>

    /// <summary>Compile-time resolution of a registered diagram fragment: <c>chrome use</c>
    /// on the diagram and a <c>use</c> on the fragment presentation fold into effective
    /// properties (explicit diagram/presentation props win over preset values). Two-phase
    /// registration guarantees every presentation unit is already in the symbol table.</summary>
    let private resolveDiagramFragmentPresets (path: string) (fragment: UnitFragment) (state: ModuleImportState) =
        let diagram =
            fragment.Diagram
            |> Option.map (fun diagram ->
                let effective = Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)

                match diagram.UsePreset with
                | Some presetId ->
                    for entry in resolveChartChromeChain state path "diagram chrome" presetId do
                        effective.[entry.Key] <- entry.Value
                | None -> ()

                for entry in diagram.Properties do
                    effective.[entry.Key] <- entry.Value

                // Apply imported `module texts` labels for bound axis columns and table columns when not explicitly set.
                let bindingKeys = [| "x"; "y"; "category"; "value"; "series"; "reference"; "color"; "size"; "from"; "to" |]
                for bk in bindingKeys do
                    match effective.TryGetValue bk with
                    | true, col when not (String.IsNullOrWhiteSpace col) && not (effective.ContainsKey(bk + "_as")) ->
                        match state.TryResolveText(DashSpec.Modeling.Parse.Syntax.LanguageObjectKind.Field, col) with
                        | Some lbl -> effective.[bk + "_as"] <- lbl
                        | None -> ()
                    | _ -> ()

                match effective.TryGetValue "columns" with
                | true, colsRaw when not (String.IsNullOrWhiteSpace colsRaw) ->
                    let colLabels = Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    match effective.TryGetValue "column_labels" with
                    | true, existing when not (String.IsNullOrWhiteSpace existing) ->
                        for line in existing.Split('\n', StringSplitOptions.RemoveEmptyEntries) do
                            let parts = line.Split('=', 2)
                            if parts.Length = 2 then
                                colLabels.[parts.[0].Trim()] <- parts.[1].Trim()
                    | _ -> ()

                    for rawCol in colsRaw.Split(',', StringSplitOptions.RemoveEmptyEntries) do
                        let col = rawCol.Trim()
                        if not (String.IsNullOrWhiteSpace col) && not (colLabels.ContainsKey col) then
                            match state.TryResolveText(DashSpec.Modeling.Parse.Syntax.LanguageObjectKind.Field, col) with
                            | Some lbl -> colLabels.[col] <- lbl
                            | None -> ()

                    if colLabels.Count > 0 then
                        effective.["column_labels"] <- BlockGrammar.serializeColumnLabelMap colLabels
                | _ -> ()

                let cols = TableColumnsBridge.get diagram
                let resolved =
                    { diagram with
                        Properties = effective :> IReadOnlyDictionary<_, _>
                        UsePreset = None }
                TableColumnsBridge.attach resolved cols)

        let presentation =
            fragment.Presentation
            |> Option.map (fun block ->
                match block.UsePreset with
                | Some presetId ->
                    let effective = Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)

                    for entry in resolveChartChromeChain state path "presentation" presetId do
                        effective[entry.Key] <- entry.Value

                    for entry in block.Properties do
                        effective[entry.Key] <- entry.Value

                    { block with
                        Properties = effective :> IReadOnlyDictionary<_, _>
                        UsePreset = None }
                | None -> block)

        { fragment with Diagram = diagram; Presentation = presentation }

    let private builtinsRegistered = ref false

    let ensureBuiltinUnitsRegistered () =
        if not !builtinsRegistered then
            builtinsRegistered := true
            let descriptors : UnitPluginDescriptor list =
                [ { KindKeyword = "defaults"
                    ImportKind = Some ImportKind.Defaults
                    Role = UnitCompileRole.Declaration
                    Project = fun ctx -> box (DashSpec.Modeling.Parse.Defaults.DefaultsProjector.projectEnvelope ctx.Envelope) }
                  { KindKeyword = "texts"
                    ImportKind = Some ImportKind.Texts
                    Role = UnitCompileRole.Declaration
                    Project = fun ctx -> box (DashSpec.Modeling.Parse.Texts.TextsProjector.projectEnvelope ctx.Envelope) }
                  { KindKeyword = "runtime"
                    ImportKind = Some ImportKind.Runtimes
                    Role = UnitCompileRole.Declaration
                    Project = fun ctx -> box (DashSpec.Modeling.Parse.Runtime.RuntimeProjector.projectEnvelope ctx.Envelope) }
                  { KindKeyword = "catalog"
                    ImportKind = None
                    Role = UnitCompileRole.Root
                    Project = fun ctx -> box (DashSpec.Modeling.Parse.Catalog.CatalogParser.parseEnvelope ctx.Envelope) }
                  { KindKeyword = "host"
                    ImportKind = None
                    Role = UnitCompileRole.Root
                    Project = fun ctx -> box (DashSpec.Modeling.Parse.Host.HostProjector.projectEnvelope ctx.Envelope ctx.SpecDirectory) }
                  { KindKeyword = "layout"
                    ImportKind = Some ImportKind.Layouts
                    Role = UnitCompileRole.Declaration
                    Project = fun ctx -> box (LayoutProjector.parseEnvelope ctx.Envelope) }
                  { KindKeyword = "palette"
                    ImportKind = Some ImportKind.Palettes
                    Role = UnitCompileRole.Declaration
                    Project = fun ctx -> box (Palette.PaletteProjector.projectEnvelope ctx.Envelope) }
                  { KindKeyword = "presentation"
                    ImportKind = Some ImportKind.Presentations
                    Role = UnitCompileRole.Declaration
                    Project = fun ctx -> box (PresentationProjector.projectEnvelope ctx.Envelope) }
                  { KindKeyword = "tooltip"
                    ImportKind = Some ImportKind.Tooltips
                    Role = UnitCompileRole.Declaration
                    Project = fun ctx -> box (TooltipProjector.projectEnvelope ctx.Envelope) }
                  { KindKeyword = "transform"
                    ImportKind = Some ImportKind.Transforms
                    Role = UnitCompileRole.Declaration
                    Project = fun ctx -> box (Transform.TransformProjector.projectEnvelope ctx.Envelope) }
                  { KindKeyword = "types"
                    ImportKind = Some ImportKind.Types
                    Role = UnitCompileRole.Declaration
                    Project = fun ctx -> box (TypeProjector.parseTypesModule ctx.Text) }
                  { KindKeyword = "diagram"
                    ImportKind = Some ImportKind.Diagrams
                    Role = UnitCompileRole.Consumer
                    Project = fun ctx -> box (UnitFragmentResolver.foldDiagramModuleWithId ctx.Text) }
                  { KindKeyword = "hotkeys"
                    ImportKind = Some ImportKind.Hotkeys
                    Role = UnitCompileRole.Declaration
                    Project = fun ctx -> box (DashSpec.Modeling.Parse.Hotkeys.HotkeysProjector.projectEnvelope ctx.Envelope) }
                  { KindKeyword = "template"
                    ImportKind = Some ImportKind.Templates
                    Role = UnitCompileRole.Declaration
                    Project = fun ctx -> box (DashSpec.Modeling.Parse.TemplateProjector.projectEnvelope ctx.Envelope) }
                  { KindKeyword = "documentation"
                    ImportKind = Some ImportKind.Documentations
                    Role = UnitCompileRole.Consumer
                    Project =
                        fun ctx ->
                            let env = ctx.Envelope
                            let docs = DashSpec.Modeling.Parse.Syntax.DashSpecAst.collectLeadingDocs (DashSpec.Modeling.Parse.Syntax.DashSpecAstNode.ModuleDeclaration env.ModuleNode)
                            let collectBodyMarkdown (members: DashSpec.Modeling.Parse.Syntax.DashSpecAstNode[]) : string =
                                let parts = ResizeArray<string>()
                                for m in members do
                                    match m with
                                    | DashSpec.Modeling.Parse.Syntax.DashSpecAstNode.Line l when l.Tokens.Length = 1 && l.Tokens.[0].LexKind = DashSpec.Modeling.Parse.Lexing.TokenKind.DocComment ->
                                        parts.Add(l.Tokens.[0].Value)
                                    | DashSpec.Modeling.Parse.Syntax.DashSpecAstNode.Line l when l.Tokens.Length = 1 && l.Tokens.[0].LexKind = DashSpec.Modeling.Parse.Lexing.TokenKind.Raw ->
                                        parts.Add(l.Tokens.[0].Value)
                                    | DashSpec.Modeling.Parse.Syntax.DashSpecAstNode.Line l when l.Tokens.Length = 1 && l.Tokens.[0].LexKind = DashSpec.Modeling.Parse.Lexing.TokenKind.String ->
                                        let v = l.Tokens.[0].Value.Trim()
                                        if not (String.IsNullOrWhiteSpace v) then
                                            parts.Add v
                                    | _ -> ()
                                String.Join("\n", parts).Trim()
                            let parseKindFilters (v: DashSpec.Modeling.Parse.Syntax.PropertyValueSyntax) : DashSpec.Modeling.Parse.Syntax.LanguageObjectKind[] =
                                match v with
                                | DashSpec.Modeling.Parse.Syntax.PropertyValueSyntax.CommaList items
                                | DashSpec.Modeling.Parse.Syntax.PropertyValueSyntax.BracketList items ->
                                    items |> Array.map (fun item -> DashSpec.Modeling.Parse.Syntax.LanguageObjectKind.ofRawKind item.Text)
                                | _ ->
                                    [| DashSpec.Modeling.Parse.Syntax.LanguageObjectKind.ofRawKind v.Text |]
                            let rec projectPageBlock (block: DashSpec.Modeling.Parse.Syntax.BlockDeclarationSyntax) (pageId: string) : DashSpec.Modeling.Parse.Syntax.DocumentationPageDefinition =
                                let headerTitle = DashSpec.Modeling.Parse.Syntax.DashSpecAst.tryTitle (DashSpec.Modeling.Parse.Syntax.DashSpecAstNode.BlockDeclaration block)
                                let view = UnitGrammar.view block.Members
                                let mutable propTitle: string option = None
                                let mutable symbolScope: DashSpec.Modeling.Parse.Syntax.DocumentationSymbolScope option = None
                                let mutable roleFilter: string option = None
                                let mutable localityFilter: string option = None
                                let mutable severityFilter: string option = None
                                let mutable kindFilters: DashSpec.Modeling.Parse.Syntax.LanguageObjectKind[] = [||]
                                let mutable namespaceFilter: string option = None
                                let mutable groupBy: DashSpec.Modeling.Parse.Syntax.DocumentationGroupBy option = None
                                let mutable embeddedReport: string option = None
                                let subSections = ResizeArray<DashSpec.Modeling.Parse.Syntax.DocumentationPageDefinition>()
                                for p in view.Properties do
                                    let v = p.Value.Text.Trim()
                                    match p.KeyPath with
                                    | DashSpec.Modeling.Parse.Syntax.DotSyntax.Ident "title" -> propTitle <- Some v
                                    | DashSpec.Modeling.Parse.Syntax.DotSyntax.Ident "symbols" ->
                                        symbolScope <- DashSpec.Modeling.Parse.Syntax.DocumentationSymbolScope.tryParse v
                                        if symbolScope.IsNone && kindFilters.Length = 0 then
                                            kindFilters <- parseKindFilters p.Value
                                    | DashSpec.Modeling.Parse.Syntax.DotSyntax.Ident "role" -> roleFilter <- Some v
                                    | DashSpec.Modeling.Parse.Syntax.DotSyntax.Ident "locality" -> localityFilter <- Some v
                                    | DashSpec.Modeling.Parse.Syntax.DotSyntax.Ident "severity" -> severityFilter <- Some v
                                    | DashSpec.Modeling.Parse.Syntax.DotSyntax.Ident "kind" ->
                                        kindFilters <- parseKindFilters p.Value
                                        if symbolScope.IsNone then
                                            symbolScope <- Some DashSpec.Modeling.Parse.Syntax.DocumentationSymbolScope.Stdlib
                                    | DashSpec.Modeling.Parse.Syntax.DotSyntax.Ident "namespace" ->
                                        namespaceFilter <- Some v
                                        if symbolScope.IsNone then
                                            symbolScope <- Some DashSpec.Modeling.Parse.Syntax.DocumentationSymbolScope.Stdlib
                                    | DashSpec.Modeling.Parse.Syntax.DotSyntax.Ident "group_by" -> groupBy <- DashSpec.Modeling.Parse.Syntax.DocumentationGroupBy.tryParse v
                                    | DashSpec.Modeling.Parse.Syntax.DotSyntax.Ident "report" -> embeddedReport <- Some v
                                    | _ -> ()
                                for childBlock in view.Blocks do
                                    match childBlock.Opener with
                                    | DashSpec.Modeling.Parse.Syntax.DashSpecBlockOpener.Named(DashSpec.Modeling.Parse.Syntax.DashSpecBlockKeyword.Section, secId)
                                    | DashSpec.Modeling.Parse.Syntax.DashSpecBlockOpener.Named(DashSpec.Modeling.Parse.Syntax.DashSpecBlockKeyword.Page, secId)
                                    | DashSpec.Modeling.Parse.Syntax.DashSpecBlockOpener.Named(DashSpec.Modeling.Parse.Syntax.DashSpecBlockKeyword.Group, secId)
                                    | DashSpec.Modeling.Parse.Syntax.DashSpecBlockOpener.Named(DashSpec.Modeling.Parse.Syntax.DashSpecBlockKeyword.Card, secId) ->
                                        subSections.Add(projectPageBlock childBlock secId)
                                    | _ -> ()
                                let leadingMd =
                                    match docs.TryGetValue block.Id with
                                    | true, d -> d
                                    | false, _ -> ""
                                let bodyMd = collectBodyMarkdown block.Members
                                let md =
                                    [ leadingMd; bodyMd ]
                                    |> List.filter (fun s -> not (String.IsNullOrWhiteSpace s))
                                    |> String.concat "\n\n"
                                { Id = pageId
                                  Title = headerTitle |> Option.orElse propTitle |> Option.defaultValue pageId
                                  Markdown = md
                                  SymbolScope = symbolScope
                                  RoleFilter = roleFilter
                                  LocalityFilter = localityFilter
                                  SeverityFilter = severityFilter
                                  KindFilters = kindFilters
                                  NamespaceFilter = namespaceFilter
                                  GroupBy = groupBy
                                  EmbeddedReportUnit = embeddedReport
                                  Sections = subSections.ToArray() }
                            let mutable title = env.Id
                            let mutable templateId: string option = None
                            let pages = ResizeArray<DashSpec.Modeling.Parse.Syntax.DocumentationPageDefinition>()
                            for c in env.View.Clauses do
                                match c.Kind with
                                | DashSpec.Modeling.Parse.Syntax.ClauseKind.UseClause("template", t)
                                | DashSpec.Modeling.Parse.Syntax.ClauseKind.UsePresetClause t -> templateId <- Some t
                                | _ -> ()
                            for p in env.View.Properties do
                                match p.KeyPath with
                                | DashSpec.Modeling.Parse.Syntax.DotSyntax.Ident "title" -> title <- p.Value.Text
                                | DashSpec.Modeling.Parse.Syntax.DotSyntax.Ident "template" -> templateId <- Some(p.Value.Text.Trim())
                                | _ -> ()
                            for b in env.View.Blocks do
                                match b.Opener with
                                | DashSpec.Modeling.Parse.Syntax.DashSpecBlockOpener.Named(DashSpec.Modeling.Parse.Syntax.DashSpecBlockKeyword.Page, pageId)
                                | DashSpec.Modeling.Parse.Syntax.DashSpecBlockOpener.Named(DashSpec.Modeling.Parse.Syntax.DashSpecBlockKeyword.Section, pageId) ->
                                    pages.Add(projectPageBlock b pageId)
                                | _ -> ()
                            let moduleMd =
                                match docs.TryGetValue env.ModuleNode.Id with
                                | true, d -> d
                                | false, _ -> ""
                            box (
                                { Id = env.Id
                                  Namespace = env.Namespace
                                  Title = title
                                  TemplateId = templateId
                                  Markdown = moduleMd
                                  Pages = pages.ToArray() } : DashSpec.Modeling.Parse.Syntax.DocumentationModuleDocument) } ]
            for d in descriptors do
                UnitProjector.register d

            DashSpec.Modeling.Parse.Toolbar.CommandAliasesParser.unitKey () |> ignore
            DashSpec.Modeling.Parse.Card.SlotRoles.unitKey () |> ignore

    let private registerTypesFile (path: string) (state: ModuleImportState) =
        for def in TypeProjector.parseTypesModule (UnitSource.readUnit path) do
            state.RegisterRowType def

    let private registerDataFlowText (path: string) (text: string) (state: ModuleImportState) =
        let catalog = TypeCatalog.ofDefinitions (state.ExportRowTypes().Values)
        let defaultProvider =
            state.Defaults.Values
            |> Seq.tryPick (fun d -> d.Provider)
            |> Option.map (function
                | DashSpec.Modeling.Parse.Syntax.ProviderBindingSyntax.Infer -> DataFlowProviderBinding.Infer
                | DashSpec.Modeling.Parse.Syntax.ProviderBindingSyntax.Named id -> DataFlowProviderBinding.Named(id.Trim()))
        let defaultTimeZone =
            state.Defaults.Values
            |> Seq.tryPick (fun d -> d.TimeZone)
            |> Option.map (fun tz -> tz.Trim().ToLowerInvariant())
            |> Option.defaultValue ""
        state.RegisterDataFlow(DataFlowProjector.parseModuleWithDefaults text catalog defaultProvider defaultTimeZone, path)

    let private tryUnwrapUnit (text: string) : (DashSpec.Modeling.Parse.Syntax.ParseTree * UnitGrammar.UnitEnvelope) option =
        try
            let tree = DashSpec.Modeling.Parse.Syntax.DashSpecSurfaceSyntax.parse text
            UnitGrammar.tryUnwrapAny tree.Root
            |> Option.map (fun env -> tree, env)
        with _ ->
            None

    let private importKindOfModuleKind (kind: DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind) : ImportKind option =
        ensureBuiltinUnitsRegistered ()
        match kind with
        | DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.Flow _ -> Some ImportKind.Flows
        | DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.Section -> Some ImportKind.Sections
        | _ ->
            let kw = DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.toKeyword kind
            UnitProjector.tryResolve kw |> Option.bind (fun d -> d.ImportKind)

    let private roleOfModuleKind (kind: DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind) : UnitCompileRole =
        ensureBuiltinUnitsRegistered ()
        match kind with
        | DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.Flow _
        | DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.Section -> UnitCompileRole.Consumer
        | _ ->
            let kw = DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.toKeyword kind
            UnitProjector.tryResolve kw
            |> Option.map (fun d -> d.Role)
            |> Option.defaultValue UnitCompileRole.Declaration

    let private registerEnvelopeWithQualifier
        (path: string)
        (text: string)
        (tree: DashSpec.Modeling.Parse.Syntax.ParseTree)
        (env: UnitGrammar.UnitEnvelope)
        (moduleKind: DocumentModuleKind)
        (state: ModuleImportState)
        (qualifier: string option)
        =
        let withQualifier (id: string) (reg: string -> unit) =
            reg id
            match qualifier with
            | Some q when not (String.IsNullOrWhiteSpace q) && not (String.Equals(q, id, StringComparison.OrdinalIgnoreCase)) ->
                let qid = $"{q}.{id}"
                try reg qid with _ -> ()
            | _ -> ()

        state.RegisterUnitDocsFromTree(Some path, tree)

        ensureBuiltinUnitsRegistered ()

        let projectViaDescriptor () =
            let kw = DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.toKeyword env.Kind
            match UnitProjector.tryResolve kw with
            | Some d ->
                d.Project
                    { Text = text
                      Envelope = env
                      SpecDirectory = Path.GetDirectoryName path |> Option.ofObj }
            | None ->
                raise (DashSpecUnitHeaderException($"'{path}': module kind '{kw}' not recognized."))

        match env.Kind with
        | DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.Defaults ->
            let doc = projectViaDescriptor () :?> DashSpec.Modeling.Parse.Defaults.DefaultsDocument
            state.RegisterDefaults(doc.Id, doc)
        | DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.Texts ->
            let doc = projectViaDescriptor () :?> DashSpec.Modeling.Parse.Texts.TextsDocument
            state.RegisterTexts doc
        | DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.Runtime ->
            let doc = projectViaDescriptor () :?> DashSpec.Modeling.Parse.Runtime.RuntimeDocument
            state.RegisterRuntime(doc.Id, path, doc)
        | DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.Layout ->
            let board = projectViaDescriptor () :?> LayoutBoardDefinition
            match board.ModuleScope with
            | Some LayoutScope.Card -> withQualifier env.Id (fun k -> state.RegisterCardLayoutBoard(k, board))
            | Some LayoutScope.Row -> withQualifier env.Id (fun k -> state.RegisterRowLayoutBoard(k, board))
            | Some LayoutScope.Slot -> withQualifier env.Id (fun k -> state.RegisterSlotLayoutBoard(k, board))
            | _ -> assignLayoutBoard board moduleKind state
        | DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.Diagram ->
            let id, fragment = projectViaDescriptor () :?> (string * UnitFragment)
            let resolved = resolveDiagramFragmentPresets path fragment state
            withQualifier id (fun k -> state.RegisterDiagram(k, resolved))
        | DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.Presentation ->
            let doc = projectViaDescriptor () :?> PresentationModuleDocument
            doc.Local
            |> Option.defaultWith (fun () -> raise (DashSpecParseException("@presentation module requires at least one property.")))
            |> fun block -> withQualifier doc.Id (fun k -> state.RegisterChartChromePreset(k, block))
        | DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.Tooltip ->
            let def = projectViaDescriptor () :?> TooltipDefinition
            withQualifier def.Id (fun k -> state.RegisterTooltip(k, def))
        | DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.Types ->
            for def in projectViaDescriptor () :?> System.Collections.Generic.IReadOnlyList<DashSpec.Modeling.Core.RowTypeDef> do
                state.RegisterRowType def
        | DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.Flow _ ->
            registerDataFlowText path text state
        | DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.Palette ->
            let palette = projectViaDescriptor () :?> Palette.PaletteDocument
            withQualifier palette.Id (fun k -> state.RegisterPalette(k, palette))
        | DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.Transform ->
            try
                let block = projectViaDescriptor () :?> Transform.SeriesTransformBlock
                withQualifier env.Id (fun k -> state.RegisterSeriesTransformPreset(k, block))
            with _ ->
                let decl = DashSpec.Modeling.Parse.DataFlow.TransformDeclarationParser.parseDeclaration text
                TransformDeclarations.register decl
        | DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.Section ->
            withQualifier env.Id (fun k -> state.RegisterSectionModule(k, path))
        | DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.Template ->
            let tpl = projectViaDescriptor () :?> DashSpec.Modeling.Parse.TemplateDocument
            withQualifier tpl.Id (fun k -> state.RegisterTemplate(k, tpl))
        | DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.Hotkeys ->
            let hk = projectViaDescriptor () :?> DashSpec.Modeling.Parse.Hotkeys.HotkeysDocument
            withQualifier hk.Id (fun k -> state.RegisterHotkeys(k, hk))
        | DashSpec.Modeling.Parse.Syntax.DashSpecModuleKind.Custom keyword ->
            if UnitProjector.isTrustedOnly keyword && not (UnitSource.isEmbedded path) then
                raise (DashSpecParseException($"'{path}': module kind '{keyword}' is accepted only from built-in modules (stdlib or plugin resources), not from a report directory or Git."))
            state.RegisterUnit(keyword, env.Id, projectViaDescriptor ())
        | _ -> ()

    let private registerEnvelope
        (path: string)
        (text: string)
        (tree: DashSpec.Modeling.Parse.Syntax.ParseTree)
        (env: UnitGrammar.UnitEnvelope)
        (moduleKind: DocumentModuleKind)
        (state: ModuleImportState)
        =
        registerEnvelopeWithQualifier path text tree env moduleKind state None

    let registerUnitFile
        (path: string)
        (moduleKind: DocumentModuleKind)
        (state: ModuleImportState)
        (importKind: ImportKind option)
        =
        if not (UnitSource.existsUnit path) then
            raise (FileNotFoundException($"module file not found: '{path}'.", path))

        let text = UnitSource.readUnit path

        match tryUnwrapUnit text with
        | Some(tree, env) ->
            let otherKind =
                match importKind, importKindOfModuleKind env.Kind with
                | Some expected, Some actual -> expected <> actual
                | _ -> false

            if not otherKind then
                registerEnvelope path text tree env moduleKind state
        | None ->
            match importKind with
            | Some ImportKind.Types -> registerTypesFile path state
            | Some ImportKind.Flows ->
                registerDataFlowText path ("module flow __imported__\n" + text + "\nend flow") state
            | _ ->
                raise (DashSpecUnitHeaderException($"'{path}': module kind not recognized; expected 'module <kind> <id>'."))

    /// <summary>Two-phase registration: all declarations first (full symbol table),
    /// then consumers. Each unit file is unwrapped once and projected from its AST envelope.</summary>
    let registerUnitsInDependencyOrderWithQualifiers
        (paths: (string * ImportKind option * string option) list)
        (moduleKind: DocumentModuleKind)
        (state: ModuleImportState)
        =
        let prepared =
            paths
            |> List.map (fun (path, kind, qualifier) ->
                if not (UnitSource.existsUnit path) then
                    raise (FileNotFoundException($"module file not found: '{path}'.", path))
                let text = UnitSource.readUnit path
                let envOpt = tryUnwrapUnit text
                let role =
                    match envOpt with
                    | Some(_, env) -> roleOfModuleKind env.Kind
                    | None -> UnitCompileRole.Consumer
                role, path, text, envOpt, kind, qualifier)

        for phase in [ UnitCompileRole.Declaration; UnitCompileRole.Consumer ] do
            for role, path, text, envOpt, importKind, qualifier in prepared do
                if role = phase then
                    match envOpt with
                    | Some(tree, env) ->
                        let otherKind =
                            match importKind, importKindOfModuleKind env.Kind with
                            | Some expected, Some actual -> expected <> actual
                            | _ -> false
                        if not otherKind then
                            registerEnvelopeWithQualifier path text tree env moduleKind state qualifier
                    | None ->
                        registerUnitFile path moduleKind state importKind

    let registerUnitsInDependencyOrder
        (paths: (string * ImportKind option) list)
        (moduleKind: DocumentModuleKind)
        (state: ModuleImportState)
        =
        let withNone = paths |> List.map (fun (p, k) -> p, k, None)
        registerUnitsInDependencyOrderWithQualifiers withNone moduleKind state

    do
        ensureBuiltinUnitsRegistered ()

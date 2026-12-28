namespace DashSpec.Modeling.Parse.Document

open System
open System.Collections.Generic
open System.IO
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse
open DashSpec.Modeling.Parse.Card
open DashSpec.Modeling.Parse.Diagram
open DashSpec.Modeling.Parse.Filter
open DashSpec.Modeling.Parse.Import
open DashSpec.Modeling.Parse.Layout
open DashSpec.Modeling.Parse.Lexing
open DashSpec.Modeling.Parse.Palette
open DashSpec.Modeling.Parse.Toolbar
open DashSpec.Modeling.Parse.Types
open DashSpec.Modeling.Parse.DataFlow
open DashSpec.Modeling.Parse.Project

module rec DocumentProjector =

    let private resolveDataFlowFields (shell: ReportCompileContext) =
        let dashflow, path = DataFlowDocumentResolver.resolve shell
        path, dashflow

    let private resolvePrimaryConnectorId (shell: ReportCompileContext) (dashflow: DataFlowModule option) =
        match shell.ConnectorId with
        | Some id when not (String.IsNullOrWhiteSpace id) -> Some id
        | _ ->
            let fromFlow =
                dashflow
                |> Option.bind (fun flow ->
                    flow.Sources
                    |> Array.tryPick (fun src ->
                        match src.Provider with
                        | DataFlowProviderBinding.Named id when not (String.IsNullOrWhiteSpace id) -> Some id
                        | _ -> None))
            match fromFlow with
            | Some id -> Some id
            | None ->
                shell.Includes.Defaults.Values
                |> Seq.tryPick (fun d ->
                    match d.Provider with
                    | Some(DashSpec.Modeling.Parse.Syntax.ProviderBindingSyntax.Named id) when not (String.IsNullOrWhiteSpace id) -> Some(id.Trim())
                    | _ -> None)

    let private applyModuleHeader
        (shell: ReportCompileContext)
        (header: ModuleHeader)
        (diagnostics: ResizeArray<DashSpecDiagnostic>)
        =
        shell.ModuleNamespace <- header.Namespace

        if header.Namespace.IsNone then
            ModuleImportResolver.warnMissingNamespace diagnostics

        for directive in header.Imports do
            shell.ModuleImports.Add directive

    type private ReportCompileResult =
        { Context: ReportCompileContext
          SqlDialect: SqlDialect
          Palette: PaletteDocument option
          DiagramLibraryPath: string option
          ReportTitle: string option }

    let private exportModuleDiagrams (includes: ModuleImportState) =
        if includes.Diagrams.Count = 0 then
            DashboardDocument.emptyModuleDiagrams
        else
            includes.Diagrams
            |> Seq.map (fun kv ->
                let fragment = kv.Value
                let diagram =
                    match fragment.Diagram with
                    | Some d -> d
                    | None -> raise (DashSpecParseException($"Diagram include '{kv.Key}' has no kind block."))

                kv.Key,
                { Diagram = diagram
                  Presentation = fragment.Presentation
                  SeriesTransform = fragment.SeriesTransform
                  Inspect = fragment.Inspect
                  Tooltip = None })
            |> dict
            |> fun map -> Dictionary<string, ModuleDiagramDefinition>(map, StringComparer.OrdinalIgnoreCase) :> IReadOnlyDictionary<_, _>

    let private exportModuleRowTypes (includes: ModuleImportState) =
        if includes.ExportRowTypes().Count = 0 then
            DashboardDocument.emptyRowTypes
        else
            Dictionary<string, DashSpec.Modeling.Core.RowTypeDef>(includes.ExportRowTypes(), StringComparer.OrdinalIgnoreCase)
            :> IReadOnlyDictionary<_, _>

    /// <summary>Reads the kind word after <c>module</c> when the kind's body is a report; the word is returned with its shape.</summary>
    let private tryReadReportWord (reader: TokenReader) : (string * UnitShape) option =
        match reader.TryPeekIdent() with
        | Some word ->
            match UnitProjector.shapeOf word with
            | UnitShape.Declarations -> None
            | shape ->
                reader.ReadIdent() |> ignore
                Some(word, shape)
        | None -> None

    let isBlockModuleFormat (text: string) =
        if String.IsNullOrWhiteSpace text then
            invalidArg "text" "Text is required."

        let reader = ParserUtilities.createReader text
        reader.SkipFileDirectives()
        reader.SkipNewlines()

        if not (reader.TryKeyword "module") then false
        elif (tryReadReportWord reader).IsNone then false
        else
            reader.ReadIdent() |> ignore
            reader.SkipNewlines()

            if reader.IsAt TokenKind.LBrace then
                raise (DashSpecParseException("Brace module format removed; use module dashboard id or module section id with end-block body."))
            else
                not reader.IsEof

    let private composeSectionStandalone
        (reader: TokenReader)
        (moduleWord: string)
        (specDirectory: string option)
        (parseOptions: DashSpecParseOptions)
        (diagnostics: ResizeArray<DashSpecDiagnostic>)
        =
        let sectionId = reader.ReadIdent()
        let result =
            parseSectionReportCompile
                reader
                sectionId
                moduleWord
                ReportCompileMode.SectionStandalone
                specDirectory
                None
                ReportBodyMode.SectionStandalone
                parseOptions
                diagnostics

        if result.Context.Cards.Count = 0 then
            raise (DashSpecParseException($"Standalone @section '{sectionId}' must declare at least one card."))

        let title =
            result.ReportTitle
            |> Option.orElse result.Context.SectionModuleLabel
            |> Option.defaultValue sectionId

        let sections =
            [ { Id = sectionId
                Label = Some title
                CardIds = result.Context.Cards |> Seq.map (fun c -> c.Id) |> Seq.toList :> IReadOnlyList<_>
                ModulePath = None
                LayoutBoard = result.Context.LayoutBoard } ]

        let dashboardFilters =
            ToolbarPlacementResolver.resolveFilterNames
                (result.Context.Filters :> IReadOnlyList<_>)
                (result.Context.DashboardFilters :> IReadOnlyList<_>)
                result.Context.ToolbarBoard

        DocumentCompilePipeline.compileReportModule result.Context

        let cards = SectionParser.assignSections (fun n -> result.Context.Includes.ResolveName n) (result.Context.Cards :> IReadOnlyList<_>) sections

        let dataFlowPath, dashflow = resolveDataFlowFields result.Context

        let documentWithoutGraph =
            { Id = sectionId
              Title = title
              ConnectorId = resolvePrimaryConnectorId result.Context dashflow
              SqlDialect = result.SqlDialect
              DiagramLibraryPath = result.DiagramLibraryPath
              Palette = result.Palette
              ColorPalette = result.Context.ColorPalette
              Layout = result.Context.Layout
              FiltersChrome = result.Context.FiltersChrome
              CardsChrome = result.Context.CardsChrome
              Filters = result.Context.Filters :> IReadOnlyList<_>
              DashboardFilters = dashboardFilters
              Sections = sections
              Cards = cards :> IReadOnlyList<_>
              ToolbarBoard = result.Context.ToolbarBoard
              ModuleExtensions = Some result.Context.ModuleExtensions
              ModuleDiagrams = Some(exportModuleDiagrams result.Context.Includes)
              ModuleChartChromePresets = Some(result.Context.Includes.ExportChartChromePresets())
              ModuleRowLayouts = Some(result.Context.Includes.ExportRowLayouts())
              ModuleTooltips = Some(result.Context.Includes.ExportTooltips())
              Pages = Some(result.Context.Pages :> IReadOnlyList<_>)
              CommandAliases = Some(result.Context.CommandAliases :> IReadOnlyDictionary<_, _>)
              FormatDefaults = result.Context.FormatDefaults
              TimePolicy = result.Context.TimePolicy
              RowTypes = Some(DataFlowDocumentResolver.mergeInferredRowTypes "dashboard module" (exportModuleRowTypes result.Context.Includes) dashflow)
              DataFlowPath = dataFlowPath
              DataFlow = dashflow
              ReportScopeFlow = result.Context.ReportScopeFlow
              FilterFlowPlan = None
              WiringGraph = WiringGraph.empty
              Documentation = Some(result.Context.Includes.ExportDocumentation()) }

        DocumentCompilePipeline.attachFilterFlowWiringAndValidate documentWithoutGraph

    let private resolveSectionModules (includes: ModuleImportState) (sections: IReadOnlyList<SectionDefinition>) : IReadOnlyList<SectionDefinition> =
        let resolved =
            sections |> Seq.map (fun section -> if section.CardIds.Count > 0 then section else { section with ModulePath = includes.TryGetSectionModule section.Id })
        Seq.toList resolved :> IReadOnlyList<_>

    let private parseDashboard (reader: TokenReader) (moduleWord: string) (specDirectory: string option) (parseOptions: DashSpecParseOptions) =
        let dashboardId = reader.ReadIdent()
        let (dashShell: ReportCompileContext), sqlDialect, palette, diagramLibraryPath, (reportTitle: string option) =
            parseDashboardReport reader moduleWord dashboardId specDirectory parseOptions (ResizeArray())

        if reportTitle.IsNone || String.IsNullOrWhiteSpace (reportTitle.Value) then
            raise (DashSpecParseException($"@dashboard '{dashboardId}' report requires a title string."))

        let dashboardFilters =
            ToolbarPlacementResolver.resolveFilterNames
                (dashShell.Filters :> IReadOnlyList<_>)
                (dashShell.DashboardFilters :> IReadOnlyList<_>)
                dashShell.ToolbarBoard

        DocumentCompilePipeline.compileReportModule dashShell

        let cards = SectionParser.assignSections (fun n -> dashShell.Includes.ResolveName n) (dashShell.Cards :> IReadOnlyList<_>) (dashShell.Sections :> IReadOnlyList<_>)

        let dataFlowPath, dashflow = resolveDataFlowFields dashShell

        let documentWithoutGraph =
            { Id = dashboardId
              Title = reportTitle.Value
              ConnectorId = resolvePrimaryConnectorId dashShell dashflow
              SqlDialect = sqlDialect
              DiagramLibraryPath = diagramLibraryPath
              Palette = palette
              ColorPalette = dashShell.ColorPalette
              Layout = dashShell.Layout
              FiltersChrome = dashShell.FiltersChrome
              CardsChrome = dashShell.CardsChrome
              Filters = dashShell.Filters :> IReadOnlyList<_>
              DashboardFilters = dashboardFilters
              Sections = resolveSectionModules dashShell.Includes (dashShell.Sections :> IReadOnlyList<_>)
              Cards = cards :> IReadOnlyList<_>
              ToolbarBoard = dashShell.ToolbarBoard
              ModuleExtensions = Some dashShell.ModuleExtensions
              ModuleDiagrams = Some(exportModuleDiagrams dashShell.Includes)
              ModuleChartChromePresets = Some(dashShell.Includes.ExportChartChromePresets())
              ModuleRowLayouts = Some(dashShell.Includes.ExportRowLayouts())
              ModuleTooltips = Some(dashShell.Includes.ExportTooltips())
              Pages = Some(dashShell.Pages :> IReadOnlyList<_>)
              CommandAliases = Some(dashShell.CommandAliases :> IReadOnlyDictionary<_, _>)
              FormatDefaults = dashShell.FormatDefaults
              TimePolicy = dashShell.TimePolicy
              RowTypes = Some(DataFlowDocumentResolver.mergeInferredRowTypes "dashboard module" (exportModuleRowTypes dashShell.Includes) dashflow)
              DataFlowPath = dataFlowPath
              DataFlow = dashflow
              ReportScopeFlow = dashShell.ReportScopeFlow
              FilterFlowPlan = None
              WiringGraph = WiringGraph.empty
              Documentation = Some(dashShell.Includes.ExportDocumentation()) }

        DocumentCompilePipeline.attachFilterFlowWiringAndValidate documentWithoutGraph

    let parseDocumentWithDiagnostics
        (text: string)
        (specDirectory: string option)
        (parseOptions: DashSpecParseOptions)
        (diagnostics: ResizeArray<DashSpecDiagnostic>)
        =
        if String.IsNullOrWhiteSpace text then
            invalidArg "text" "Text is required."

        let reader = ParserUtilities.createReader text
        reader.SkipNewlines()
        reader.ExpectKeyword "module"

        let doc =
            match tryReadReportWord reader with
            | Some(word, UnitShape.Section) -> composeSectionStandalone reader word specDirectory parseOptions diagnostics
            | Some(word, _) -> parseDashboard reader word specDirectory parseOptions
            | None -> raise (DashSpecParseException("Block module must start with a module kind whose body is a report (dashboard or section)."))

        let mergedDocs = Dictionary<DashSpec.Modeling.Parse.Syntax.LanguageObjectRef, DashSpec.Modeling.Parse.Syntax.DashSpecSymbolDoc>(doc.ResolvedDocumentation)
        for pair in DashSpec.Modeling.Parse.Syntax.DashSpecDocumentationExtractor.indexBySymbol (DashSpec.Modeling.Parse.Syntax.DashSpecDocumentationExtractor.extractFromText None (fun _ -> None) text) do
            if not (mergedDocs.ContainsKey pair.Key) || not (String.IsNullOrWhiteSpace pair.Value.Markdown) then
                mergedDocs.[pair.Key] <- pair.Value

        { doc with Documentation = Some(mergedDocs :> IReadOnlyDictionary<_, _>) }

    let parseDocument (text: string) (specDirectory: string option) (parseOptions: DashSpecParseOptions) =
        parseDocumentWithDiagnostics text specDirectory parseOptions (ResizeArray())

    let parseDocumentDefault (text: string) (specDirectory: string option) =
        parseDocument text specDirectory DashSpecParseOptions.defaultOptions

    let parseSectionEmbedded
        (text: string)
        (expectedSectionId: string)
        (specDirectory: string option)
        (parentFilters: IReadOnlyList<FilterDefinition> option)
        (parseOptions: DashSpecParseOptions)
        =
        if String.IsNullOrWhiteSpace text then invalidArg "text" "Text is required."
        if String.IsNullOrWhiteSpace expectedSectionId then invalidArg "expectedSectionId" "Section id is required."

        let reader = ParserUtilities.createReader text
        reader.SkipNewlines()
        reader.ExpectKeyword "module"
        let moduleWord =
            match tryReadReportWord reader with
            | Some(word, UnitShape.Section) -> word
            | _ -> raise (DashSpecParseException("Embedded section module must be a module kind with the section shape."))
        let sectionId = reader.ReadIdent()

        if not (String.Equals(sectionId, expectedSectionId, StringComparison.OrdinalIgnoreCase)) then
            raise (DashSpecParseException($"Section dashspec for '{expectedSectionId}' must declare @section '{expectedSectionId}', found '{sectionId}'."))

        let result =
            parseSectionReportCompile
                reader
                sectionId
                moduleWord
                ReportCompileMode.SectionEmbedded
                specDirectory
                parentFilters
                ReportBodyMode.SectionEmbedded
                parseOptions
                (ResizeArray())

        if result.Context.Cards.Count = 0 then
            raise (DashSpecParseException($"Section module '{sectionId}' must declare at least one card."))

        DocumentCompilePipeline.compileReportModule result.Context

        result.Context.Includes.RegisterUnitDocs(None, text)

        // language/document/section-modules embed: parent shell owns connect/flow and shared row types; section module contributes report body only.
        // Module shell filters (report-scope declarations) are ignored when embedded — only explicitly local filter blocks travel.
        { SectionId = sectionId
          Label = result.Context.SectionModuleLabel
          Filters = result.Context.ExportedSectionLocalFilters
          Cards = result.Context.Cards :> IReadOnlyList<_>
          LayoutBoard = result.Context.LayoutBoard
          ModuleDiagrams = Some(exportModuleDiagrams result.Context.Includes)
          ModuleChartChromePresets = Some(result.Context.Includes.ExportChartChromePresets())
          ModuleRowLayouts = Some(result.Context.Includes.ExportRowLayouts())
          ModuleTooltips = Some(result.Context.Includes.ExportTooltips())
          Pages = Some(result.Context.Pages :> IReadOnlyList<_>)
          FormatDefaults = result.Context.FormatDefaults
          TimePolicy = result.Context.TimePolicy
          RowTypes = Some DashboardDocument.emptyRowTypes
          DataFlowPath = None
          DataFlow = None
          Documentation = Some(result.Context.Includes.ExportDocumentation()) }

    let readRuntimeManifest (text: string) =
        if not (isBlockModuleFormat text) then None
        else
            let reader = ParserUtilities.createReader text
            reader.SkipNewlines()
            reader.ExpectKeyword "module"
            let moduleKind = match tryReadReportWord reader with Some(word, _) -> word | None -> raise (reader.Unexpected())
            let moduleId = reader.ReadIdent()
            BlockSyntax.beginBlock reader
            reader.SkipNewlines()
            let header = ModuleHeaderParser.parse reader
            let importedRuntimeNamespace =
                header.Imports
                |> Seq.tryPick (fun imp ->
                    if imp.Kind = ImportKind.Runtimes then Some imp.Namespace else None)
            reader.SkipNewlines()

            let rec loop () =
                if reader.IsEof || BlockSyntax.isBlockEnd reader moduleKind (Some moduleId) then importedRuntimeNamespace
                else
                    reader.SkipNewlines()
                    if BlockSyntax.isBlockEnd reader moduleKind (Some moduleId) then importedRuntimeNamespace
                    elif reader.TryKeyword "runtime" then
                        let props = PropertyBlockParser.parse reader PropertySchemas.runtime "runtime" false false
                        match props.TryGetValue "manifest" with
                        | true, value -> Some value
                        | false, _ -> importedRuntimeNamespace
                    elif reader.TryKeyword "configuration" || reader.TryKeyword "connect" || reader.TryKeyword "report" then
                        importedRuntimeNamespace
                    elif reader.TryKeyword "extensions" then
                        skipTopLevelSection reader "extensions"
                        loop ()
                    else
                        raise (reader.Unexpected())

            loop ()

    let readConfigurationValue (text: string) (key: string) =
        if not (isBlockModuleFormat text) then None
        else
            let reader = ParserUtilities.createReader text
            reader.SkipNewlines()
            reader.ExpectKeyword "module"
            let moduleKind = match tryReadReportWord reader with Some(word, _) -> word | None -> raise (reader.Unexpected())
            let moduleId = reader.ReadIdent()
            BlockSyntax.beginBlock reader
            reader.SkipNewlines()
            ModuleHeaderParser.parse reader |> ignore
            reader.SkipNewlines()

            let rec loop () =
                if reader.IsEof || BlockSyntax.isBlockEnd reader moduleKind (Some moduleId) then None
                else
                    reader.SkipNewlines()
                    if BlockSyntax.isBlockEnd reader moduleKind (Some moduleId) then None
                    elif reader.TryKeyword "configuration" then
                        let props = PropertyBlockParser.parse reader PropertySchemas.configuration "configuration" false false
                        match props.TryGetValue key with
                        | true, value -> Some value
                        | false, _ -> None
                    elif reader.TryKeyword "runtime" then
                        skipTopLevelSection reader "runtime"
                        loop ()
                    elif reader.TryKeyword "connect" then
                        skipTopLevelSection reader "connect"
                        loop ()
                    elif reader.TryKeyword "report" then None
                    elif reader.TryKeyword "extensions" then
                        skipTopLevelSection reader "extensions"
                        loop ()
                    else
                        raise (reader.Unexpected())

            loop ()

    let private parseDashboardReport
        (reader: TokenReader)
        (moduleWord: string)
        (dashboardId: string)
        (specDirectory: string option)
        (parseOptions: DashSpecParseOptions)
        (diagnostics: ResizeArray<DashSpecDiagnostic>)
        : ReportCompileContext * SqlDialect * PaletteDocument option * string option * string option =
        let includes = ModuleImportState()
        let mutable moduleExtensions = { EnabledPluginIds = []; Imports = [] }
        let mutable sqlDialect = SqlDialect.TSql
        let mutable palette = None
        let mutable diagramLibraryPath = None
        let mutable paletteUse = None
        let mutable layout = LayoutProjector.defaultGrid ()
        let mutable connectLayoutBoard = None
        let mutable connectToolbarBoard = None
        let mutable flowConnectSymbol = None
        let mutable shell: ReportCompileContext option = None
        let mutable reportTitle = None
        let mutable timePolicyAcc: ReportTimePolicy option = None

        BlockSyntax.beginBlock reader
        reader.SkipNewlines()
        let moduleHeader = ModuleHeaderParser.parse reader

        ModuleImportResolver.applyHeaderImports
            moduleHeader
            specDirectory
            DocumentModuleKind.Dashboard
            includes
            diagnostics

        for d in includes.Defaults.Values do
            match d.SqlDialect with
            | Some dialect -> sqlDialect <- dialect
            | None -> ()
            timePolicyAcc <- ReportTimePolicyParser.mergePolicyOptions timePolicyAcc d.TimePolicy

        let seenCode = ref false

        while not reader.IsEof && not (BlockSyntax.isBlockEnd reader moduleWord (Some dashboardId)) do
            reader.SkipNewlines()
            if BlockSyntax.isBlockEnd reader moduleWord (Some dashboardId) then ()
            elif
                tryParseEnvelopeSection
                    reader
                    DocumentModuleKind.Dashboard
                    specDirectory
                    includes
                    parseOptions
                    (fun v -> sqlDialect <- v)
                    (fun v -> palette <- v)
                    (fun v -> diagramLibraryPath <- v)
                    (fun v -> paletteUse <- v)
                    (fun v -> layout <- v)
                    (fun v -> moduleExtensions <- v)
                    (fun lb -> connectLayoutBoard <- Some lb)
                    (fun tb -> connectToolbarBoard <- Some tb)
                    (fun v -> flowConnectSymbol <- v)
                    (fun props -> timePolicyAcc <- ReportTimePolicyParser.mergeConfiguration timePolicyAcc props)
                    seenCode
            then
                ()
            elif reader.TryKeyword "report" then
                reportTitle <- readOptionalReportTitle reader

                let created =
                    createShell
                        ReportCompileMode.Dashboard
                        specDirectory
                        None
                        None
                        includes
                        paletteUse
                        layout
                        connectLayoutBoard
                        connectToolbarBoard
                        flowConnectSymbol
                        parseOptions
                        moduleExtensions
                        timePolicyAcc

                applyModuleHeader created moduleHeader diagnostics
                shell <- Some created
                let mutable moduleLabel = None
                parseReportBlock reader created ReportBodyMode.DashboardRoot (fun label -> moduleLabel <- Some label)
                if reportTitle.IsNone then reportTitle <- moduleLabel
            else
                raise (reader.Unexpected())


        if not reader.IsEof then
            BlockSyntax.expectBlockEnd reader moduleWord (Some dashboardId)

        match shell with
        | None -> raise (DashSpecParseException("@dashboard module body is empty."))
        | Some s -> s, sqlDialect, palette, diagramLibraryPath, reportTitle

    let private parseSectionReportCompile
        (reader: TokenReader)
        (sectionId: string)
        (moduleWord: string)
        (mode: ReportCompileMode)
        (specDirectory: string option)
        (parentFilters: IReadOnlyList<FilterDefinition> option)
        (reportMode: ReportBodyMode)
        (parseOptions: DashSpecParseOptions)
        (diagnostics: ResizeArray<DashSpecDiagnostic>)
        =
        let includes = ModuleImportState()
        let mutable moduleExtensions = { EnabledPluginIds = []; Imports = [] }
        let mutable sqlDialect = SqlDialect.TSql
        let mutable palette = None
        let mutable diagramLibraryPath = None
        let mutable paletteUse = None
        let mutable layout = LayoutProjector.defaultGrid ()
        let mutable connectLayoutBoard = None
        let mutable connectToolbarBoard = None
        let mutable flowConnectSymbol = None
        let mutable shell: ReportCompileContext option = None
        let mutable reportTitle = None
        let mutable timePolicyAcc: ReportTimePolicy option = None

        BlockSyntax.beginBlock reader
        reader.SkipNewlines()
        let moduleHeader = ModuleHeaderParser.parse reader

        ModuleImportResolver.applyHeaderImports
            moduleHeader
            specDirectory
            DocumentModuleKind.Section
            includes
            diagnostics

        for d in includes.Defaults.Values do
            match d.SqlDialect with
            | Some dialect -> sqlDialect <- dialect
            | None -> ()
            timePolicyAcc <- ReportTimePolicyParser.mergePolicyOptions timePolicyAcc d.TimePolicy

        let seenCode = ref false

        while not reader.IsEof && not (BlockSyntax.isBlockEnd reader moduleWord (Some sectionId)) do
            reader.SkipNewlines()
            if BlockSyntax.isBlockEnd reader moduleWord (Some sectionId) then ()
            elif
                tryParseEnvelopeSection
                    reader
                    DocumentModuleKind.Section
                    specDirectory
                    includes
                    parseOptions
                    (fun v -> sqlDialect <- v)
                    (fun v -> palette <- v)
                    (fun v -> diagramLibraryPath <- v)
                    (fun v -> paletteUse <- v)
                    (fun v -> layout <- v)
                    (fun v -> moduleExtensions <- v)
                    (fun lb -> connectLayoutBoard <- Some lb)
                    (fun tb -> connectToolbarBoard <- Some tb)
                    (fun v -> flowConnectSymbol <- v)
                    (fun props -> timePolicyAcc <- ReportTimePolicyParser.mergeConfiguration timePolicyAcc props)
                    seenCode
            then
                ()
            elif reader.TryKeyword "report" then
                reportTitle <- readOptionalReportTitle reader

                let created =
                    createShell
                        mode
                        specDirectory
                        (Some sectionId)
                        parentFilters
                        includes
                        paletteUse
                        layout
                        connectLayoutBoard
                        connectToolbarBoard
                        flowConnectSymbol
                        parseOptions
                        moduleExtensions
                        timePolicyAcc

                applyModuleHeader created moduleHeader diagnostics
                shell <- Some created
                let mutable moduleLabel = None
                parseReportBlock reader created reportMode (fun label -> moduleLabel <- Some label)

                if created.SectionModuleLabel.IsNone then
                    created.SectionModuleLabel <- moduleLabel

                if reportTitle.IsNone then reportTitle <- moduleLabel
            else
                raise (reader.Unexpected())


        if not reader.IsEof then
            BlockSyntax.expectBlockEnd reader moduleWord (Some sectionId)

        match shell with
        | None -> raise (DashSpecParseException($"@section '{sectionId}' module body is empty."))
        | Some s ->
            { Context = s
              SqlDialect = sqlDialect
              Palette = palette
              DiagramLibraryPath = diagramLibraryPath
              ReportTitle = reportTitle }

    let private tryParseEnvelopeSection
        (reader: TokenReader)
        (moduleKind: DocumentModuleKind)
        (specDirectory: string option)
        (includes: ModuleImportState)
        (parseOptions: DashSpecParseOptions)
        (setSqlDialect: SqlDialect -> unit)
        (setPalette: PaletteDocument option -> unit)
        (setDiagramLibraryPath: string option -> unit)
        (setPaletteUse: string option -> unit)
        (setLayout: LayoutDefinition -> unit)
        (setModuleExtensions: ModuleExtensionsDefinition -> unit)
        (setLayoutBoard: LayoutBoardDefinition -> unit)
        (setToolbarBoard: LayoutBoardDefinition -> unit)
        (setFlowConnectSymbol: string option -> unit)
        (mergeTimeConfiguration: IReadOnlyDictionary<string, string> -> unit)
        (seenCode: bool ref)
        =
        if reader.TryKeyword "runtime" then
            let props = PropertyBlockParser.parse reader PropertySchemas.runtime "runtime" false false
            props.TryGetValue "manifest" |> ignore
            seenCode.Value <- true
            reader.SkipNewlines()
            true
        elif reader.TryKeyword "configuration" then
            let props = PropertyBlockParser.parse reader PropertySchemas.configuration "configuration" false false

            match props.TryGetValue "sqldialect" with
            | true, dialectRaw -> setSqlDialect (SqlDialectParser.parse dialectRaw)
            | false, _ -> ()

            match props.TryGetValue "diagramlibrary" with
            | true, path -> setDiagramLibraryPath (Some path)
            | false, _ -> ()

            mergeTimeConfiguration props
            seenCode.Value <- true
            reader.SkipNewlines()
            true
        else
                if reader.TryKeyword "aliases" then
                    includes.RegisterAliases(DashSpec.Modeling.Parse.Alias.AliasBlockParser.parse reader)
                    reader.SkipNewlines()
                    seenCode.Value <- true
                    true
                elif reader.TryKeyword "extensions" then
                    setModuleExtensions (Card.ModuleExtensionsParser.parse reader)
                    reader.SkipNewlines()
                    true
                elif reader.TryKeyword "wiring" then
                    raise (DashSpecParseException("Module section 'wiring' was removed; use 'connect' (palette, flow, layout)."))
                elif reader.TryKeyword "connect" then
                    let wiredPalette, layout, layoutBoard, toolbarBoard, flowSymbol = parseConnectBlock reader
                    setLayout layout
                    if layoutBoard.IsSome then setLayoutBoard layoutBoard.Value
                    if toolbarBoard.IsSome then setToolbarBoard toolbarBoard.Value
                    match wiredPalette with
                    | Some id -> setPalette (Some(includes.ResolvePalette id))
                    | None -> ()
                    setPaletteUse wiredPalette
                    setFlowConnectSymbol flowSymbol
                    seenCode.Value <- true
                    reader.SkipNewlines()
                    true
                else false

    let private parseConnectBlock (reader: TokenReader) : string option * LayoutDefinition * LayoutBoardDefinition option * LayoutBoardDefinition option * string option =
        let paletteUse = ref (None: string option)
        let layout = ref (LayoutProjector.defaultGrid ())
        let layoutBoard = ref (None: LayoutBoardDefinition option)
        let toolbarBoard = ref (None: LayoutBoardDefinition option)
        let flowConnectSymbol = ref (None: string option)

        BlockSyntax.beginBlock reader
        reader.SkipNewlines()

        let onUse () =
            let useKind = reader.ReadIdent()

            if String.Equals(useKind, "connector", StringComparison.OrdinalIgnoreCase) then
                raise (DashSpecParseException("use connector was removed; declare 'use provider <id>' on dashflow source nodes."))
            elif String.Equals(useKind, "provider", StringComparison.OrdinalIgnoreCase) then
                raise (DashSpecParseException("use provider belongs on dashflow source nodes, not in connect { }."))
            elif String.Equals(useKind, "palette", StringComparison.OrdinalIgnoreCase) then
                paletteUse.Value <- Some(AccessorGrammar.readQualifiedName reader)
            elif String.Equals(useKind, "flow", StringComparison.OrdinalIgnoreCase) then
                flowConnectSymbol.Value <- Some(AccessorGrammar.readQualifiedName reader)
            else
                raise (DashSpecParseException($"connect use must be palette or flow, got '{useKind}'."))

        let onLayout () =
            match reader.TryPeekIdent() with
            | Some kind when String.Equals(kind, "grid", StringComparison.OrdinalIgnoreCase) ->
                layout.Value <- LayoutProjector.parseGrid reader
            | Some kind when String.Equals(kind, "board", StringComparison.OrdinalIgnoreCase) ->
                reader.ReadIdent() |> ignore
                layoutBoard.Value <- Some(LayoutProjector.parseBoard reader)
            | _ -> raise (reader.Unexpected("layout grid or layout board"))

        let members: BlockGrammar.ContainerMember list =
            [ BlockGrammar.ChildKeyword("use", fun _ -> onUse ())
              BlockGrammar.ChildKeyword("layout", fun _ -> onLayout ()) ]

        while not (BlockSyntax.isBlockEnd reader "connect" None) && not reader.IsEof do
            reader.SkipNewlines()

            if BlockSyntax.isBlockEnd reader "connect" None then ()
            elif not (BlockGrammar.tryDispatchChild reader members) then
                raise (reader.Unexpected())

        BlockSyntax.expectBlockEnd reader "connect" (None: string option)
        paletteUse.Value, layout.Value, layoutBoard.Value, toolbarBoard.Value, flowConnectSymbol.Value

    let private parseReportDefaultsBlock (reader: TokenReader) (shell: ReportCompileContext) (blockKeyword: string) =
        shell.FormatDefaults <-
            DefaultsBlockParser.parse reader blockKeyword shell.FormatDefaults shell.FilterDefaults

    let private parseReportBlock (reader: TokenReader) (shell: ReportCompileContext) (mode: ReportBodyMode) (setModuleLabel: string -> unit) =
        let reportFlowBuilder = ReportScopeFlowParser.createBuilder ()

        BlockSyntax.beginBlock reader
        reader.SkipNewlines()

        let onTitle () =
            reader.Expect TokenKind.Eq
            setModuleLabel (reader.ReadString())
            reader.SkipNewlines()

        let onType () =
            let rowType = TypeProjector.parseTypeBlockAfterKeyword reader
            shell.Includes.RegisterRowType rowType
            reader.SkipNewlines()

        let onStandalone () =
            if mode = ReportBodyMode.SectionEmbedded then
                skipStandaloneBlock reader shell
            else
                parseStandaloneBlock reader shell

        let onPage () =
            let pageId = reader.ReadIdent()
            if String.IsNullOrWhiteSpace pageId then
                raise (DashSpecParseException("page requires id."))
            parsePageBlock reader shell pageId

        let onCommands () =
            for pair in CommandAliasesParser.parse reader do
                shell.CommandAliases.[pair.Key] <- pair.Value
            reader.SkipNewlines()

        let onDefaults () = parseReportDefaultsBlock reader shell "defaults"

        let onDefault () = parseReportDefaultsBlock reader shell "default"

        let onCards () =
            if not (reader.TryKeyword "chrome") then
                raise (DashSpecParseException("cards requires chrome block (cards chrome … end chrome)."))
            shell.CardsChrome <- Some(Card.CardsChromeParser.parse reader)
            reader.SkipNewlines()

        let onFilters () =
            match reader.TryPeekIdent() with
            | Some next when
                String.Equals(next, "dashboard", StringComparison.OrdinalIgnoreCase)
                || String.Equals(next, "chrome", StringComparison.OrdinalIgnoreCase)
                ->
                ReportBodyParser.parseFiltersChromePublic reader shell true
                reader.SkipNewlines()
            | _ -> parseFiltersBlock reader shell mode

        let onToolbar () =
            ReportBodyParser.parseFiltersChromePublic reader shell true
            reader.SkipNewlines()

        let members: BlockGrammar.ContainerMember list =
            [ BlockGrammar.ChildKeyword("title", fun _ -> onTitle ())
              BlockGrammar.ChildKeyword("type", fun _ -> onType ())
              BlockGrammar.ChildKeyword("standalone", fun _ -> onStandalone ())
              BlockGrammar.ChildKeyword("page", fun _ -> onPage ())
              BlockGrammar.ChildKeyword("commands", fun _ -> onCommands ())
              BlockGrammar.ChildKeyword("defaults", fun _ -> onDefaults ())
              BlockGrammar.ChildKeyword("default", fun _ -> onDefault ())
              BlockGrammar.ChildKeyword("cards", fun _ -> onCards ())
              BlockGrammar.ChildKeyword("filters", fun _ -> onFilters ())
              BlockGrammar.ChildKeyword("toolbar", fun _ -> onToolbar ()) ]

        while not (BlockSyntax.isBlockEnd reader "report" None) && not reader.IsEof do
            reader.SkipNewlines()
            ModuleImportGuard.rejectModuleImportInBody reader "Report"

            if BlockSyntax.isBlockEnd reader "report" None then ()
            elif BlockGrammar.tryDispatchChild reader members then ()
            elif ReportScopeFlowParser.tryAddQualifiedBlock reader reportFlowBuilder "Report" then
                reader.SkipNewlines()
            elif ReportBodyParser.tryParseStatement reader shell then ()
            else
                raise (reader.Unexpected())

        shell.ReportScopeFlow <- ReportScopeFlowParser.toDefinition reportFlowBuilder
        BlockSyntax.expectBlockEnd reader "report" (None: string option)

    let private parsePageBlock (reader: TokenReader) (shell: ReportCompileContext) (pageId: string) =
        if shell.Pages |> Seq.exists (fun page -> String.Equals(page.Id, pageId, StringComparison.OrdinalIgnoreCase)) then
            raise (DashSpecParseException($"Report declares duplicate page id '{pageId}'."))

        let pageTitle = ref None
        let pageLayout = ref None
        let usageDateDerive = ref None
        let pageDisplayBindings: IReadOnlyDictionary<string, string> option ref = ref None
        let pageFlowBuilder = ReportScopeFlowParser.createBuilder ()
        let pageFilterDefaults = FilterScopeDefaults.create ()

        BlockSyntax.beginBlock reader
        reader.SkipNewlines()
        let previousPageId = shell.CurrentPageId
        shell.CurrentPageId <- Some pageId

        let onTitle () =
            reader.Expect TokenKind.Eq
            pageTitle.Value <- Some(reader.ReadString())
            reader.SkipNewlines()

        let onToolbar () =
            if reader.TryPeekIdent() |> Option.exists (fun next -> String.Equals(next, "chrome", StringComparison.OrdinalIgnoreCase)) then
                ReportBodyParser.parseFiltersChromePublic reader shell false
            else
                raise (
                    DashSpecParseException(
                        $"Page '{pageId}': inline toolbar filter lists removed; use page show flow: filter -> [toolbar] chrome.page.{pageId}."
                    )
                )

            reader.SkipNewlines()

        let onDerive () =
            usageDateDerive.Value <- Some(Card.FilterDeriveParser.parse reader pageId)

        let onBind () =
            if not (reader.TryKeyword "display") then
                raise (DashSpecParseException($"Page '{pageId}': only bind display is supported on pages."))

            if pageDisplayBindings.Value.IsSome then
                raise (DashSpecParseException($"Page '{pageId}': duplicate bind display block."))

            pageDisplayBindings.Value <- Some(Display.DisplayBindingParser.parse reader pageId)

        let onDefaults () =
            DefaultsBlockParser.parse reader "defaults" ReportFormatDefaults.empty pageFilterDefaults |> ignore

        let onDefault () =
            DefaultsBlockParser.parse reader "default" ReportFormatDefaults.empty pageFilterDefaults |> ignore

        let members: BlockGrammar.ContainerMember list =
            [ BlockGrammar.ChildKeyword("title", fun _ -> onTitle ())
              BlockGrammar.ChildKeyword("toolbar", fun _ -> onToolbar ())
              BlockGrammar.ChildKeyword("derive", fun _ -> onDerive ())
              BlockGrammar.ChildKeyword("bind", fun _ -> onBind ())
              BlockGrammar.ChildKeyword("defaults", fun _ -> onDefaults ())
              BlockGrammar.ChildKeyword("default", fun _ -> onDefault ()) ]

        while not (BlockSyntax.isBlockEnd reader "page" (Some pageId)) && not reader.IsEof do
            reader.SkipNewlines()
            ModuleImportGuard.rejectModuleImportInBody reader $"Page '{pageId}'"

            if BlockSyntax.isBlockEnd reader "page" (Some pageId) then ()
            elif reader.TryKeyword "layout" then
                pageLayout.Value <- Some(LayoutProjector.parseBoard reader)
                reader.SkipNewlines()
            elif BlockGrammar.tryDispatchChild reader members then ()
            elif ReportScopeFlowParser.tryAddQualifiedBlock reader pageFlowBuilder $"Page '{pageId}'" then
                reader.SkipNewlines()
            elif ReportBodyParser.tryParseStatement reader shell then ()
            else
                raise (reader.Unexpected())

        let pageTitle = pageTitle.Value
        let pageLayout = pageLayout.Value
        let usageDateDerive = usageDateDerive.Value
        let pageDisplayBindings = pageDisplayBindings.Value

        BlockSyntax.expectBlockEnd reader "page" (Some pageId)
        shell.CurrentPageId <- previousPageId

        shell.Pages.Add
            { Id = pageId
              Title = pageTitle
              LayoutBoard = pageLayout
              SectionId = shell.SectionModuleId
              ToolbarBoard = None
              UsageDateDerive = usageDateDerive
              FilterDefaults = FilterScopeDefaults.toReadOnly pageFilterDefaults
              DisplayBindings = pageDisplayBindings
              ScopeFlow = ReportScopeFlowParser.toDefinition pageFlowBuilder }

        reader.SkipNewlines()


    let private parseStandaloneBlock (reader: TokenReader) (shell: ReportCompileContext) =
        BlockSyntax.beginBlock reader
        reader.SkipNewlines()
        let standaloneFilterDefaults = FilterScopeDefaults.create ()
        FilterScopeDefaults.merge standaloneFilterDefaults shell.FilterDefaults

        let resolveFilterProperty (filterName: string) (property: string) =
            FilterScopeDefaults.resolveProperty [ standaloneFilterDefaults; shell.FilterDefaults ] filterName property

        let onDefaults () =
            DefaultsBlockParser.parse reader "defaults" ReportFormatDefaults.empty standaloneFilterDefaults |> ignore

        let onDefault () =
            DefaultsBlockParser.parse reader "default" ReportFormatDefaults.empty standaloneFilterDefaults |> ignore

        let onFilter () =
            shell.Filters.Add(FilterParser.parse reader resolveFilterProperty)
            reader.SkipNewlines()

        let onToolbar () =
            ReportBodyParser.parseFiltersChromePublic reader shell true
            reader.SkipNewlines()

        let members: BlockGrammar.ContainerMember list =
            [ BlockGrammar.ChildKeyword("defaults", fun _ -> onDefaults ())
              BlockGrammar.ChildKeyword("default", fun _ -> onDefault ())
              BlockGrammar.ChildKeyword("filter", fun _ -> onFilter ())
              BlockGrammar.ChildKeyword("toolbar", fun _ -> onToolbar ())
              BlockGrammar.ChildKeyword("filters", fun _ -> onToolbar ()) ]

        while not (BlockSyntax.isBlockEnd reader "standalone" None) && not reader.IsEof do
            reader.SkipNewlines()

            if BlockSyntax.isBlockEnd reader "standalone" None then ()
            elif not (BlockGrammar.tryDispatchChild reader members) then
                raise (reader.Unexpected())

        BlockSyntax.expectBlockEnd reader "standalone" (None: string option)

    let private skipStandaloneBlock (reader: TokenReader) (shell: ReportCompileContext) =
        BlockSyntax.beginBlock reader
        reader.SkipNewlines()
        let standaloneFilterDefaults = FilterScopeDefaults.create ()
        FilterScopeDefaults.merge standaloneFilterDefaults shell.FilterDefaults

        let resolveFilterProperty (filterName: string) (property: string) =
            FilterScopeDefaults.resolveProperty [ standaloneFilterDefaults; shell.FilterDefaults ] filterName property

        let onDefaults () =
            DefaultsBlockParser.parse reader "defaults" ReportFormatDefaults.empty standaloneFilterDefaults |> ignore
            reader.SkipNewlines()

        let onDefault () =
            DefaultsBlockParser.parse reader "default" ReportFormatDefaults.empty standaloneFilterDefaults |> ignore
            reader.SkipNewlines()

        let onFilter () =
            FilterParser.parse reader resolveFilterProperty |> ignore
            reader.SkipNewlines()

        let onToolbar () =
            if reader.TryKeyword "dashboard" then
                ToolbarPlacementParser.discard reader "filters dashboard"
            elif reader.TryKeyword "chrome" then
                FiltersChromeParser.parse reader |> ignore
            else
                ToolbarPlacementParser.discard reader "toolbar"
            reader.SkipNewlines()

        let members: BlockGrammar.ContainerMember list =
            [ BlockGrammar.ChildKeyword("defaults", fun _ -> onDefaults ())
              BlockGrammar.ChildKeyword("default", fun _ -> onDefault ())
              BlockGrammar.ChildKeyword("filter", fun _ -> onFilter ())
              BlockGrammar.ChildKeyword("toolbar", fun _ -> onToolbar ())
              BlockGrammar.ChildKeyword("filters", fun _ -> onToolbar ()) ]

        while not (BlockSyntax.isBlockEnd reader "standalone" None) && not reader.IsEof do
            reader.SkipNewlines()

            if BlockSyntax.isBlockEnd reader "standalone" None then ()
            elif not (BlockGrammar.tryDispatchChild reader members) then
                raise (reader.Unexpected())

        BlockSyntax.expectBlockEnd reader "standalone" (None: string option)

    /// GDL-table filter rows inside `filters` (language/diagram/column-as deferred step family, language/block-grammar/table-columns-pipe-table grammar):
    /// header row declares attributes, each row desugars into the same FilterDefinition IR.
    /// language/construct/multi-form-constructs: the table side rides the construct declaration — vocabulary, header/unset
    /// semantics and the row loop are kernel-shared; cells→IR + validateSemantics stay here.
    module private FilterTableParser =

        let private parseKind (id: string) (raw: string) =
            match raw.Trim().ToLowerInvariant() with
            | "date" -> FilterKind.Date
            | "field" -> FilterKind.Field
            | "top" -> FilterKind.Top
            | other -> raise (DashSpecParseException($"filters table bind for '{id}' must be date, field or top, got '{other}'."))

        let declaration
            (resolveProperty: string -> string -> string option)
            (addFilter: FilterDefinition -> unit)
            : Construct.Declaration<FilterDefinition>
            =
            let cellsToFilter (m: Map<string, string>) : FilterDefinition =
                match Construct.tryCell m "id" with
                | Some id ->
                    let kindCell =
                        match Construct.tryCell m "bind" with
                        | Some bind -> bind.Trim()
                        | None -> raise (DashSpecParseException($"filters table row '{id}' requires a 'bind' cell (date, field, top)."))

                    let kind = parseKind id kindCell

                    let strAttr (name: string) = Construct.tryCell m name

                    let columnReference = strAttr "column"
                    let label = strAttr "label"
                    let widget = strAttr "widget"
                    let density = strAttr "density"
                    // presentation/filter/widget-role-contract: legacy widget words migrate: chips -> inline, others -> collapsed.
                    let density =
                        match density with
                        | Some d -> Some d
                        | None ->
                            match kind, widget with
                            | FilterKind.Field, Some w when w.Equals("chips", StringComparison.OrdinalIgnoreCase) -> Some "inline"
                            | FilterKind.Field, Some w when w.Equals("combobox", StringComparison.OrdinalIgnoreCase) || w.Equals("select", StringComparison.OrdinalIgnoreCase) -> Some "collapsed"
                            | _ -> None

                    let singleSelect =
                        match Construct.tryCell m "single" with
                        | Some v ->
                            match v.Trim().ToLowerInvariant() with
                            | "true" -> true
                            | "false" -> false
                            | other ->
                                raise (
                                    DashSpecParseException(
                                        $"filters table 'single' for '{id}' must be true or false, got '{other}'."
                                    )
                                )
                        | None -> false

                    // Filter values ride the platform's own vocabulary: scope defaults first (same as the
                    // nested form), then the row cell — range (date), limit (top); 'default' is rejected by design.
                    let defaultExpression =
                        match FilterParser.resolveInitialExpression kind (id.Trim()) resolveProperty with
                        | Some expr -> Some expr
                        | None ->
                            match kind with
                            | FilterKind.Date -> Construct.tryCell m "range"
                            | FilterKind.Top -> Construct.tryCell m "limit"
                            | _ -> None

                    let props =
                        let d = Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)

                        for key in [ "min"; "max" ] do
                            match Construct.tryCell m key with
                            | Some v -> d.[key] <- v
                            | None -> ()

                        d :> IReadOnlyDictionary<string, string>

                    // One shared semantics path with the nested form: date range normalization
                    // (today → today..today for day widgets), widget vocabulary, top min/max/limit rules.
                    let defaultExpression, minValue, maxValue =
                        FilterParser.validateSemantics
                            kind
                            (id.Trim())
                            defaultExpression
                            widget
                            density
                            columnReference
                            props
                            singleSelect

                    let filter =
                        { Kind = kind
                          Name = id.Trim()
                          DefaultExpression = defaultExpression
                          ColumnReference = columnReference
                          Label = label
                          Density = density
                          Widget = widget
                          MinValue = minValue
                          MaxValue = maxValue
                          GrainFilterName = strAttr "grain"
                          SingleSelect = singleSelect
                          LayoutRef = strAttr "ref"
                          BindScopeHint = strAttr "bind_scope"
                          GrainLabels = None
                          ApplyMode = "auto"
                          Placement = None
                          DependsOn = strAttr "depends" }

                    filter
                | None -> raise (DashSpecParseException("filters table row requires a non-empty 'id' cell."))

            { Name = "filters"
              Vocabulary =
                [ "id"; "bind"; "column"; "label"; "widget"; "density"; "ref"; "single"; "grain"; "min"; "max"; "bind_scope"; "range"; "limit"; "depends" ]
              CellsToRow = cellsToFilter
              ConstructRow = addFilter }

    let private parseFiltersBlock (reader: TokenReader) (shell: ReportCompileContext) (mode: ReportBodyMode) =
        let blockFilterDefaults = FilterScopeDefaults.create ()
        FilterScopeDefaults.merge blockFilterDefaults shell.FilterDefaults

        let resolveFilterProperty (filterName: string) (property: string) =
            FilterScopeDefaults.resolveProperty [ blockFilterDefaults; shell.FilterDefaults ] filterName property

        let onDefaults () =
            shell.FormatDefaults <-
                DefaultsBlockParser.parse reader "defaults" shell.FormatDefaults blockFilterDefaults

        let onDefault () =
            shell.FormatDefaults <-
                DefaultsBlockParser.parse reader "default" shell.FormatDefaults blockFilterDefaults

        let onFilter () =
            let filter = FilterParser.parse reader resolveFilterProperty

            if mode = ReportBodyMode.SectionEmbedded then
                shell.SectionLocalFilters.Add filter
            else
                // `standalone` blocks and the module-scope `filters` block describe the same filter for two modes;
                // the one parsed first (standalone) wins so a section opened standalone does not declare it twice.
                let alreadyDeclared =
                    shell.Filters
                    |> Seq.exists (fun existing -> String.Equals(existing.Name, filter.Name, StringComparison.OrdinalIgnoreCase))

                if not alreadyDeclared then
                    shell.Filters.Add filter

            reader.SkipNewlines()

        let addFilter (filter: FilterDefinition) =
            let resolvedLabel =
                match filter.Label with
                | Some l when not (String.IsNullOrWhiteSpace l) -> Some l
                | _ ->
                    shell.Includes.TryResolveText(DashSpec.Modeling.Parse.Syntax.LanguageObjectKind.Filter, filter.Name)
                    |> Option.orElseWith (fun () ->
                        match filter.ColumnReference with
                        | Some c when not (String.IsNullOrWhiteSpace c) ->
                            shell.Includes.TryResolveText(DashSpec.Modeling.Parse.Syntax.LanguageObjectKind.Field, c)
                        | _ -> None)

            let filter = { filter with Label = resolvedLabel }

            if mode = ReportBodyMode.SectionEmbedded then
                shell.SectionLocalFilters.Add filter
            else
                let alreadyDeclared =
                    shell.Filters
                    |> Seq.exists (fun existing -> String.Equals(existing.Name, filter.Name, StringComparison.OrdinalIgnoreCase))

                if not alreadyDeclared then
                    shell.Filters.Add filter

        let filterDecl = FilterTableParser.declaration resolveFilterProperty addFilter

        let members: BlockGrammar.ContainerMember list =
            [ BlockGrammar.ChildKeyword("defaults", fun _ -> onDefaults ())
              BlockGrammar.ChildKeyword("default", fun _ -> onDefault ())
              BlockGrammar.ChildKeyword("filter", fun _ -> onFilter ())
              BlockGrammar.TableConstruct(Construct.createTableConsumer filterDecl) ]

        BlockGrammar.parseKeywordContainer reader "filters" "filters block" members None |> ignore

    let private skipTopLevelSection (reader: TokenReader) (endKind: string) =
        BlockSyntax.beginBlock reader
        reader.SkipNewlines()

        while not (BlockSyntax.isBlockEnd reader endKind None) && not reader.IsEof do
            reader.SkipNewlines()

            if BlockSyntax.isBlockEnd reader endKind None then ()
            elif reader.IsAt TokenKind.LBrace then
                skipBlock reader
            else
                while not (reader.IsOnNewline()) && not reader.IsEof do
                    reader.Advance()

        BlockSyntax.expectBlockEnd reader endKind (None: string option)

    let private skipBlock (reader: TokenReader) =
        reader.Expect TokenKind.LBrace
        let mutable depth = 1

        while depth > 0 && not reader.IsEof do
            if reader.IsAt TokenKind.LBrace then
                reader.Advance()
                depth <- depth + 1
            elif reader.IsAt TokenKind.RBrace then
                reader.Advance()
                depth <- depth - 1
            else
                reader.Advance()

    let private createShell
        (mode: ReportCompileMode)
        (specDirectory: string option)
        (sectionModuleId: string option)
        (parentFilters: IReadOnlyList<FilterDefinition> option)
        (includes: ModuleImportState)
        (paletteUse: string option)
        (layout: LayoutDefinition)
        (layoutBoard: LayoutBoardDefinition option)
        (toolbarBoard: LayoutBoardDefinition option)
        (flowConnectSymbol: string option)
        (parseOptions: DashSpecParseOptions)
        (moduleExtensions: ModuleExtensionsDefinition)
        (timePolicy: ReportTimePolicy option)
        =
        if layoutBoard.IsSome && includes.LayoutBoard.IsSome then
            raise (DashSpecParseException("Section module declares more than one card layout board."))

        if toolbarBoard.IsSome && includes.ToolbarBoard.IsSome then
            raise (DashSpecParseException("Dashboard module declares more than one toolbar layout board."))

        let shell = ReportCompileContext(mode)
        shell.SpecDirectory <- specDirectory
        shell.SectionModuleId <- sectionModuleId
        shell.ParentFilters <- parentFilters
        shell.FlowConnectSymbol <- flowConnectSymbol
        shell.ColorPalette <- paletteUse
        shell.Layout <- layout
        shell.LayoutBoard <- layoutBoard |> Option.orElse includes.LayoutBoard
        shell.ToolbarBoard <- toolbarBoard |> Option.orElse includes.ToolbarBoard
        shell.ParseOptions <- restrictExtensionBlocksForModule parseOptions moduleExtensions
        shell.ModuleExtensions <- moduleExtensions
        shell.Includes <- includes
        shell.TimePolicy <- timePolicy

        for d in includes.Defaults.Values do
            shell.FormatDefaults <- ReportFormatDefaults.merge shell.FormatDefaults d.Formats

            for fd in d.FilterDefaults do
                FilterScopeDefaults.set shell.FilterDefaults fd.FilterId fd.Property.WireName fd.Value.Text

        for unit in (includes.TryGetUnits(DashSpec.Modeling.Parse.Toolbar.CommandAliasesParser.unitKey ())).Values do
            for kv in unit do
                shell.CommandAliases.[kv.Key] <- kv.Value

        shell

    let private restrictExtensionBlocksForModule (options: DashSpecParseOptions) (moduleExtensions: ModuleExtensionsDefinition) =
        if moduleExtensions.EnabledPluginIds.Count = 0 then options
        else
            let allowed = HashSet<string>(moduleExtensions.EnabledPluginIds, StringComparer.OrdinalIgnoreCase)

            let keywords =
                options.ExtensionBlockKeywords
                |> Seq.filter (fun keyword ->
                    match options.ExtensionBlockPluginIds.TryGetValue keyword with
                    | true, pluginId -> allowed.Contains pluginId
                    | false, _ -> true)
                |> Set.ofSeq
                |> fun set -> HashSet<string>(set, StringComparer.OrdinalIgnoreCase) :> IReadOnlySet<_>

            { options with ExtensionBlockKeywords = keywords }

    let private readOptionalReportTitle (reader: TokenReader) =
        reader.SkipNewlines()
        if reader.CurrentKind = TokenKind.String then Some(reader.ReadString()) else None

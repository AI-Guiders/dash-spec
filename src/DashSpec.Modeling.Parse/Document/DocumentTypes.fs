namespace DashSpec.Modeling.Parse.Document

open System
open System.Collections.Generic
open DashSpec.Modeling.Parse.Card
open DashSpec.Modeling.Parse.Diagram
open DashSpec.Modeling.Parse.Filter
open DashSpec.Modeling.Parse.Import
open DashSpec.Modeling.Parse.Layout
open DashSpec.Modeling.Parse.Presentation
open DashSpec.Modeling.Parse.Palette
open DashSpec.Modeling.Parse.Tooltip
open DashSpec.Modeling.Parse.Transform
open DashSpec.Modeling.Parse.DataFlow
open DashSpec.Modeling.Parse.Syntax
open DashSpec.Modeling.Core

type ReportBodyMode =
    | DashboardRoot
    | SectionStandalone
    | SectionEmbedded

type ReportCompileMode =
    | Dashboard
    | SectionStandalone
    | SectionEmbedded

type DocumentModuleKind =
    | Dashboard
    | Section

[<CLIMutable>]
type SectionDefinition =
    { Id: string
      Label: string option
      CardIds: IReadOnlyList<string>
      ModulePath: string option
      LayoutBoard: LayoutBoardDefinition option }

[<CLIMutable>]
type ScopeFlowDefinition =
    { Sections: FlowGraphSections }

[<CLIMutable>]
type ReportPageDefinition =
    { Id: string
      Title: string option
      LayoutBoard: LayoutBoardDefinition option
      SectionId: string option
      ToolbarBoard: LayoutBoardDefinition option
      UsageDateDerive: FilterDeriveDefinition option
      FilterDefaults: IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> option
      DisplayBindings: IReadOnlyDictionary<string, string> option
      ScopeFlow: ScopeFlowDefinition option }

[<CLIMutable>]
type ModuleDiagramDefinition =
    { Diagram: DiagramDefinition
      Presentation: PresentationBlock option
      SeriesTransform: SeriesTransformBlock option
      Inspect: InspectPresentation option
      Tooltip: TooltipDefinition option }

[<CLIMutable>]
type DashboardDocument =
    { Id: string
      Title: string
      ConnectorId: string option
      SqlDialect: SqlDialect
      DiagramLibraryPath: string option
      Palette: PaletteDocument option
      ColorPalette: string option
      Layout: LayoutDefinition
      FiltersChrome: FiltersChromeDefinition
      CardsChrome: CardsChromeDefinition option
      Filters: IReadOnlyList<FilterDefinition>
      DashboardFilters: IReadOnlyList<string>
      Sections: IReadOnlyList<SectionDefinition>
      Cards: IReadOnlyList<CardDefinition>
      ToolbarBoard: LayoutBoardDefinition option
      ModuleExtensions: ModuleExtensionsDefinition option
      ModuleDiagrams: IReadOnlyDictionary<string, ModuleDiagramDefinition> option
      ModuleChartChromePresets: IReadOnlyDictionary<string, PresentationBlock> option
      ModuleRowLayouts: IReadOnlyDictionary<string, LayoutBoardDefinition> option
      ModuleTooltips: IReadOnlyDictionary<string, TooltipDefinition> option
      Pages: IReadOnlyList<ReportPageDefinition> option
      CommandAliases: IReadOnlyDictionary<string, string> option
      FormatDefaults: ReportFormatDefaults
      TimePolicy: ReportTimePolicy option
      RowTypes: IReadOnlyDictionary<string, RowTypeDef> option
      DataFlowPath: string option
      DataFlow: DataFlowModule option
      ReportScopeFlow: ScopeFlowDefinition option
      /// presentation/filter/filters-as-flow-nodes: synthesized filter param nodes + data edges routed through
      /// them (scope by placement). Additive IR — legacy consumers unaffected.
      FilterFlowPlan: FilterNodeSynthesis.FilterFlowPlan option
      WiringGraph: WiringGraph
      /// language/syntax/doc-comments-and-self-documenting-language, ADR-0142: compiled symbol documentation indexed by <see cref="LanguageObjectRef"/>.
      Documentation: IReadOnlyDictionary<LanguageObjectRef, DashSpecSymbolDoc> option }

[<RequireQualifiedAccess>]
module DashboardDocument =
    let emptyModuleDiagrams =
        Dictionary<string, ModuleDiagramDefinition>(StringComparer.OrdinalIgnoreCase) :> IReadOnlyDictionary<_, _>

    let emptyModuleChartChromePresets =
        Dictionary<string, PresentationBlock>(StringComparer.OrdinalIgnoreCase) :> IReadOnlyDictionary<_, _>

    let emptyModuleRowLayouts =
        Dictionary<string, LayoutBoardDefinition>(StringComparer.OrdinalIgnoreCase) :> IReadOnlyDictionary<_, _>

    let emptyModuleTooltips =
        Dictionary<string, TooltipDefinition>(StringComparer.OrdinalIgnoreCase) :> IReadOnlyDictionary<_, _>

    let emptyCommandAliases =
        Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) :> IReadOnlyDictionary<_, _>

    let emptyRowTypes =
        Dictionary<string, RowTypeDef>(StringComparer.OrdinalIgnoreCase) :> IReadOnlyDictionary<_, _>

    let emptyDocumentation =
        Dictionary<LanguageObjectRef, DashSpecSymbolDoc>() :> IReadOnlyDictionary<_, _>

type DashboardDocument with
    member this.ResolvedCardsChrome =
        match this.CardsChrome with
        | Some chrome -> chrome
        | None -> { FoldPolicy = CardsFoldPolicy.None }

    member this.ResolvedFormatDefaults =
        this.FormatDefaults

    member this.ResolvedTimePolicy =
        match this.TimePolicy with
        | Some policy -> policy
        | None ->
            { Basis = ReportTimeBasis.Calendar
              Apply = ReportTimeApply.Clip
              WorkTimeColumn = None
              WorkCalendar = None }

    member this.ResolvedCommandAliases =
        match this.CommandAliases with
        | None -> DashboardDocument.emptyCommandAliases
        | Some aliases -> aliases

    member this.ResolvedModuleDiagrams =
        match this.ModuleDiagrams with
        | None -> DashboardDocument.emptyModuleDiagrams
        | Some diagrams -> diagrams

    member this.ResolvedChartChromePresets =
        match this.ModuleChartChromePresets with
        | None -> DashboardDocument.emptyModuleChartChromePresets
        | Some presets -> presets

    member this.ResolvedRowLayouts =
        match this.ModuleRowLayouts with
        | None -> DashboardDocument.emptyModuleRowLayouts
        | Some layouts -> layouts

    member this.ResolvedModuleTooltips =
        match this.ModuleTooltips with
        | None -> DashboardDocument.emptyModuleTooltips
        | Some tooltips -> tooltips

    member this.ResolvedRowTypes =
        match this.RowTypes with
        | None -> DashboardDocument.emptyRowTypes
        | Some types -> types

    member this.ResolvedDocumentation =
        match this.Documentation with
        | None -> DashboardDocument.emptyDocumentation
        | Some docs -> docs

    member this.ResolvedRowTypeSchemas =
        DashSpec.Modeling.Parse.Types.RowTypeSchemaBridge.toCatalog (this.ResolvedRowTypes.Values)

    /// <summary>Typed map of <c>DataFlowSourceDef -&gt; DataFlowProviderBinding</c> across all declared dashflow sources.</summary>
    member this.SourceProviders : IReadOnlyList<DataFlowSourceDef * DataFlowProviderBinding> =
        match this.DataFlow with
        | Some flow ->
            [| for src in flow.Sources -> src, src.Provider |] :> IReadOnlyList<_>
        | None ->
            Array.empty :> IReadOnlyList<_>

    /// <summary>Resolve the typed <see cref="DataFlowProviderBinding"/> for a specific <c>source</c> node.</summary>
    member this.TryResolveSourceProvider(source: DataFlowSourceDef) : DataFlowProviderBinding =
        source.Provider

    member this.WithCards(cards: IReadOnlyList<CardDefinition>) =
        { this with Cards = cards }

    member this.WithTitle(title: string) =
        { this with Title = title }

    member this.WithSections(sections: IReadOnlyList<SectionDefinition>) =
        { this with Sections = sections }

[<CLIMutable>]
type SectionModuleContent =
    { SectionId: string
      Label: string option
      Filters: IReadOnlyList<FilterDefinition>
      Cards: IReadOnlyList<CardDefinition>
      LayoutBoard: LayoutBoardDefinition option
      ModuleDiagrams: IReadOnlyDictionary<string, ModuleDiagramDefinition> option
      ModuleChartChromePresets: IReadOnlyDictionary<string, PresentationBlock> option
      ModuleRowLayouts: IReadOnlyDictionary<string, LayoutBoardDefinition> option
      ModuleTooltips: IReadOnlyDictionary<string, TooltipDefinition> option
      Pages: IReadOnlyList<ReportPageDefinition> option
      FormatDefaults: ReportFormatDefaults
      TimePolicy: ReportTimePolicy option
      RowTypes: IReadOnlyDictionary<string, RowTypeDef> option
      DataFlowPath: string option
      DataFlow: DataFlowModule option
      Documentation: IReadOnlyDictionary<LanguageObjectRef, DashSpecSymbolDoc> option }

type ReportCompileContext(mode: ReportCompileMode) =
    member val Mode = mode with get, set
    member val SpecDirectory: string option = None with get, set
    member val SectionModuleId: string option = None with get, set
    member val ParentFilters: IReadOnlyList<FilterDefinition> option = None with get, set
    member val Filters = ResizeArray<FilterDefinition>()
    member val ReportScopeFilters = ResizeArray<FilterDefinition>()
    member val SectionLocalFilters = ResizeArray<FilterDefinition>()
    member val DashboardFilters = ResizeArray<string>()
    member val Sections = ResizeArray<SectionDefinition>()
    member val Cards = ResizeArray<CardDefinition>()
    member val ConnectorId: string option = None with get, set

    member val FlowConnectSymbol: string option = None with get, set
    member val ColorPalette: string option = None with get, set
    member val Layout = LayoutProjector.defaultGrid () with get, set
    member val FiltersChrome = FiltersChromeDefinition.Default with get, set
    member val CardsChrome: CardsChromeDefinition option = None with get, set
    member val LayoutBoard: LayoutBoardDefinition option = None with get, set
    member val ToolbarBoard: LayoutBoardDefinition option = None with get, set
    member val SectionModuleLabel: string option = None with get, set
    member val Includes = ModuleImportState() with get, set
    member val ModuleNamespace: string option = None with get, set
    member val ModuleImports = ResizeArray<ModuleImportDirective>()
    member val ParseOptions = DashSpec.Modeling.Parse.DashSpecParseOptions.defaultOptions with get, set
    member val CurrentPhaseId: string option = None with get, set
    member val CurrentPageId: string option = None with get, set
    member val Pages = ResizeArray<ReportPageDefinition>()
    member val ReportScopeFlow: ScopeFlowDefinition option = None with get, set
    member val ModuleExtensions = { EnabledPluginIds = []; Imports = [] } with get, set
    member val CommandAliases = Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    member val FormatDefaults = ReportFormatDefaults.empty with get, set
    member val TimePolicy: ReportTimePolicy option = None with get, set
    member val FilterDefaults = FilterScopeDefaults.create ()

    member this.ResolveFilterProperty (filterName: string) (property: string) =
        FilterScopeDefaults.tryGet this.FilterDefaults filterName property

    member this.CardBindValidationFilters =
        ReportCompileContext.mergeFilterScopes this.ParentFilters (this.ReportScopeFilters :> IReadOnlyList<_>) [| this.SectionLocalFilters :> IReadOnlyList<_>; this.Filters :> IReadOnlyList<_> |]

    member this.ExportedSectionLocalFilters =
        match this.Mode with
        | ReportCompileMode.SectionEmbedded -> this.SectionLocalFilters :> IReadOnlyList<_>
        | _ -> [||]

    static member mergeFilterScopes (parent: IReadOnlyList<FilterDefinition> option) (shell: IReadOnlyList<FilterDefinition>) (additional: IReadOnlyList<FilterDefinition>[]) =
        let merged = Dictionary<string, FilterDefinition>(StringComparer.OrdinalIgnoreCase)
        match parent with
        | Some filters ->
            for filter in filters do merged.[filter.Name] <- filter
        | None -> ()
        for filter in shell do merged.[filter.Name] <- filter
        for scope in additional do
            for filter in scope do merged.[filter.Name] <- filter
        merged.Values |> Seq.toList :> IReadOnlyList<_>

    member this.AssignToolbarBoard(board: LayoutBoardDefinition, context: string) =
        if this.ToolbarBoard.IsSome then
            raise (DashSpec.Modeling.Core.DashSpecParseException($"{context} declares more than one toolbar layout board."))
        LayoutModuleScopeValidator.ensureMatchesImportSite board LayoutScope.Toolbar context
        this.ToolbarBoard <- Some board

    member this.AssignSectionLayoutBoard(board: LayoutBoardDefinition, context: string) =
        if this.LayoutBoard.IsSome then
            raise (DashSpec.Modeling.Core.DashSpecParseException($"{context} declares more than one card layout board."))
        LayoutModuleScopeValidator.ensureMatchesImportSite board LayoutScope.Section context
        this.LayoutBoard <- Some board

namespace DashSpec.Modeling.Parse.Card

open System.Collections.Generic
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse.DataSource
open DashSpec.Modeling.Parse.Diagram
open DashSpec.Modeling.Parse.Filter
open DashSpec.Modeling.Parse.Layout
open DashSpec.Modeling.Parse.Presentation
open DashSpec.Modeling.Parse.Syntax
open DashSpec.Modeling.Parse.Tooltip
open DashSpec.Modeling.Parse.Transform

[<CLIMutable>]
type LegendDefinition =
    { MinLabel: string option
      MaxLabel: string option
      Title: string option
      Show: bool option
      Shape: string option }

type ShowPlacement =
    | Below = 0

type ShowFormat =
    | List = 0
    | Plain = 1
    | Kv = 2

type ShowSource =
    | Tooltip = 0
    | Cell = 1

/// <summary>Structured target of a drill effect (<c>&lt;slot&gt;</c> or <c>&lt;slot&gt;.&lt;payload&gt;</c> — a slot of the clicked
/// card; <c>card.&lt;card&gt;.&lt;slot&gt;[.&lt;payload&gt;]</c> — a slot of another card), built directly from <see cref="DotSyntax"/>.</summary>
type DrillTarget =
    { Path: DotSyntax
      SlotId: string
      PayloadId: string option
      /// <summary>The card that owns the slot when the drill leaves the clicked card; None — a slot of the clicked card.</summary>
      CardId: string option }

    member this.Text = this.Path.Text
    override this.ToString() = this.Path.Text

type CardClickEffect =
    | ShowSelection of ShowPlacement * ShowFormat * ShowSource * bool * string option
    | SetFilterFromField of string * string
    /// Drill table with click binds and structured target slot/payload (presentation/card-click/sourced-clicks / presentation/card-interior/switch-slot-payloads).
    | DrillTableFromCell of IReadOnlyList<string * string> * DrillTarget
    | InvokeHandler of string * IReadOnlyDictionary<string, string>
    | GotoSection of string
    | FocusPhase of string
    | GotoPage of string
    | GotoCatalogEntry of string * IReadOnlyList<string> option

    member this.IsNavigationEffect =
        match this with
        | SetFilterFromField _
        | DrillTableFromCell _
        | GotoSection _
        | FocusPhase _
        | GotoPage _
        | GotoCatalogEntry _ -> true
        | InvokeHandler(handlerId, _) ->
            System.String.Equals(handlerId, "drill_down", System.StringComparison.OrdinalIgnoreCase)
        | ShowSelection _ -> false

    member this.RequiresInteriorSlotRefresh =
        match this with
        | DrillTableFromCell _ -> true
        | _ -> false

    member this.TryGetFilterBind =
        match this with
        | SetFilterFromField(filterName, field) -> Some(filterName, field)
        | _ -> None

    member this.TryGetDrillBinds =
        match this with
        | DrillTableFromCell(binds, _) -> Some binds
        | _ -> None

    /// Structured target slot/payload of a drill; None for non-drill effects.
    member this.TryGetDrillTarget =
        match this with
        | DrillTableFromCell(_, target) -> Some target
        | _ -> None

    member this.TryGetShowSelection =
        match this with
        | ShowSelection(placement, format, source, copyFriendly, split) ->
            Some(placement, format, source, copyFriendly, split)
        | _ -> None

    member this.TryGetGotoSectionId =
        match this with
        | GotoSection sectionId -> Some sectionId
        | _ -> None

    member this.TryGetFocusPhaseId =
        match this with
        | FocusPhase phaseId -> Some phaseId
        | _ -> None

    member this.TryGetGotoPageId =
        match this with
        | GotoPage pageId -> Some pageId
        | _ -> None

    member this.TryGetGotoCatalogEntry =
        match this with
        | GotoCatalogEntry(entryId, preserveFilterNames) -> Some(entryId, preserveFilterNames)
        | _ -> None

    member this.TryGetInvokeHandler =
        match this with
        | InvokeHandler(handlerId, args) -> Some(handlerId, args)
        | _ -> None

    member this.Source =
        match this with
        | ShowSelection(_, _, source, _, _) -> source
        | _ -> ShowSource.Tooltip

    member this.Format =
        match this with
        | ShowSelection(_, format, _, _, _) -> format
        | _ -> ShowFormat.List

    member this.Placement =
        match this with
        | ShowSelection(placement, _, _, _, _) -> placement
        | _ -> ShowPlacement.Below

    member this.CopyFriendly =
        match this with
        | ShowSelection(_, _, _, copyFriendly, _) -> copyFriendly
        | _ -> false

    member this.Split =
        match this with
        | ShowSelection(_, _, _, _, split) -> split
        | _ -> None

    member this.FilterName =
        match this with
        | SetFilterFromField(filterName, _) -> filterName
        | _ -> ""

    member this.Field =
        match this with
        | SetFilterFromField(_, field) -> field
        | _ -> ""

    member this.SectionId =
        match this with
        | GotoSection sectionId -> sectionId
        | _ -> ""

    member this.PhaseId =
        match this with
        | FocusPhase phaseId -> phaseId
        | _ -> ""

    member this.PageId =
        match this with
        | GotoPage pageId -> pageId
        | _ -> ""

    member this.EntryId =
        match this with
        | GotoCatalogEntry(entryId, _) -> entryId
        | _ -> ""

    member this.PreserveFilterNames =
        match this with
        | GotoCatalogEntry(_, preserveFilterNames) -> preserveFilterNames
        | _ -> None

    member this.HandlerId =
        match this with
        | InvokeHandler(handlerId, _) -> handlerId
        | _ -> ""

    member this.Args =
        match this with
        | InvokeHandler(_, args) -> args
        | _ -> System.Collections.Generic.Dictionary<string, string>() :> IReadOnlyDictionary<string, string>

[<CLIMutable>]
type CardClickBehaviour =
    { Effects: IReadOnlyList<CardClickEffect> }

    member this.HasTooltipSelection =
        this.Effects
        |> Seq.exists (function
            | ShowSelection(_, _, ShowSource.Tooltip, _, _) -> true
            | _ -> false)

/// <summary>One reaction to a click (presentation/card-click): an event edge of the wiring graph going out of a slot —
/// from which slot of the card and from what surface it answers, and its effects. <c>Slot = None</c> is a reaction
/// written on the card itself (<c>on &lt;source&gt; click</c>): it answers a click in any diagram of the card. Which
/// reaction answers a click is decided by <see cref="CardClickResolution"/>; the generic <c>on click</c> block (no
/// source) stays the fallback via <see cref="CardClickBehaviour"/>.</summary>
[<CLIMutable>]
type CardClickHandler =
    { Surface: ClickSurface
      Slot: WiringNodeId option
      Effects: IReadOnlyList<CardClickEffect> }

type CardBoundFilterChrome =
    | Chips = 0
    | Hidden = 1
    | ToolbarOnly = 2

type CardFoldMode =
    | None = 0
    | Independent = 1

type CardsFoldPolicy =
    | None = 0
    | FocusSingle = 1

[<CLIMutable>]
type CardsChromeDefinition =
    { FoldPolicy: CardsFoldPolicy }

    static member Default = { FoldPolicy = CardsFoldPolicy.None }

/// Card chrome slot_expand (per-slot maximize affordance): Unspecified keeps the
/// surface default (on) — a tri-state instead of a bool option, so the C# boundary
/// reads a plain enum with no FSharpOption interop.
type CardSlotExpand =
    | Unspecified = 0
    | On = 1
    | Off = 2

[<CLIMutable>]
type CardChromeDefinition =
    { BoundFilters: CardBoundFilterChrome
      HideTitle: bool
      Fold: CardFoldMode
      SlotExpand: CardSlotExpand }

type CardVisibilityMode =
    | WhenEmpty = 0
    | WhenSet = 1
    /// presentation/filter/filters-as-flow-nodes: the option domain of the filter's param node came back empty
    /// (distinct over its input stream returned no rows).
    | WhenNoData = 2

[<CLIMutable>]
type CardVisibilityRule =
    { FilterName: string
      Mode: CardVisibilityMode
      Message: string option }

[<CLIMutable>]
type MatrixRenderLimitsDefinition =
    { MaxCells: int option
      MaxAxisLabels: int option }

    static member Default = { MaxCells = None; MaxAxisLabels = None }

    member this.EffectiveMaxCells =
        defaultArg this.MaxCells 2500

    member this.EffectiveMaxAxisLabels =
        defaultArg this.MaxAxisLabels 80

    member this.IsOversized(xCount: int, yCount: int) =
        xCount * yCount > this.EffectiveMaxCells
        || xCount > this.EffectiveMaxAxisLabels
        || yCount > this.EffectiveMaxAxisLabels

[<CLIMutable>]
type ExtensionBlockNode =
    { Keyword: string
      Properties: IReadOnlyDictionary<string, string>
      Nested: IReadOnlyList<ExtensionBlockNode> }

[<CLIMutable>]
type ModuleExtensionImport = { PluginId: string; AssemblyPath: string option }

[<CLIMutable>]
type ModuleExtensionsDefinition =
    { EnabledPluginIds: IReadOnlyList<string>
      Imports: IReadOnlyList<ModuleExtensionImport> }

    static member Empty = { EnabledPluginIds = []; Imports = [] }

/// presentation/filter/derive-from-source-grain: where a derive rule applies.
/// Page (default) — only the declaring page's cards read the derived value; Report —
/// every card of the merged document does. Without a scope the rule of one page must
/// not hijack the same filter on pages that never declared it.
type FilterDeriveScope =
    | Page
    | Report

[<CLIMutable>]
type FilterDeriveDefinition =
    { TargetFilter: string
      SourceFilter: string
      GrainFilterName: string option
      Scope: FilterDeriveScope }

[<CLIMutable>]
type CardFlowInput =
    { Alias: string
      NodeId: FlowNodeId
      PortName: PortName }

/// One payload of a switch slot (presentation/card-interior/switch-slot-payloads): `diagram ref <slot>` + `payload <name> <diagram>`.
/// The switch slot renders as one cell; the click that fills it picks the active payload.
[<CLIMutable>]
type CardSlotPayload =
    { Name: string
      Diagram: DiagramDefinition
      FlowInput: CardFlowInput option }

[<CLIMutable>]
type CardInteriorFlowDefinition =
    { Sections: DashSpec.Modeling.Parse.DataFlow.FlowGraphSections }

[<CLIMutable>]
type CardDiagramSlot =
    { SlotRef: string
      Diagram: DiagramDefinition
      DataSource: DataSourceDefinition
      BoundFilters: IReadOnlyList<string>
      Legend: LegendDefinition option
      Presentation: PresentationBlock option
      SeriesTransform: SeriesTransformBlock option
      FlowInput: CardFlowInput option
      /// Switch-slot payloads (presentation/card-interior/switch-slot-payloads); empty = classic single-diagram slot.
      Payloads: IReadOnlyList<CardSlotPayload>
      /// Work the slot does for the card (drill, detail); the viewer positions slots by role.
      Role: string option }

    member this.WithDataSource(dataSource: DataSourceDefinition) =
        { this with DataSource = dataSource }

[<CLIMutable>]
type CardDefinition =
    { Id: string
      Title: string
      Diagram: DiagramDefinition
      DataSource: DataSourceDefinition
      BoundFilters: IReadOnlyList<string>
      LocalFilters: IReadOnlyList<string>
      Placement: PlacementDefinition option
      SectionId: string option
      LayoutRef: string option
      UseCardPreset: string option
      Legend: LegendDefinition option
      Presentation: PresentationBlock option
      SeriesTransform: SeriesTransformBlock option
      FilterHostCardId: string option
      HostedFilters: IReadOnlyList<string> option
      InteriorBoard: LayoutBoardDefinition option
      DiagramSlotRef: string option
      DiagramSlots: IReadOnlyDictionary<string, CardDiagramSlot>
      /// Generic fallback click behaviour (legacy `on click`, no source; presentation/card-click/sourced-clicks).
      ClickBehaviour: CardClickBehaviour option
      /// Sourced click handlers (`on <source> click` blocks + the `on click` table; presentation/card-click/sourced-clicks).
      ClickHandlers: IReadOnlyList<CardClickHandler>
      ExtensionBlocks: IReadOnlyList<ExtensionBlockNode>
      LocalFiltersManualApply: bool
      LocalFiltersApplySplitIndex: int option
      LocalFiltersChromeBoard: LayoutBoardDefinition option
      Visibility: CardVisibilityRule option
      PhaseId: string option
      PageId: string option
      MatrixLimits: MatrixRenderLimitsDefinition option
      OversizeMessage: string option
      EmptyMessage: string option
      Chrome: CardChromeDefinition option
      Inspect: InspectPresentation option
      Tooltip: TooltipDefinition option
      FlowInput: CardFlowInput option
      CardInputs: IReadOnlyDictionary<string, CardFlowInput>
      InteriorFlow: CardInteriorFlowDefinition option }

    member this.WithTitle(title: string) =
        { this with Title = title }

    member this.WithChrome(chrome: CardChromeDefinition option) =
        { this with Chrome = chrome }

    member this.WithDiagram(diagram: DiagramDefinition) =
        { this with Diagram = diagram }

    member this.WithDataSource(dataSource: DataSourceDefinition) =
        { this with DataSource = dataSource }

    member this.WithBoundFilters(boundFilters: IReadOnlyList<string>) =
        { this with BoundFilters = boundFilters }

    member this.WithInteriorBoard(interiorBoard: LayoutBoardDefinition option) =
        { this with InteriorBoard = interiorBoard }

    member this.WithDiagramSlots(diagramSlots: IReadOnlyDictionary<string, CardDiagramSlot>) =
        { this with DiagramSlots = diagramSlots }

    member this.WithLegend(legend: LegendDefinition option) =
        { this with Legend = legend }

    member this.WithPresentation(presentation: PresentationBlock option) =
        { this with Presentation = presentation }

    member this.WithSeriesTransform(seriesTransform: SeriesTransformBlock option) =
        { this with SeriesTransform = seriesTransform }

    member this.WithFlowInput(flowInput: CardFlowInput option) =
        { this with FlowInput = flowInput }

    member this.WithInspect(inspect: InspectPresentation option) =
        { this with Inspect = inspect }

    member this.WithTooltip(tooltip: TooltipDefinition option) =
        { this with Tooltip = tooltip }

    /// plugins/input/input-module (input.preview-shows-the-kind-view): the same card reduced to its primary diagram —
    /// what a preview shows. The diagram with its data and look stays (Title, Diagram, DataSource, FlowInput,
    /// BoundFilters, Legend, Presentation, SeriesTransform, Chrome, Inspect, Tooltip); everything around it goes:
    /// other diagram slots and their board, extension blocks (`views`, `buttons`), click actions, local filters
    /// and the `when` gate.
    member this.Simplified =
        { this with
            InteriorBoard = None
            DiagramSlotRef = None
            DiagramSlots = Dictionary<string, CardDiagramSlot>() :> IReadOnlyDictionary<string, CardDiagramSlot>
            ClickBehaviour = None
            ClickHandlers = []
            ExtensionBlocks = []
            LocalFilters = []
            LocalFiltersManualApply = false
            LocalFiltersApplySplitIndex = None
            LocalFiltersChromeBoard = None
            Visibility = None }


module CardBindResolver =
    let dashboardToken = "dashboard"

namespace DashSpec.Modeling.Parse.Document

open System
open System.Collections.Generic
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse.Card
open DashSpec.Modeling.Parse.DataFlow
open DashSpec.Modeling.Parse.Filter
open DashSpec.Modeling.Parse.Layout

/// <summary>Compile unified <see cref="WiringGraph"/> from a parsed dashboard (data/dataflow/unified-graph-flow-and-routing, data/dataflow/report-scope-routing-and-events).</summary>
module DocumentWiringGraphBuilder =

    let private chromeDashboard = "chrome.dashboard"
    let private chromeCard (cardId: string) = $"chrome.card.{cardId}"

    let private addNode (nodes: Dictionary<WiringNodeId, WiringNode>) (id: string) (kind: WiringNodeKind) (scope: string option) =
        let key = WiringNodeId.create id
        if not (nodes.ContainsKey key) then
            nodes.[key] <- { Id = key; Kind = kind; Scope = scope }

    let private addEdge (edges: ResizeArray<WiringEdge>) (fromId: string) (fromPort: string option) (toId: string) (toPort: string option) (kind: WiringEdgeKind) (scope: string option) =
        edges.Add
            { From = WiringNodeId.create fromId
              FromPort = fromPort |> Option.filter (fun p -> not (String.IsNullOrWhiteSpace p)) |> Option.map PortName.create
              To = WiringNodeId.create toId
              ToPort = toPort |> Option.filter (fun p -> not (String.IsNullOrWhiteSpace p)) |> Option.map PortName.create
              Kind = kind
              Scope = scope }

    let private classifyScopeLink (link: FlowLinkDef) =
        let toLower = link.ToNode.ToLowerInvariant()

        if toLower.StartsWith("chrome.") || toLower.StartsWith("host.") then
            WiringEdgeKind.Route
        elif link.FromPort |> Option.exists (fun p -> p.Contains("click", StringComparison.OrdinalIgnoreCase)) then
            WiringEdgeKind.Event
        elif toLower.StartsWith("phase.") || toLower.StartsWith("page.") then
            WiringEdgeKind.Event
        else
            WiringEdgeKind.Route

    let private lowerDashboardToolbar
        (nodes: Dictionary<WiringNodeId, WiringNode>)
        (edges: ResizeArray<WiringEdge>)
        (dashboardFilters: IReadOnlyList<string>)
        =
        let scope = Some "report"
        addNode nodes chromeDashboard WiringNodeKind.Chrome scope

        for filterName in dashboardFilters do
            addNode nodes filterName WiringNodeKind.Filter scope
            addEdge edges filterName None chromeDashboard (Some "toolbar") WiringEdgeKind.Route scope

    let private lowerPageToolbar
        (nodes: Dictionary<WiringNodeId, WiringNode>)
        (edges: ResizeArray<WiringEdge>)
        (filters: IReadOnlyList<FilterDefinition>)
        (page: ReportPageDefinition)
        =
        match page.ToolbarBoard with
        | None -> ()
        | Some board ->
            let scope = Some $"page:{page.Id}"
            let chromeId = $"chrome.page.{page.Id}"
            addNode nodes chromeId WiringNodeKind.Chrome scope
            addNode nodes $"page.{page.Id}" WiringNodeKind.Page scope

            for row in board.Rows do
                for token in row do
                    let boardRef, _ = LayoutBoardCellParser.parseCell token $"Page '{page.Id}' toolbar" 1
                    let filterName = FilterLayoutRefResolver.resolve boardRef filters $"Page '{page.Id}' toolbar"
                    addNode nodes filterName WiringNodeKind.Filter scope
                    addEdge edges filterName None chromeId (Some "toolbar") WiringEdgeKind.Route scope

    let private lowerPageDerive (nodes: Dictionary<WiringNodeId, WiringNode>) (edges: ResizeArray<WiringEdge>) (page: ReportPageDefinition) =
        match page.UsageDateDerive with
        | None -> ()
        | Some derive ->
            let scope = Some $"page:{page.Id}"
            addNode nodes derive.SourceFilter WiringNodeKind.Filter scope
            addNode nodes derive.TargetFilter WiringNodeKind.Filter scope
            addEdge edges derive.SourceFilter None derive.TargetFilter derive.GrainFilterName WiringEdgeKind.Route scope

    let private lowerCardFilterPanel
        (nodes: Dictionary<WiringNodeId, WiringNode>)
        (edges: ResizeArray<WiringEdge>)
        (card: CardDefinition)
        =
        if card.LocalFilters.Count = 0 then
            ()
        else
            let scope = Some $"card:{card.Id}"
            let chromeId = chromeCard card.Id
            addNode nodes chromeId WiringNodeKind.Chrome scope
            addNode nodes card.Id WiringNodeKind.Card scope

            if card.LocalFiltersManualApply then
                addNode nodes "apply" WiringNodeKind.Chrome scope

            for filterName in card.LocalFilters do
                addNode nodes filterName WiringNodeKind.Filter scope
                addEdge edges filterName None chromeId (Some "toolbar") WiringEdgeKind.Route scope

    let private lowerCardHost
        (nodes: Dictionary<WiringNodeId, WiringNode>)
        (edges: ResizeArray<WiringEdge>)
        (card: CardDefinition)
        =
        match card.FilterHostCardId, card.HostedFilters with
        | Some hostId, Some hosted ->
            let scope = Some $"card:{card.Id}"
            addNode nodes hostId WiringNodeKind.Card scope
            addNode nodes card.Id WiringNodeKind.Card scope
            addNode nodes (chromeCard card.Id) WiringNodeKind.Chrome scope

            for filterName in hosted do
                addNode nodes filterName WiringNodeKind.Filter scope
                addEdge edges hostId (Some filterName) (chromeCard card.Id) (Some "host") WiringEdgeKind.Route scope
        | _ -> ()

    let private lowerCardInterior
        (nodes: Dictionary<WiringNodeId, WiringNode>)
        (edges: ResizeArray<WiringEdge>)
        (card: CardDefinition)
        (filters: IReadOnlyList<FilterDefinition>)
        =
        match card.InteriorFlow with
        | None -> ()
        | Some interior ->
            let scope = Some $"card:{card.Id}"
            let filterNames = HashSet<string>(filters |> Seq.map (fun f -> f.Name), StringComparer.OrdinalIgnoreCase)

            for link in FlowGraphSections.linksFor interior.Sections FlowGraphKind.Data do
                let kind =
                    if filterNames.Contains link.FromNode then
                        WiringEdgeKind.Route
                    else
                        WiringEdgeKind.Flow

                if kind = WiringEdgeKind.Flow then
                    addNode nodes link.FromNode WiringNodeKind.ModuleNode scope

                addNode nodes link.ToNode WiringNodeKind.Slot scope
                addEdge edges link.FromNode link.FromPort link.ToNode link.ToPort kind scope

    let private lowerCardClicks
        (nodes: Dictionary<WiringNodeId, WiringNode>)
        (edges: ResizeArray<WiringEdge>)
        (card: CardDefinition)
        =
        // presentation/card-click: a click reaction is a set of event edges going out of the slot it is written on —
        // the card's primary slot for a reaction written on the card itself (`on click`). The port of an edge says what
        // the click reads (ClickPort); a drill is itself an event edge to the slot it opens.
        let reactions =
            seq {
                match card.ClickBehaviour with
                | Some behaviour -> yield (None, None, behaviour.Effects)
                | None -> ()

                for handler in card.ClickHandlers do
                    yield (Some handler.Surface, handler.Slot, handler.Effects)
            }
        if Seq.isEmpty reactions then
            ()
        else
            let scope = Some $"card:{card.Id}"
            let cardId = WiringNodeId.create card.Id
            let primarySlotRef = card.DiagramSlotRef |> Option.defaultValue CardDiagramSlotBuilder.DiagramSlotId
            addNode nodes card.Id WiringNodeKind.Card scope

            for surface, slot, effects in reactions do
                let slotRef =
                    slot |> Option.map WiringNodeId.value |> Option.defaultValue primarySlotRef
                let slotNode =
                    WiringNodeId.value (ClickOrigin.slotNodeId cardId (WiringNodeId.create slotRef))
                addNode nodes slotNode WiringNodeKind.Slot scope

                for effect in effects do
                    match effect with
                    | SetFilterFromField(filterName, field) ->
                        addNode nodes filterName WiringNodeKind.Filter scope
                        addEdge edges slotNode (Some(ClickPort.write surface (Some field))) filterName (Some "value") WiringEdgeKind.Event scope
                    | FocusPhase phaseId ->
                        let pageKey = card.PageId |> Option.defaultValue "report"
                        let phaseNode = $"phase.{pageKey}.{phaseId}"
                        addNode nodes phaseNode WiringNodeKind.Phase scope
                        addEdge edges slotNode (Some(ClickPort.write surface None)) phaseNode None WiringEdgeKind.Event scope
                    | GotoPage pageId ->
                        let pageNode = $"page.{pageId}"
                        addNode nodes pageNode WiringNodeKind.Page scope
                        addEdge edges slotNode (Some(ClickPort.write surface None)) pageNode None WiringEdgeKind.Event scope
                    | DrillTableFromCell(bindings, target) ->
                        for filterName, field in bindings do
                            addNode nodes filterName WiringNodeKind.Filter scope
                            addEdge edges slotNode (Some(ClickPort.write surface (Some field))) filterName (Some "value") WiringEdgeKind.Event scope

                        // The drill itself — an event edge to the slot it opens, in this card or in another one; the payload is the port.
                        let targetCardId = target.CardId |> Option.defaultValue card.Id
                        let targetSlotNode =
                            WiringNodeId.value (
                                ClickOrigin.slotNodeId (WiringNodeId.create targetCardId) (WiringNodeId.create target.SlotId)
                            )
                        addNode nodes targetSlotNode WiringNodeKind.Slot (Some $"card:{targetCardId}")
                        addEdge edges slotNode (Some(ClickPort.write surface None)) targetSlotNode target.PayloadId WiringEdgeKind.Event scope
                    | _ -> ()

    let private scopeRoutingLinks (sections: FlowGraphSections) =
        let merged = ResizeArray<FlowLinkDef>()

        for kind in [| FlowGraphKind.Show; FlowGraphKind.Wire; FlowGraphKind.Action |] do
            for link in FlowGraphSections.linksFor sections kind do
                merged.Add link

        merged :> IReadOnlyList<_>

    let private scopeDataLinks (sections: FlowGraphSections) =
        FlowGraphSections.linksFor sections FlowGraphKind.Data

    let private scopePlacementLinks (sections: FlowGraphSections) =
        FlowGraphSections.linksFor sections FlowGraphKind.Placement

    let private chromeNodeForPlacement (toNode: string) =
        match FlowPlacementAnchors.tryPlacementAnchor toNode with
        | Some FlowPlacementAnchors.PlacementAnchor.Report -> Some chromeDashboard
        | Some (FlowPlacementAnchors.PlacementAnchor.Page pageId) -> Some($"chrome.page.{pageId}")
        | Some (FlowPlacementAnchors.PlacementAnchor.Card cardId) -> Some(chromeCard cardId)
        | None -> None

    let private addScopePlacementFlowLinks
        (nodes: Dictionary<WiringNodeId, WiringNode>)
        (edges: ResizeArray<WiringEdge>)
        (links: IReadOnlyList<FlowLinkDef>)
        (scope: string option)
        =
        for link in links do
            match chromeNodeForPlacement link.ToNode with
            | None -> ()
            | Some chromeNode ->
                addNode nodes link.FromNode WiringNodeKind.Filter scope
                addNode nodes chromeNode WiringNodeKind.Chrome scope
                addEdge edges link.FromNode link.FromPort chromeNode (Some "toolbar") WiringEdgeKind.Route scope

    let private addScopeDataFlowLinks
        (nodes: Dictionary<WiringNodeId, WiringNode>)
        (edges: ResizeArray<WiringEdge>)
        (filters: IReadOnlyList<FilterDefinition>)
        (links: IReadOnlyList<FlowLinkDef>)
        (scope: string option)
        =
        let filterNames = HashSet<string>(filters |> Seq.map (fun f -> f.Name), StringComparer.OrdinalIgnoreCase)

        for link in links do
            match CardDataFlowTargets.tryCardSlot link.ToNode with
            | None -> ()
            | Some(cardId, slotRef) ->
                let slotNode = $"{cardId}.{slotRef}"
                addNode nodes cardId WiringNodeKind.Card scope
                addNode nodes slotNode WiringNodeKind.Slot scope

                let kind =
                    if filterNames.Contains link.FromNode then
                        WiringEdgeKind.Route
                    else
                        addNode nodes link.FromNode WiringNodeKind.ModuleNode scope
                        WiringEdgeKind.Flow

                addEdge edges link.FromNode link.FromPort slotNode link.ToPort kind scope

    let private addScopeFlowLinks (edges: ResizeArray<WiringEdge>) (links: IReadOnlyList<FlowLinkDef>) (scope: string option) =
        for link in links do
            let kind = classifyScopeLink link
            addEdge edges link.FromNode link.FromPort link.ToNode link.ToPort kind scope

    let private lowerModuleDataFlow
        (nodes: Dictionary<WiringNodeId, WiringNode>)
        (edges: ResizeArray<WiringEdge>)
        (dashflow: DataFlowModule option)
        =
        match dashflow with
        | None -> ()
        | Some flow ->
            let scope = Some "module"

            for link in flow.Links do
                addNode nodes link.FromNode WiringNodeKind.ModuleNode scope
                addNode nodes link.ToNode WiringNodeKind.ModuleNode scope
                addEdge edges link.FromNode link.FromPort link.ToNode link.ToPort WiringEdgeKind.Flow scope

    let build (document: DashboardDocument) : WiringGraph =
        let nodes = Dictionary<WiringNodeId, WiringNode>()
        let edges = ResizeArray<WiringEdge>()

        for filter in document.Filters do
            addNode nodes filter.Name WiringNodeKind.Filter (Some "report")

        for card in document.Cards do
            addNode nodes card.Id WiringNodeKind.Card (Some $"card:{card.Id}")

        // Shell chrome is NOT graph nodes (presentation/layout/assembled-slot-plane, slot-plane.shell-is-a-grid-from-host-module): the shell grid comes from
        // the host module (scope-host layout board, host/host-shell/dashhost-module) rendered by the host itself —
        // it has no wiring edges, so the document graph stays about the dashboard's data.

        // Structural nodes (presentation/layout/assembled-slot-plane): nests/groups are document entities — the graph covers
        // them so assembled-plane slots correspond to nodes (the same graph, the same ids).
        let lowerLayoutStructuralNodes (board: LayoutBoardDefinition) (scope: string option) =
            for entry in board.Entries do
                match entry with
                | LayoutBoardEntry.NestRow nest -> addNode nodes nest.Id WiringNodeKind.Nest scope
                | LayoutBoardEntry.GroupRow group -> addNode nodes group.Id WiringNodeKind.Group scope
                | _ -> ()

        for section in document.Sections do
            match section.LayoutBoard with
            | Some board -> lowerLayoutStructuralNodes board (Some $"section:{section.Id}")
            | None -> ()

        match document.Pages with
        | None -> ()
        | Some pages ->
            for page in pages do
                match page.LayoutBoard with
                | Some board -> lowerLayoutStructuralNodes board (Some $"page:{page.Id}")
                | None -> ()

        lowerDashboardToolbar nodes edges document.DashboardFilters
        lowerModuleDataFlow nodes edges document.DataFlow

        for card in document.Cards do
            lowerCardFilterPanel nodes edges card
            lowerCardHost nodes edges card
            lowerCardInterior nodes edges card document.Filters
            lowerCardClicks nodes edges card

        match document.Pages with
        | None -> ()
        | Some pages ->
            for page in pages do
                lowerPageToolbar nodes edges document.Filters page
                lowerPageDerive nodes edges page

                match page.ScopeFlow with
                | Some flow ->
                    let pageScope = Some $"page:{page.Id}"
                    addScopePlacementFlowLinks nodes edges (scopePlacementLinks flow.Sections) pageScope
                    addScopeFlowLinks edges (scopeRoutingLinks flow.Sections) pageScope
                    addScopeDataFlowLinks nodes edges document.Filters (scopeDataLinks flow.Sections) pageScope
                | None -> ()

        match document.ReportScopeFlow with
        | Some flow ->
            let reportScope = Some "report"
            addScopePlacementFlowLinks nodes edges (scopePlacementLinks flow.Sections) reportScope
            addScopeFlowLinks edges (scopeRoutingLinks flow.Sections) reportScope
            addScopeDataFlowLinks nodes edges document.Filters (scopeDataLinks flow.Sections) reportScope
        | None -> ()

        for card in document.Cards do
            match card.InteriorFlow with
            | Some interior ->
                let scope = Some $"card:{card.Id}"
                addScopePlacementFlowLinks nodes edges (scopePlacementLinks interior.Sections) scope
            | None -> ()

        let rowTypes = Dictionary<string, RowTypeOrigin>(StringComparer.OrdinalIgnoreCase)

        for rt in document.ResolvedRowTypes.Values do
            let origin = rt.Origin
            rowTypes.[rt.Name] <- origin
            addNode nodes $"type.{rt.Name}" WiringNodeKind.RowType (Some $"unit:{origin.UnitId}")

        match document.DataFlow with
        | None -> ()
        | Some flow ->
            let scope = Some "module"
            for src in flow.Sources do
                if not (String.IsNullOrWhiteSpace src.OutputRowType) && rowTypes.ContainsKey src.OutputRowType then
                    addNode nodes src.Id WiringNodeKind.ModuleNode scope
                    addEdge edges $"type.{src.OutputRowType}" (Some "schema") src.Id (Some src.OutputPort) WiringEdgeKind.TypeBind scope
            for tr in flow.Transformers do
                for (portName, rowTypeName) in tr.Outputs do
                    if not (String.IsNullOrWhiteSpace rowTypeName) && rowTypes.ContainsKey rowTypeName then
                        addNode nodes tr.Id WiringNodeKind.ModuleNode scope
                        addEdge edges $"type.{rowTypeName}" (Some "schema") tr.Id (Some portName) WiringEdgeKind.TypeBind scope

        for card in document.Cards do
            if not (String.IsNullOrWhiteSpace card.DataSource.RowsType) && rowTypes.ContainsKey card.DataSource.RowsType then
                addEdge edges $"type.{card.DataSource.RowsType}" (Some "schema") card.Id (Some "rows") WiringEdgeKind.TypeBind (Some $"card:{card.Id}")

        WiringGraph.createWithRowTypes nodes.Values edges rowTypes

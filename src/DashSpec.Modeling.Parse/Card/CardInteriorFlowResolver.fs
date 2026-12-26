namespace DashSpec.Modeling.Parse.Card

open System
open System.Collections.Generic
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse.DataFlow
open DashSpec.Modeling.Parse.Filter

module CardInteriorFlowResolver =

    type private LinkClass =
        | InputAlias
        | Route
        | ModuleFlow

    let private filterNameSet (filters: IReadOnlyList<FilterDefinition>) =
        let set = HashSet<string>(StringComparer.OrdinalIgnoreCase)
        for f in filters do
            set.Add f.Name |> ignore
        set

    let private routeFilterName (link: FlowLinkDef) =
        match link.ToPort with
        | Some port when not (String.IsNullOrWhiteSpace port) -> port
        | _ -> link.FromNode

    let private applyRouteLink
        (builder: CardDiagramSlotBuilder.Builder)
        (cardId: string)
        (filterNames: HashSet<string>)
        (link: FlowLinkDef)
        =
        if not (builder.Slots.ContainsKey link.ToNode) then
            raise (
                DashSpecParseException(
                    $"Card '{cardId}': route link target '{link.ToNode}' is not a diagram slot on this card."
                )
            )

        let filterName = routeFilterName link

        if not (filterNames.Contains filterName) then
            raise (
                DashSpecParseException(
                    $"Card '{cardId}': route link references unknown filter '{filterName}'."
                )
            )

        let slot = builder.Slots.[link.ToNode]

        if not (slot.BoundFilters.Contains filterName) then
            slot.BoundFilters.Add filterName

    let private applyModuleFlowLink
        (builder: CardDiagramSlotBuilder.Builder)
        (cardId: string)
        (link: FlowLinkDef)
        =
        // presentation/card-interior/switch-slot-payloads: `-> [rows] slot.payload` binds one payload of a switch slot.
        let dotIndex = link.ToNode.IndexOf('.')

        if dotIndex > 0 then
            let slotRef = link.ToNode.Substring(0, dotIndex)

            if not (builder.Slots.ContainsKey slotRef) then
                raise (
                    DashSpecParseException(
                        $"Card '{cardId}': flow link target '{link.ToNode}' is not a diagram slot on this card."
                    )
                )

            let portName =
                match link.FromPort with
                | Some port when not (String.IsNullOrWhiteSpace port) -> port
                | _ -> "rows"

            let flowInput =
                { Alias = link.ToNode
                  NodeId = FlowNodeId.create link.FromNode
                  PortName = PortName.create portName }

            CardDiagramSlotBuilder.applyPayloadFlowInput builder slotRef (link.ToNode.Substring(dotIndex + 1)) flowInput cardId
        else
            if not (builder.Slots.ContainsKey link.ToNode) then
                raise (
                    DashSpecParseException(
                        $"Card '{cardId}': flow link target '{link.ToNode}' is not a diagram slot on this card."
                    )
                )

            let portName =
                match link.FromPort with
                | Some port when not (String.IsNullOrWhiteSpace port) -> port
                | _ -> "rows"

            let flowInput =
                { Alias = link.ToNode
                  NodeId = FlowNodeId.create link.FromNode
                  PortName = PortName.create portName }

            CardDiagramSlotBuilder.applyFlowInput builder link.ToNode flowInput cardId

    let private applyCardInputLink
        (builder: CardDiagramSlotBuilder.Builder)
        (cardId: string)
        (cardInputs: IReadOnlyDictionary<string, CardFlowInput>)
        (link: FlowLinkDef)
        =
        match cardInputs.TryGetValue link.FromNode with
        | true, flowInput -> CardDiagramSlotBuilder.applyFlowInput builder link.ToNode flowInput cardId
        | false, _ ->
            raise (
                DashSpecParseException(
                    $"Card '{cardId}': flow link producer '{link.FromNode}' is not a card input alias."
                )
            )

    let private classifyLink
        (filterNames: HashSet<string>)
        (cardInputs: IReadOnlyDictionary<string, CardFlowInput>)
        (link: FlowLinkDef)
        =
        if cardInputs.ContainsKey link.FromNode then
            InputAlias
        elif filterNames.Contains link.FromNode then
            Route
        else
            ModuleFlow

    let private isScopeChromeRoute (link: FlowLinkDef) =
        link.ToNode.StartsWith("chrome.", StringComparison.OrdinalIgnoreCase)
        || link.ToNode.StartsWith("host.", StringComparison.OrdinalIgnoreCase)

    let private applyLink
        (builder: CardDiagramSlotBuilder.Builder)
        (cardId: string)
        (filterNames: HashSet<string>)
        (cardInputs: IReadOnlyDictionary<string, CardFlowInput>)
        (link: FlowLinkDef)
        =
        if isScopeChromeRoute link then
            ()
        else
            match classifyLink filterNames cardInputs link with
            | InputAlias -> applyCardInputLink builder cardId cardInputs link
            | Route -> applyRouteLink builder cardId filterNames link
            | ModuleFlow -> applyModuleFlowLink builder cardId link

    let private autoWireMatchingInputs
        (builder: CardDiagramSlotBuilder.Builder)
        (cardId: string)
        (cardInputs: IReadOnlyDictionary<string, CardFlowInput>)
        =
        for KeyValue(alias, flowInput) in cardInputs do
            if builder.Slots.ContainsKey alias then
                let scratch = builder.Slots.[alias]
                if scratch.FlowInput.IsNone then
                    CardDiagramSlotBuilder.applyFlowInput builder alias flowInput cardId

    let applyToBuilder
        (builder: CardDiagramSlotBuilder.Builder)
        (cardId: string)
        (filters: IReadOnlyList<FilterDefinition>)
        (interior: CardInteriorFlowDefinition option)
        (cardInputs: IReadOnlyDictionary<string, CardFlowInput>)
        =
        let filterNames = filterNameSet filters

        match interior with
        | Some flow ->
            for link in FlowGraphSections.linksFor flow.Sections FlowGraphKind.Data do
                applyLink builder cardId filterNames cardInputs link
        | None -> ()

        autoWireMatchingInputs builder cardId cardInputs

    /// <summary>
    /// presentation/card-click / data/dataflow/report-scope-routing-and-events: the <c>action flow</c> of a card — its
    /// clicks written as graph links, the same reactions as <c>on click</c>. <c>&lt;slot&gt; [click] -&gt; [&lt;payload&gt;] &lt;slot&gt;</c>
    /// is a drill into that payload of that slot (of another card: <c>-&gt; [&lt;payload&gt;] card.&lt;card&gt;.&lt;slot&gt;</c>);
    /// <c>&lt;slot&gt; [click.&lt;field&gt;] -&gt; [value] &lt;filter&gt;</c> is a set. A drill written as a link comes from the
    /// diagram as a whole: a click on an element carries coordinates and is written with its <c>set</c>
    /// (<c>on &lt;element&gt; click</c>).
    /// </summary>
    let applyActionFlow
        (builder: CardDiagramSlotBuilder.Builder)
        (cardId: string)
        (knownSources: IReadOnlySet<string>)
        (filters: IReadOnlyList<FilterDefinition>)
        (flow: CardInteriorFlowDefinition option)
        (addHandler: CardClickHandler -> unit)
        =
        let links =
            flow
            |> Option.map (fun flow -> FlowGraphSections.linksFor flow.Sections FlowGraphKind.Action)
            |> Option.defaultValue []

        for link in links do
            let slotRef =
                if String.Equals(link.FromNode, "diagram", StringComparison.OrdinalIgnoreCase) then
                    CardDiagramSlotBuilder.DiagramSlotId
                else
                    link.FromNode

            if not (builder.Slots.ContainsKey slotRef) then
                raise (
                    DashSpecParseException(
                        $"Card '{cardId}': action flow link starts at slot '{link.FromNode}', which the card does not declare."))

            let surface, field =
                match link.FromPort |> Option.bind ClickPort.parse with
                | Some parsed -> parsed
                | None ->
                    raise (
                        DashSpecParseException(
                            $"Card '{cardId}': action flow link from '{link.FromNode}' requires a click port: [click], [click.diagram] or [click.<element>]."))

            // An element is a renderer's word: in a port it must be a known one.
            let surface =
                match surface with
                | ClickSurface.Diagram -> ClickSurface.Diagram
                | ClickSurface.Element element -> CardClickParser.parseSurface cardId knownSources true (ClickElementId.value element)

            let toText =
                match link.ToPort with
                | Some payload -> $"{link.ToNode}.{payload}"
                | None -> link.ToNode

            let intoSlot =
                link.ToNode.StartsWith("card.", StringComparison.OrdinalIgnoreCase)
                || builder.Slots.ContainsKey link.ToNode

            let effect =
                if intoSlot then
                    if ClickSurface.needsSet surface then
                        raise (
                            DashSpecParseException(
                                $"Card '{cardId}': action flow link from '{link.FromNode}' is a drill from an element click — write it as 'on <element> click' with its set."))

                    DrillTableFromCell([], CardClickParser.parseDrillTarget cardId toText)
                elif (filterNameSet filters).Contains link.ToNode then
                    SetFilterFromField(link.ToNode, defaultArg field "value")
                else
                    raise (
                        DashSpecParseException(
                            $"Card '{cardId}': action flow link to '{link.ToNode}' names neither a slot nor a filter."))

            addHandler
                { Surface = surface
                  Slot = Some(WiringNodeId.create slotRef)
                  Effects = [ effect ] }


namespace DashSpec.Modeling.Core

open System
open System.Collections.Generic
open AIGuiders.Platform.Modeling.Graphs

/// <summary>Unified document wiring IR (data/dataflow/unified-graph-flow-and-routing / data/dataflow/report-scope-routing-and-events / data/row-types/modular-typed-rows-in-wiring-graph).</summary>
[<RequireQualifiedAccess>]
type WiringNodeKind =
    | ModuleNode
    | Filter
    | Slot
    | Chrome
    | Card
    | Phase
    | Page
    | Nest
    | Group
    | RowType

[<RequireQualifiedAccess>]
type WiringEdgeKind =
    | Flow
    | Route
    | Event
    | TypeBind

type WiringNode =
    { Id: WiringNodeId
      Kind: WiringNodeKind
      Scope: string option }

type WiringEdge =
    { From: WiringNodeId
      FromPort: PortName option
      To: WiringNodeId
      ToPort: PortName option
      Kind: WiringEdgeKind
      Scope: string option }

type WiringGraph =
    { Graph: Graph<WiringNodeId, WiringNode, WiringEdge>
      RowTypes: IReadOnlyDictionary<string, RowTypeOrigin> }

    member this.Nodes : IReadOnlyDictionary<WiringNodeId, WiringNode> =
        this.Graph.Nodes :> IReadOnlyDictionary<_, _>

    member this.Edges : WiringEdge list =
        this.Graph.Edges

type WiringGraphDiagnostic =
    { Code: string
      Message: string
      NodeId: WiringNodeId option
      Edge: WiringEdge option }

module WiringGraph =

    let private emptyRowTypes : IReadOnlyDictionary<string, RowTypeOrigin> =
        Map.empty :> IReadOnlyDictionary<_, _>

    let empty : WiringGraph =
        { Graph = Graph.empty
          RowTypes = emptyRowTypes }

    let createWithRowTypes
        (nodes: seq<WiringNode>)
        (edges: seq<WiringEdge>)
        (rowTypes: IReadOnlyDictionary<string, RowTypeOrigin>)
        : WiringGraph =
        { Graph =
            Graph.create
                (fun n -> n.Id)
                (fun e -> e.From, e.To)
                nodes
                edges
          RowTypes = rowTypes }

    let create (nodes: seq<WiringNode>) (edges: seq<WiringEdge>) : WiringGraph =
        createWithRowTypes nodes edges emptyRowTypes

    /// <summary>
    /// Slice the <see cref="WiringGraph"/> to the <paramref name="maxHops"/>-hop neighborhood around <paramref name="focusId"/>.
    /// Returns the full graph unchanged if <paramref name="focusId"/> is empty or not found.
    /// </summary>
    let sliceNeighborhood (focusId: string) (maxHops: int) (graph: WiringGraph) : WiringGraph =
        if String.IsNullOrWhiteSpace focusId then
            graph
        else
            let needle = focusId.Trim()
            let exact = WiringNodeId.create needle

            let centerOpt =
                if Map.containsKey exact graph.Graph.Nodes then
                    Some exact
                else
                    graph.Nodes.Keys
                    |> Seq.tryFind (fun k ->
                        (WiringNodeId.value k).Contains(needle, StringComparison.OrdinalIgnoreCase))

            match centerOpt with
            | None -> graph
            | Some center ->
                { Graph = GraphTraversal.sliceNeighborhood (max 1 maxHops) [ center ] graph.Graph
                  RowTypes = graph.RowTypes }

    let private sortRules =
        GraphValidation.compileSortRules
            [ { EdgeKind = WiringEdgeKind.TypeBind
                AllowedPairs =
                  [ WiringNodeKind.RowType, WiringNodeKind.ModuleNode
                    WiringNodeKind.RowType, WiringNodeKind.Card ] }
              { EdgeKind = WiringEdgeKind.Flow
                AllowedPairs =
                  [ WiringNodeKind.ModuleNode, WiringNodeKind.ModuleNode
                    WiringNodeKind.ModuleNode, WiringNodeKind.Slot ] }
              { EdgeKind = WiringEdgeKind.Route
                AllowedPairs =
                  [ WiringNodeKind.Filter, WiringNodeKind.Chrome
                    WiringNodeKind.Filter, WiringNodeKind.Filter
                    WiringNodeKind.Filter, WiringNodeKind.Slot
                    WiringNodeKind.Card, WiringNodeKind.Chrome ] }
              { EdgeKind = WiringEdgeKind.Event
                AllowedPairs =
                  [ WiringNodeKind.Slot, WiringNodeKind.Filter
                    WiringNodeKind.Slot, WiringNodeKind.Phase
                    WiringNodeKind.Slot, WiringNodeKind.Page
                    // A drill: the click opens a slot — of this card or of another one.
                    WiringNodeKind.Slot, WiringNodeKind.Slot ] } ]

    let private formatIssue (issue: GraphValidationIssue<WiringNodeId, WiringEdge>) : WiringGraphDiagnostic =
        let message =
            match issue.Code, issue.NodeId, issue.Edge with
            | "WIR001", Some nid, _ ->
                $"Flow cycle detected in wiring graph involving '{WiringNodeId.value nid}'."
            | "WIR002", Some nid, Some b ->
                $"Wiring edge {WiringNodeId.value b.From} -> {WiringNodeId.value b.To} ({b.Edge.Kind}) references missing node '{WiringNodeId.value nid}'."
            | "WIR003", _, Some b ->
                $"Wiring edge {WiringNodeId.value b.From} -> {WiringNodeId.value b.To} ({b.Edge.Kind}): {issue.Message}"
            | _ -> issue.Message

        { Code = issue.Code
          Message = message
          NodeId = issue.NodeId
          Edge = issue.Edge |> Option.map (fun b -> b.Edge) }

    /// <summary>
    /// Validate wiring graph invariants: no cycles on <see cref="WiringEdgeKind.Flow"/> (WIR001),
    /// closed edge endpoints (WIR002), and allowed node-sort pairs per edge kind (WIR003).
    /// </summary>
    let validate (graph: WiringGraph) : WiringGraphDiagnostic list =
        let result =
            GraphValidation.validateAll
                [ GraphValidation.forbidCycles "WIR001" (fun b -> b.Edge.Kind = WiringEdgeKind.Flow)
                  GraphValidation.requireClosedEndpoints "WIR002"
                  GraphValidation.validateEdgeSorts "WIR003" (fun (n: WiringNode) -> n.Kind) (fun (e: WiringEdge) -> e.Kind) sortRules ]
                graph.Graph

        result.Issues |> List.map formatIssue

namespace DashSpec.Modeling.Core

open System
open System.Collections.Generic
open AIGuiders.Platform.Modeling.Graphs

/// <summary>Unified document wiring IR (ADR-0091 / ADR-0092 / ADR-0141).</summary>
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

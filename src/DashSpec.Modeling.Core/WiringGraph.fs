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
    { Id: string
      Kind: WiringNodeKind
      Scope: string option }

type WiringEdge =
    { From: string
      FromPort: string option
      To: string
      ToPort: string option
      Kind: WiringEdgeKind
      Scope: string option }

type WiringGraph =
    { Graph: Graph<string, WiringNode, WiringEdge>
      RowTypes: IReadOnlyDictionary<string, RowTypeOrigin> }

    member this.Nodes : IReadOnlyDictionary<string, WiringNode> =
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
        let canonical, deduped =
            ((Map.empty, Map.empty), nodes)
            ||> Seq.fold (fun (canonMap, nodeMap) node ->
                if String.IsNullOrWhiteSpace node.Id then
                    invalidArg "nodes" "Wiring node id is required."

                let key = node.Id.ToLowerInvariant()
                let canonId = Map.tryFind key canonMap |> Option.defaultValue node.Id
                let normalizedNode = if canonId = node.Id then node else { node with Id = canonId }
                Map.add key canonId canonMap, Map.add key normalizedNode nodeMap)

        let canon (id: string) =
            Map.tryFind (id.ToLowerInvariant()) canonical |> Option.defaultValue id

        { Graph =
            Graph.create
                (fun n -> n.Id)
                (fun e -> canon e.From, canon e.To)
                (Map.values deduped)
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
            let centerOpt =
                graph.Nodes.Keys
                |> Seq.tryFind (fun k -> String.Equals(k, needle, StringComparison.OrdinalIgnoreCase))
                |> Option.orElseWith (fun () ->
                    graph.Nodes.Keys
                    |> Seq.tryFind (fun k -> k.Contains(needle, StringComparison.OrdinalIgnoreCase)))

            match centerOpt with
            | None -> graph
            | Some center ->
                { Graph = GraphTraversal.sliceNeighborhood (max 1 maxHops) [ center ] graph.Graph
                  RowTypes = graph.RowTypes }

namespace DashSpec.Modeling.Core

open System
open System.Collections.Generic
open AIGuiders.Platform.Modeling.Graphs

/// <summary>DataFlow data plane IR (data/dataflow/data-plane).</summary>
[<RequireQualifiedAccess>]
type FlowNodeKind =
    | Source
    | Transformer
    | ApplyFilters
    /// Named subprocess reference (data/dataflow/flow-composition-subprocess); <see cref="FlowNode.InnerFlowId"/> holds nested flow id.
    | Composite

type FlowPort =
    { Name: PortName
      Type: DashPortType }

type FlowNode =
    { Id: FlowNodeId
      Kind: FlowNodeKind
      Inputs: FlowPort[]
      Outputs: FlowPort[]
      /// Set when <see cref="FlowNodeKind.Composite"/> (nested <c>flow &lt;id&gt;</c>).
      InnerFlowId: string option }

/// <summary>Endpoint on the <see cref="FlowGraph"/> — a node id and a port name (edge From/To), not an external SQL name.</summary>
type FlowNodePortRef =
    { NodeId: FlowNodeId
      PortName: PortName }

module FlowNodePortRef =

    let producer (nodeId: FlowNodeId) (portName: PortName) =
        { NodeId = nodeId; PortName = portName }

    let dotted (ref: FlowNodePortRef) =
        $"{FlowNodeId.value ref.NodeId}.{PortName.value ref.PortName}"

type FlowEdge =
    { From: FlowNodePortRef
      To: FlowNodePortRef }

type FlowGraph =
    { Graph: Graph<FlowNodeId, FlowNode, FlowEdge> }

    member this.Nodes : IReadOnlyDictionary<FlowNodeId, FlowNode> =
        this.Graph.Nodes :> IReadOnlyDictionary<_, _>

    member this.Edges : FlowEdge list =
        this.Graph.Edges

type FlowGraphDiagnostic =
    { Code: string
      Message: string
      Edge: FlowEdge option }

module FlowGraph =

    let empty : FlowGraph = { Graph = Graph.empty }

    let ofNodes (nodes: seq<FlowNode>) (edges: seq<FlowEdge>) : FlowGraph =
        let nodeList = Seq.toList nodes

        (Set.empty, nodeList)
        ||> List.fold (fun seen node ->
            if Set.contains node.Id seen then
                raise (DashSpecParseException($"Duplicate flow node '{FlowNodeId.value node.Id}'."))
            Set.add node.Id seen)
        |> ignore

        { Graph =
            Graph.create
                (fun n -> n.Id)
                (fun e -> e.From.NodeId, e.To.NodeId)
                nodeList
                edges }

    /// <summary>
    /// Slice the <see cref="FlowGraph"/> to the <paramref name="maxHops"/>-hop neighborhood around <paramref name="focusId"/>.
    /// Returns the full graph unchanged if <paramref name="focusId"/> is empty or not found.
    /// </summary>
    let sliceNeighborhood (focusId: string) (maxHops: int) (graph: FlowGraph) : FlowGraph =
        if String.IsNullOrWhiteSpace focusId then
            graph
        else
            let needle = focusId.Trim()
            let exact = FlowNodeId.create needle

            let centerOpt =
                if Map.containsKey exact graph.Graph.Nodes then
                    Some exact
                else
                    graph.Nodes.Keys
                    |> Seq.tryFind (fun k ->
                        (FlowNodeId.value k).Contains(needle, StringComparison.OrdinalIgnoreCase))

            match centerOpt with
            | None -> graph
            | Some center -> { Graph = GraphTraversal.sliceNeighborhood (max 1 maxHops) [ center ] graph.Graph }

    let private tryFindPort (portName: PortName) (ports: FlowPort[]) =
        ports |> Array.tryFind (fun port -> port.Name = portName)

    let private describePortType = function
        | DashPortType.Stream name -> $"stream {name}"
        | DashPortType.Scalar name -> $"scalar {name}"

    let private checkEdge (graph: Graph<FlowNodeId, FlowNode, FlowEdge>) (catalog: TypeCatalog) (binding: EdgeBinding<FlowNodeId, FlowEdge>) =
        let edge = binding.Edge
        match Map.tryFind binding.From graph.Nodes, Map.tryFind binding.To graph.Nodes with
        | None, _
        | _, None ->
            [ { Code = "DFLOW001"
                Message = "Edge references unknown flow node."
                Edge = Some edge } ]
        | Some fromNode, Some toNode ->
            match tryFindPort edge.From.PortName fromNode.Outputs, tryFindPort edge.To.PortName toNode.Inputs with
            | None, _
            | _, None ->
                [ { Code = "DFLOW002"
                    Message = $"Unknown port on edge {FlowNodePortRef.dotted edge.From} → {FlowNodePortRef.dotted edge.To}."
                    Edge = Some edge } ]
            | Some outputPort, Some inputPort ->
                let typeMismatch =
                    if TypeCatalog.portTypesCompatible outputPort.Type inputPort.Type then []
                    else
                        [ { Code = "DFLOW003"
                            Message =
                                $"Port type mismatch: {describePortType outputPort.Type} → {describePortType inputPort.Type} on edge {FlowNodePortRef.dotted edge.From} → {FlowNodePortRef.dotted edge.To}."
                            Edge = Some edge } ]

                let outputTypeName =
                    match outputPort.Type with
                    | DashPortType.Stream rowName -> rowName
                    | DashPortType.Scalar typeName -> typeName

                let missingCatalogType =
                    match TypeCatalog.tryGet catalog outputTypeName with
                    | Some _ -> []
                    | None ->
                        [ { Code = "DFLOW004"
                            Message = $"Type '{outputTypeName}' is not defined in the type catalog."
                            Edge = Some edge } ]

                typeMismatch @ missingCatalogType

    /// <summary>Prove row-type compatibility and acyclicity on the flow graph (data/types/dashflow-type-system compile-time graph check).</summary>
    let typeCheck (graph: FlowGraph) (catalog: TypeCatalog) : FlowGraphDiagnostic list =
        let edgeDiagnostics =
            graph.Graph.Bindings
            |> List.collect (checkEdge graph.Graph catalog)

        let cycleDiagnostics =
            GraphValidation.forbidCycles "DFLOW005" (fun _ -> true) graph.Graph
            |> List.map (fun issue ->
                let msg =
                    match issue.NodeId with
                    | Some nid -> $"Cycle detected in flow graph involving '{FlowNodeId.value nid}'."
                    | None -> issue.Message
                { Code = issue.Code
                  Message = msg
                  Edge = None })

        edgeDiagnostics @ cycleDiagnostics

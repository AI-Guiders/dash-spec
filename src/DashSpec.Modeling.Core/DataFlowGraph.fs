namespace DashSpec.Modeling.Core

open System
open System.Collections.Generic
open AIGuiders.Platform.Modeling.Graphs

/// <summary>DataFlow data plane IR (ADR-0078).</summary>
[<RequireQualifiedAccess>]
type FlowNodeKind =
    | Source
    | Transformer
    | ApplyFilters
    /// Named subprocess reference (ADR-0088); <see cref="FlowNode.InnerFlowId"/> holds nested flow id.
    | Composite

type FlowPort =
    { Name: string
      Type: DashPortType }

type FlowNode =
    { Id: string
      Kind: FlowNodeKind
      Inputs: FlowPort[]
      Outputs: FlowPort[]
      /// Set when <see cref="FlowNodeKind.Composite"/> (nested <c>flow &lt;id&gt;</c>).
      InnerFlowId: string option }

/// <summary>Endpoint on the <see cref="FlowGraph"/> — a node id and a port name (edge From/To), not an external SQL name.</summary>
type FlowNodePortRef =
    { NodeId: string
      PortName: string }

module FlowNodePortRef =

    let producer nodeId portName =
        if String.IsNullOrWhiteSpace nodeId then
            invalidArg "nodeId" "Flow producer node id is required."

        if String.IsNullOrWhiteSpace portName then
            invalidArg "portName" "Flow producer port name is required."

        { NodeId = nodeId; PortName = portName }

    let dotted (ref: FlowNodePortRef) = $"{ref.NodeId}.{ref.PortName}"

type FlowEdge =
    { From: FlowNodePortRef
      To: FlowNodePortRef }

type FlowGraph =
    { Graph: Graph<string, FlowNode, FlowEdge> }

    member this.Nodes : IReadOnlyDictionary<string, FlowNode> =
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

        let canonical =
            (Map.empty, nodeList)
            ||> List.fold (fun acc node ->
                if String.IsNullOrWhiteSpace node.Id then
                    invalidArg "nodes" "Flow node id is required."

                let key = node.Id.ToLowerInvariant()
                if Map.containsKey key acc then
                    raise (DashSpecParseException($"Duplicate flow node '{node.Id}'."))

                Map.add key node.Id acc)

        let canon (id: string) =
            Map.tryFind (id.ToLowerInvariant()) canonical |> Option.defaultValue id

        { Graph =
            Graph.create
                (fun n -> n.Id)
                (fun e -> canon e.From.NodeId, canon e.To.NodeId)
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
            let centerOpt =
                graph.Nodes.Keys
                |> Seq.tryFind (fun k -> String.Equals(k, needle, StringComparison.OrdinalIgnoreCase))
                |> Option.orElseWith (fun () ->
                    graph.Nodes.Keys
                    |> Seq.tryFind (fun k -> k.Contains(needle, StringComparison.OrdinalIgnoreCase)))

            match centerOpt with
            | None -> graph
            | Some center -> { Graph = GraphTraversal.sliceNeighborhood (max 1 maxHops) [ center ] graph.Graph }

    let private tryFindPort (node: FlowNode) (portName: string) (ports: FlowPort[]) =
        ports |> Array.tryFind (fun port -> String.Equals(port.Name, portName, StringComparison.OrdinalIgnoreCase))

    let private describePortType = function
        | DashPortType.Stream name -> $"stream {name}"
        | DashPortType.Scalar name -> $"scalar {name}"

    let private checkEdge (graph: Graph<string, FlowNode, FlowEdge>) (catalog: TypeCatalog) (binding: EdgeBinding<string, FlowEdge>) =
        let edge = binding.Edge
        match Map.tryFind binding.From graph.Nodes, Map.tryFind binding.To graph.Nodes with
        | None, _
        | _, None ->
            [ { Code = "DFLOW001"
                Message = "Edge references unknown flow node."
                Edge = Some edge } ]
        | Some fromNode, Some toNode ->
            match tryFindPort fromNode edge.From.PortName fromNode.Outputs, tryFindPort toNode edge.To.PortName toNode.Inputs with
            | None, _
            | _, None ->
                [ { Code = "DFLOW002"
                    Message = $"Unknown port on edge {edge.From.NodeId}.{edge.From.PortName} → {edge.To.NodeId}.{edge.To.PortName}."
                    Edge = Some edge } ]
            | Some outputPort, Some inputPort ->
                let typeMismatch =
                    if TypeCatalog.portTypesCompatible outputPort.Type inputPort.Type then []
                    else
                        [ { Code = "DFLOW003"
                            Message =
                                $"Port type mismatch: {describePortType outputPort.Type} → {describePortType inputPort.Type} on edge {edge.From.NodeId}.{edge.From.PortName} → {edge.To.NodeId}.{edge.To.PortName}."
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

    /// <summary>Prove row-type compatibility and acyclicity on the flow graph (ADR-0079 compile-time graph check).</summary>
    let typeCheck (graph: FlowGraph) (catalog: TypeCatalog) : FlowGraphDiagnostic list =
        let edgeDiagnostics =
            graph.Graph.Bindings
            |> List.collect (checkEdge graph.Graph catalog)

        let cycleDiagnostics =
            GraphValidation.forbidCycles "DFLOW005" (fun _ -> true) graph.Graph
            |> List.map (fun issue ->
                { Code = issue.Code
                  Message = issue.Message
                  Edge = None })

        edgeDiagnostics @ cycleDiagnostics

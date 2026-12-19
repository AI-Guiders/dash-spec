namespace DashSpec.Modeling.Parse.DataFlow

open System
open DashSpec.Modeling.Core

/// <summary>Resolve dashflow path from card input back to source (data/dataflow/data-plane).</summary>
module DataFlowPathResolver =

    type CardInputRef =
        { Alias: string
          NodeId: FlowNodeId
          PortName: PortName }

    type ResolvedPath =
        { Source: DataFlowSourceDef
          Transformers: DataFlowTransformerDef list }

    let private resolveUpstreamPort (flow: DataFlowModule) (inbound: FlowLinkDef) : PortName option =
        match inbound.FromPort with
        | Some port when not (String.IsNullOrWhiteSpace port) -> Some(PortName.create port)
        | _ ->
            let fromId = FlowNodeId.create inbound.FromNode
            let source =
                flow.Sources
                |> Seq.tryFind (fun s -> FlowNodeId.create s.Id = fromId)

            match source with
            | Some s when not (String.IsNullOrWhiteSpace s.OutputPort) -> Some(PortName.create s.OutputPort)
            | Some _ -> None
            | None ->
                let transformer =
                    flow.Transformers
                    |> Seq.tryFind (fun t -> FlowNodeId.create t.Id = fromId)

                match transformer with
                | Some t ->
                    t.DefaultOutputPort
                    |> Option.filter (fun p -> not (String.IsNullOrWhiteSpace p))
                    |> Option.map PortName.create
                | None -> None

    let rec private walk (flow: DataFlowModule) (nodeId: FlowNodeId) (portNameOpt: PortName option) (transformers: DataFlowTransformerDef list) =
        let nodeIdText = FlowNodeId.value nodeId
        let portText = portNameOpt |> Option.map PortName.value |> Option.defaultValue ""
        let source =
            flow.Sources
            |> Seq.tryFind (fun s -> FlowNodeId.create s.Id = nodeId)

        match source with
        | Some s ->
            match portNameOpt with
            | Some portName when PortName.create s.OutputPort = portName ->
                { Source = s; Transformers = transformers }
            | _ ->
                raise (
                    InvalidOperationException(
                        $"Source '{nodeIdText}' has no output port '{portText}' (output is '{s.OutputPort}')."
                    )
                )
        | None ->
            let transformer =
                flow.Transformers
                |> Seq.tryFind (fun t -> FlowNodeId.create t.Id = nodeId)
                |> Option.defaultWith (fun () ->
                    raise (InvalidOperationException($"DataFlow node '{nodeIdText}' was not found.")))

            let hasMatchingOutput =
                match portNameOpt with
                | None -> false
                | Some portName ->
                    transformer.Outputs
                    |> Seq.exists (fun (name, _) -> not (String.IsNullOrWhiteSpace name) && PortName.create name = portName)

            if not hasMatchingOutput then
                raise (InvalidOperationException($"Transformer '{nodeIdText}' has no output port '{portText}'."))

            let inboundLinks =
                flow.Links
                |> Seq.filter (fun l -> FlowNodeId.create l.ToNode = nodeId)
                |> Seq.toList

            if List.isEmpty inboundLinks then
                raise (
                    InvalidOperationException(
                        $"Transformer '{nodeIdText}' has no inbound links in dashflow '{flow.FlowId}'."
                    )
                )

            let inbound =
                if inboundLinks.Length = 1 then
                    inboundLinks.[0]
                else
                    inboundLinks
                    |> Seq.tryFind (fun l ->
                        match transformer.DefaultInputPort, l.ToPort with
                        | Some defaultPort, Some toPort when not (String.IsNullOrWhiteSpace defaultPort) && not (String.IsNullOrWhiteSpace toPort) ->
                            PortName.create toPort = PortName.create defaultPort
                        | _ -> false)
                    |> Option.defaultValue inboundLinks.[0]

            walk flow (FlowNodeId.create inbound.FromNode) (resolveUpstreamPort flow inbound) (transformer :: transformers)

    let resolve (flow: DataFlowModule) (input: CardInputRef) : ResolvedPath =
        try
            walk flow input.NodeId (Some input.PortName) []
        with
        | :? InvalidOperationException as ex when ex.Message.Contains("was not found") ->
            raise (
                InvalidOperationException(
                    $"Card input '{input.Alias}' references unknown dashflow node '{FlowNodeId.value input.NodeId}'."
                )
            )

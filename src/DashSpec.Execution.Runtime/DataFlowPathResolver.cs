
namespace DashSpec.Execution.Runtime;

/// <summary>Resolve dashflow path from card input back to source (data/dataflow/data-plane).</summary>
public static class DataFlowPathResolver
{
    public static DataFlowExecutionPath Resolve(DataFlowModuleDefinition flow, CardFlowInputDefinition input)
    {
        ArgumentNullException.ThrowIfNull(flow);
        ArgumentNullException.ThrowIfNull(input);

        var transformers = new List<DataFlowTransformerDefinition>();
        var nodeId = DashSpec.Modeling.Core.FlowNodeIdModule.value(input.NodeId);
        var portName = DashSpec.Modeling.Core.PortNameModule.value(input.PortName);

        while (true)
        {
            var source = flow.Sources.FirstOrDefault(s =>
                string.Equals(s.Id, nodeId, StringComparison.OrdinalIgnoreCase));
            if (source is not null)
            {
                if (!PortMatches(source.OutputPort, portName))
                {
                    throw new InvalidOperationException(
                        $"Source '{nodeId}' has no output port '{portName}' (output is '{source.OutputPort}').");
                }

                return new DataFlowExecutionPath(source, transformers);
            }

            var transformer = flow.Transformers.FirstOrDefault(t =>
                string.Equals(t.Id, nodeId, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException(
                    $"Card input '{input.Alias}' references unknown dashflow node '{nodeId}'.");

            if (!transformer.Outputs.Any(p => PortMatches(p.Item1, portName)))
            {
                throw new InvalidOperationException(
                    $"Transformer '{nodeId}' has no output port '{portName}'.");
            }

            transformers.Insert(0, transformer);

            var inboundLinks = flow.Links
                .Where(l => string.Equals(l.ToNode, nodeId, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (inboundLinks.Count == 0)
            {
                throw new InvalidOperationException(
                    $"Transformer '{nodeId}' has no inbound links in dashflow '{flow.FlowId}'.");
            }

            var inbound = inboundLinks.Count == 1
                ? inboundLinks[0]
                : inboundLinks.FirstOrDefault(l =>
                       !string.IsNullOrWhiteSpace(transformer.DefaultInputPort?.Value)
                       && string.Equals(l.ToPort?.Value, transformer.DefaultInputPort?.Value, StringComparison.OrdinalIgnoreCase))
                  ?? inboundLinks[0];

            nodeId = inbound.FromNode;
            portName = ResolveUpstreamPort(flow, inbound);
        }
    }

    private static string ResolveUpstreamPort(DataFlowModuleDefinition flow, DataFlowLinkDefinition inbound)
    {
        if (!string.IsNullOrWhiteSpace(inbound.FromPort?.Value))
        {
            return inbound.FromPort.Value;
        }

        var upstreamSource = flow.Sources.FirstOrDefault(s =>
            string.Equals(s.Id, inbound.FromNode, StringComparison.OrdinalIgnoreCase));
        if (upstreamSource is not null)
        {
            return upstreamSource.OutputPort;
        }

        var upstreamTransformer = flow.Transformers.FirstOrDefault(t =>
            string.Equals(t.Id, inbound.FromNode, StringComparison.OrdinalIgnoreCase));
        if (upstreamTransformer is not null && !string.IsNullOrWhiteSpace(upstreamTransformer.DefaultOutputPort?.Value))
        {
            return upstreamTransformer.DefaultOutputPort!.Value;
        }

        return string.Empty;
    }

    private static bool PortMatches(string expected, string actual) =>
        string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase);
}

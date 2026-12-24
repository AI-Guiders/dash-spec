using DashSpec.Abstractions.Data;

namespace DashSpec.Execution.Runtime;

/// <summary>Query compile source + optional dashflow transforms for a card (data/dataflow/data-plane, phase P3).</summary>
public static class DataFlowCardDataPipeline
{
    public static TypedRowBatch ApplyTransforms(
        DashboardDocument document,
        CardDefinition card,
        TypedRowBatch rows,
        FilterState? filters = null) =>
        ApplyTransforms(document, card.FlowInput?.Value, rows, filters, card.PageId?.Value);

    public static TypedRowBatch ApplyTransforms(
        DashboardDocument document,
        CardFlowInputDefinition? flowInput,
        TypedRowBatch rows,
        FilterState? filters = null,
        string? pageId = null)
    {
        if (flowInput is null || document.DataFlow is null || rows.IsEmpty)
        {
            return rows;
        }

        var path = DataFlowPathResolver.Resolve(document.DataFlow!.Value, flowInput);
        return path.Transformers.Count == 0
            ? rows
            : DataFlowBatchExecutor.Apply(rows, path.Transformers, filters, pageId);
    }
}

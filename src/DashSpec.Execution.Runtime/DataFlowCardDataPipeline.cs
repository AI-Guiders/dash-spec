using DashSpec.Abstractions.Data;

namespace DashSpec.Execution.Runtime;

/// <summary>Query compile source + optional dashflow transforms for a card (ADR-0078 P3).</summary>
public static class DataFlowCardDataPipeline
{
    public static TypedRowBatch ApplyTransforms(DashboardDocument document, CardDefinition card, TypedRowBatch rows) =>
        ApplyTransforms(document, card.FlowInput?.Value, rows);

    public static TypedRowBatch ApplyTransforms(
        DashboardDocument document,
        CardFlowInputDefinition? flowInput,
        TypedRowBatch rows)
    {
        if (flowInput is null || document.DataFlow is null || rows.IsEmpty)
        {
            return rows;
        }

        var path = DataFlowPathResolver.Resolve(document.DataFlow!.Value, flowInput);
        return path.Transformers.Count == 0
            ? rows
            : DataFlowBatchExecutor.Apply(rows, path.Transformers);
    }
}

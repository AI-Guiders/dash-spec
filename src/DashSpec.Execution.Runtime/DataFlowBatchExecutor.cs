using DashSpec.Abstractions.Data;
using DashSpec.Execution.Runtime;

namespace DashSpec.Execution.Runtime;

/// <summary>Run dashflow transformer steps on a typed row batch (data/dataflow/data-plane / data/transform/plugins v1).</summary>
public static class DataFlowBatchExecutor
{
    public static TypedRowBatch Apply(
        TypedRowBatch batch,
        IReadOnlyList<DataFlowTransformerDefinition> transformers,
        FilterState? filters = null,
        string? pageId = null)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(transformers);

        var current = batch;
        foreach (var transformer in transformers)
        {
            foreach (var step in transformer.Steps)
            {
                current = ApplyStep(current, step, transformer.Id, filters, pageId);
            }
        }

        return current;
    }

    private static TypedRowBatch ApplyStep(
        TypedRowBatch batch,
        DataFlowTransformStepDefinition step,
        string transformerId,
        FilterState? filters,
        string? pageId)
    {
        if (step.PluginId.Equals(BuiltinScalarTransformIds.ToZone, StringComparison.OrdinalIgnoreCase))
        {
            return ToZoneBatchTransform.Apply(batch, step.Parameters);
        }

        if (step.PluginId.Equals(BuiltinScalarTransformIds.IanaToTimeShift, StringComparison.OrdinalIgnoreCase)
            || step.PluginId.Equals(BuiltinScalarTransformIds.TimeShiftToIana, StringComparison.OrdinalIgnoreCase))
        {
            return batch;
        }

        if (step.PluginId.Equals(BuiltinScalarTransformIds.Reduce, StringComparison.OrdinalIgnoreCase))
        {
            return ReduceBatchTransform.Apply(batch, step.Parameters);
        }

        if (step.PluginId.Equals(OrderByStepSpec.PluginIdName, StringComparison.OrdinalIgnoreCase))
        {
            // The database query order compiled into the slot's SQL (data/transform/db-transforms-full-coverage) — a no-op
            // here; the layering invariant guarantees its position.
            return batch;
        }

        if (step.PluginId.Equals(BuiltinScalarTransformIds.Sort, StringComparison.OrdinalIgnoreCase))
        {
            // Display sort (data/transform/db-transforms-full-coverage): a stable sort over what arrived.
            return OrderByBatchTransform.Apply(batch, step.Parameters);
        }

        if (step.PluginId.Equals(BuiltinScalarTransformIds.Summarize, StringComparison.OrdinalIgnoreCase))
        {
            // The database summary compiled into the slot's SQL (data/transform/group-by-branch) — the rows
            // arrive already collapsed; the batch executor sees a no-op.
            return batch;
        }

        if (step.PluginId.Equals(BuiltinScalarTransformIds.Group, StringComparison.OrdinalIgnoreCase))
        {
            // Runtime display grouping (data/transform/runtime-grouping): contiguous group runs; rows stay rows.
            return GroupByBatchTransform.Apply(batch, step.Parameters);
        }

        if (step.PluginId.Equals(BuiltinScalarTransformIds.Round, StringComparison.OrdinalIgnoreCase))
        {
            return RoundBatchTransform.Apply(batch, step.Parameters);
        }

        if (step.PluginId.Equals(BuiltinScalarTransformIds.FillDates, StringComparison.OrdinalIgnoreCase))
        {
            return FillDatesBatchTransform.Apply(batch, step.Parameters, filters, pageId);
        }

        throw new NotSupportedException(
            $"DataFlow transform '{step.PluginId}' on transformer '{transformerId}' is not supported at runtime yet.");
    }
}

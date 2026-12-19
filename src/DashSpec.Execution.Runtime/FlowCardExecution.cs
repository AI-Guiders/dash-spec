using Microsoft.FSharp.Core;
using FSharpDataFlow = DashSpec.Modeling.Parse.DataFlow;

namespace DashSpec.Execution.Runtime;

/// <summary>Resolves card <c>input</c> against module dashflow for query compile (data/dataflow/data-plane, phase P3b).</summary>
public static class FlowCardExecution
{
    public static CardDefinition ApplyFlowInput(CardDefinition card, DashboardDocument document)
    {
        if (card.FlowInput is null || document.DataFlow is null)
        {
            return card;
        }

        if (!string.IsNullOrWhiteSpace(card.DataSource.Value))
        {
            return card;
        }

        var dataSource = MaterializeDataSource(document.DataFlow!.Value, card.FlowInput.Value);
        return card.WithDataSource(dataSource);
    }

    public static CardDiagramSlotDefinition ApplyFlowInputToSlot(
        CardDiagramSlotDefinition slot,
        DashboardDocument document)
    {
        if (slot.FlowInput is null || document.DataFlow is null)
        {
            return slot;
        }

        if (!string.IsNullOrWhiteSpace(slot.DataSource.Value))
        {
            return slot;
        }

        var dataSource = MaterializeDataSource(document.DataFlow!.Value, slot.FlowInput.Value);
        return slot.WithDataSource(dataSource);
    }

    public static DataSourceDefinition MaterializeDataSource(
        DataFlowModuleDefinition flow,
        CardFlowInputDefinition input)
    {
        var source = ResolveBackingSource(flow, input);
        var rowType = ResolvePortRowType(
                flow,
                DashSpec.Modeling.Core.FlowNodeIdModule.value(input.NodeId),
                DashSpec.Modeling.Core.PortNameModule.value(input.PortName))
            ?? source.OutputRowType;
        return ToDataSource(flow, source).WithRowsType(rowType);
    }

    public static string? ResolveProviderId(CardDefinition card)
    {
        if (card.FlowInput is not null && string.IsNullOrWhiteSpace(card.DataSource.Value))
        {
            throw new DashSpec.Modeling.Core.DashSpecFlowException(
                $"Card '{card.Id}' has flow input but no materialized datasource; call DocumentFlowBinder.MaterializeCard first.");
        }

        return card.DataSource.ProviderInfer ? null : card.DataSource.ProviderId?.Value;
    }

    public static DataFlowExecutionPath ResolvePath(DashboardDocument document, CardFlowInputDefinition input)
    {
        if (document.DataFlow is null)
        {
            throw new DashSpec.Modeling.Core.DashSpecFlowException("Dashboard document has no resolved dashflow module.");
        }

        return DataFlowPathResolver.Resolve(document.DataFlow!.Value, input);
    }

    private static DataFlowSourceDefinition ResolveBackingSource(
        DataFlowModuleDefinition flow,
        CardFlowInputDefinition input) =>
        DataFlowPathResolver.Resolve(flow, input).Source;

    private static string? ResolvePortRowType(
        DataFlowModuleDefinition flow,
        string nodeId,
        string portName)
    {
        var source = flow.Sources.FirstOrDefault(s =>
            string.Equals(s.Id, nodeId, StringComparison.OrdinalIgnoreCase));
        if (source is not null)
        {
            return PortMatches(source.OutputPort, portName) ? source.OutputRowType : null;
        }

        var transformer = flow.Transformers.FirstOrDefault(t =>
            string.Equals(t.Id, nodeId, StringComparison.OrdinalIgnoreCase));
        if (transformer is null)
        {
            return null;
        }

        return transformer.Outputs
            .FirstOrDefault(p => PortMatches(p.Item1, portName))
            ?.Item2;
    }

    private static bool PortMatches(string expected, string actual) =>
        string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase);

    private static DataSourceDefinition ToDataSource(DataFlowModuleDefinition flow, DataFlowSourceDefinition source)
    {
        if (FSharpDataFlow.CompositeSql.selectBody(flow, source) is { } body)
        {
            // data/transform/db-transforms-full-coverage, «SQL-лицо и управляемые артефакты»: a composite source materializes as a Sql/Query
            // datasource whose body is a SELECT over the composed FROM — the
            // F# CompositeSql SSOT (join sides l/r, union derived table u).
            return new DataSourceDefinition
            {
                Kind = DataSourceKind.Sql,
                Value = body.Value,
                SqlCarrier = Microsoft.FSharp.Core.FSharpOption<DataSourceSqlCarrier>.Some(DataSourceSqlCarrier.Query),
                Sheet = Microsoft.FSharp.Core.FSharpOption<string>.None,
                RowsType = source.OutputRowType,
            };
        }

        var leaf = (FSharpDataFlow.SourceOrigin.Leaf)source.Origin;

        var kind = leaf.kind.Equals(DataFlowSourceFromKind.View)
            ? DataSourceKind.View
            : DataSourceKind.Sql;
        DataSourceSqlCarrier? carrier = leaf.kind switch
        {
            { } carrierKind when carrierKind.Equals(DataFlowSourceFromKind.View) => null,
            { } carrierKind when carrierKind.Equals(DataFlowSourceFromKind.SqlQuery) => DataSourceSqlCarrier.Query,
            { } carrierKind when carrierKind.Equals(DataFlowSourceFromKind.SqlFile) => DataSourceSqlCarrier.File,
            _ => throw new InvalidOperationException($"Unsupported dashflow source carrier '{leaf.kind}'."),
        };

        return new DataSourceDefinition
        {
            Kind = kind,
            Value = leaf.value,
            SqlCarrier = carrier is { } value
                ? FSharpOption<DataSourceSqlCarrier>.Some(value)
                : FSharpOption<DataSourceSqlCarrier>.None,
            Sheet = FSharpOption<string>.None,
            RowsType = source.OutputRowType,
            ProviderInfer = FSharpDataFlow.DataFlowProviderBridge.isInfer(source.Provider),
            ProviderId = FSharpDataFlow.DataFlowProviderBridge.tryNamedId(source.Provider),
        };
    }
}

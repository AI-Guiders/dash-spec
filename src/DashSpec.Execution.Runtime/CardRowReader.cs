using DashSpec.Abstractions.Connectors;
using DashSpec.Abstractions.Data;
using DashSpec.Abstractions.Query;

namespace DashSpec.Execution.Runtime;

/// <summary>
/// Where a card's rows come from (plugins/input/input-module): a data sink is read as it is; any other source
/// is compiled to a query and sent to the connector. The caller supplies the query lazily, so a sink card
/// never compiles one.
/// </summary>
public sealed class CardRowReader(DataSinkRegistry sinks)
{
    public Task<TypedRowBatch> ReadAsync(
        CardDefinition effective,
        Func<CompiledQuery> compile,
        IDataSourceConnector connector,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(effective);
        ArgumentNullException.ThrowIfNull(compile);
        ArgumentNullException.ThrowIfNull(connector);

        return effective.DataSource.Kind == DataSourceKind.Sink
            ? sinks.ReadAsync(effective.DataSource.Value, cancellationToken)
            : connector.QueryAsync(compile(), cancellationToken);
    }
}

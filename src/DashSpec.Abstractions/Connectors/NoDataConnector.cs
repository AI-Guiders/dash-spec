using DashSpec.Abstractions.Data;
using DashSpec.Abstractions.Query;

namespace DashSpec.Abstractions.Connectors;

/// <summary>
/// The connector of a module that declares no <c>runtime</c> (plugins/input/input-module): every card of such a
/// module reads a data sink, so a query reaching this connector is a mistake and says so.
/// </summary>
public sealed class NoDataConnector : IDataSourceConnector
{
    public static NoDataConnector Instance { get; } = new();

    public string Id => "none";

    public Task<TypedRowBatch> QueryAsync(CompiledQuery query, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("This module declares no runtime, so it has no data provider: its cards must read a data sink.");

    public Task<IReadOnlyList<string>> QueryDistinctStringsAsync(string sql, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("This module declares no runtime, so it has no data provider: its cards must read a data sink.");
}
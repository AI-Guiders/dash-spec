using System.Collections.Concurrent;
using System.Data;
using DashSpec.Abstractions.Connectors;
using DashSpec.Abstractions.Data;
using DashSpec.Abstractions.Data.Acquisition;
using DashSpec.Abstractions.Query;
using Microsoft.Extensions.Options;
using OutWit.Database.AdoNet;

namespace DashSpec.Connector.WitDb;

/// <summary>
/// Shared single-connection registry per WitDB file path.
/// OutWit.Database is an embedded engine where each <see cref="WitDbConnection.Open"/> builds its own
/// <c>WitDatabase</c> + page cache; sharing one open connection per file avoids spawning multiple engines
/// and eliminates file-lock contention between readers and telemetry writers.
/// </summary>
public static class WitDbSharedConnections
{
    private sealed class SharedEntry : IDisposable
    {
        public required WitDbConnection Connection { get; init; }

        public SemaphoreSlim Gate { get; } = new(1, 1);

        public void EnsureOpen()
        {
            if (Connection.State != ConnectionState.Open)
            {
                Connection.Open();
            }
        }

        public void Dispose()
        {
            Gate.Dispose();
            Connection.Dispose();
        }
    }

    private static readonly ConcurrentDictionary<string, SharedEntry> Entries =
        new(StringComparer.OrdinalIgnoreCase);

    private static (string Key, string NormalizedConnectionString) Normalize(string connectionString)
    {
        var builder = new WitDbConnectionStringBuilder(connectionString);
        var dataSource = builder.DataSource;
        var key = !string.IsNullOrWhiteSpace(dataSource) &&
                  !string.Equals(dataSource, ":memory:", StringComparison.OrdinalIgnoreCase)
            ? Path.GetFullPath(dataSource)
            : connectionString.Trim();

        return (key, builder.ConnectionString);
    }

    private static SharedEntry GetEntry(string connectionString)
    {
        var (key, normalizedCs) = Normalize(connectionString);
        return Entries.GetOrAdd(key, _ => new SharedEntry
        {
            Connection = new WitDbConnection(normalizedCs),
        });
    }

    public static void Execute(string connectionString, Action<WitDbConnection> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        var entry = GetEntry(connectionString);
        entry.Gate.Wait();
        try
        {
            entry.EnsureOpen();
            action(entry.Connection);
        }
        finally
        {
            entry.Gate.Release();
        }
    }

    public static async Task<T> ExecuteAsync<T>(
        string connectionString,
        Func<WitDbConnection, CancellationToken, Task<T>> action,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        var entry = GetEntry(connectionString);
        await entry.Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            entry.EnsureOpen();
            return await action(entry.Connection, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            entry.Gate.Release();
        }
    }
}

public sealed class WitDbConnector(IOptions<WitDbConnectorOptions> options) : IDataSourceConnector
{
    private const int DefaultCommandTimeoutSeconds = 30;
    private const int DefaultMaxRows = 100_000;

    public string Id => "witdb";

    public Task<TypedRowBatch> QueryAsync(
        CompiledQuery query,
        CancellationToken cancellationToken = default) =>
        WitDbSharedConnections.ExecuteAsync(
            options.Value.ConnectionString,
            async (connection, ct) =>
            {
                await using var command = new WitDbCommand(query.Sql, connection)
                {
                    CommandTimeout = ResolveCommandTimeout(),
                };

                foreach (var parameter in query.Parameters)
                {
                    var witParam = command.CreateParameter();
                    witParam.ParameterName = NormalizeParameterName(parameter.Name);
                    witParam.DbType = parameter.ResolvedDbType;
                    witParam.Value = parameter.Value;
                    command.Parameters.Add(witParam);
                }

                await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
                var schema = query.RowSchema;
                var columnOrdinals = SqlRowMaterializer.ResolveColumnOrdinals(reader, schema);
                var rowValues = new List<DashValue[]>();
                var maxRows = ResolveMaxRows();

                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    if (rowValues.Count >= maxRows)
                    {
                        throw new InvalidOperationException(
                            $"SQL result exceeded max_rows ({maxRows}). Narrow filters or raise [providers.witdb] max_rows.");
                    }

                    rowValues.Add(SqlRowMaterializer.ReadRow(reader, schema, columnOrdinals, query.DateTimeFrame));
                }

                return TypedRowBatch.Create(schema, rowValues);
            },
            cancellationToken);

    public Task<IReadOnlyList<string>> QueryDistinctStringsAsync(
        string sql,
        CancellationToken cancellationToken = default) =>
        WitDbSharedConnections.ExecuteAsync<IReadOnlyList<string>>(
            options.Value.ConnectionString,
            async (connection, ct) =>
            {
                await using var command = new WitDbCommand(sql, connection)
                {
                    CommandTimeout = ResolveCommandTimeout(),
                };
                await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

                var values = new List<string>();
                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    if (!reader.IsDBNull(0))
                    {
                        values.Add(Convert.ToString(reader.GetValue(0)) ?? string.Empty);
                    }
                }

                return values;
            },
            cancellationToken);

    private static string NormalizeParameterName(string name) =>
        name.StartsWith('@') ? name : "@" + name;

    private int ResolveCommandTimeout() =>
        options.Value.CommandTimeoutSeconds > 0
            ? options.Value.CommandTimeoutSeconds
            : DefaultCommandTimeoutSeconds;

    private int ResolveMaxRows() =>
        options.Value.MaxRows > 0
            ? options.Value.MaxRows
            : DefaultMaxRows;
}

public sealed class WitDbConnectorOptions
{
    public const string SectionName = "Providers:WitDb";

    public string ConnectionString { get; set; } = string.Empty;

    public int CommandTimeoutSeconds { get; set; }

    public int MaxRows { get; set; }
}

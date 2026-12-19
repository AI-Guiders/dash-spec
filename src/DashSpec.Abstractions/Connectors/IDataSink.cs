using DashSpec.Abstractions.Data;

namespace DashSpec.Abstractions.Connectors;

/// <summary>Access a caller needs to write into a sink (plugins/input/input-module).</summary>
public enum SinkAccess
{
    Viewer = 0,
    Admin = 1,
}

public enum SinkWriteOutcome
{
    Saved,
    Rejected,
    Forbidden,
}

/// <summary>One value written to a sink: the target it belongs to, the property, and the value (null clears it).</summary>
public sealed record SinkWrite(string Target, string Property, string? Value);

public sealed record SinkWriteResult(SinkWriteOutcome Outcome, string? Reason = null)
{
    public static SinkWriteResult Saved { get; } = new(SinkWriteOutcome.Saved);

    public static SinkWriteResult Rejected(string reason) => new(SinkWriteOutcome.Rejected, reason);
}

/// <summary>
/// A store a <c>module input</c> flow ends in. Writing is a separate contract from
/// <see cref="IDataSourceConnector"/>, so a read-only connector can never be called to write.
/// The same sink returns its current values as rows, so a form reads what it wrote.
/// </summary>
public interface IDataSink
{
    string Id { get; }

    /// <summary>Access the host checks before any call to <see cref="WriteAsync"/>.</summary>
    SinkAccess RequiredAccess { get; }

    Task<TypedRowBatch> ReadAsync(CancellationToken cancellationToken = default);

    Task<SinkWriteResult> WriteAsync(SinkWrite write, CancellationToken cancellationToken = default);
}

/// <summary>Resolves sinks by id and enforces their declared access before a write reaches them.</summary>
public sealed class DataSinkRegistry(IEnumerable<IDataSink> sinks)
{
    private readonly IReadOnlyDictionary<string, IDataSink> _byId =
        sinks.ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);

    public IDataSink Resolve(string id) =>
        _byId.TryGetValue(id, out var sink)
            ? sink
            : throw new InvalidOperationException(
                $"Data sink '{id}' is not loaded. Available: {string.Join(", ", _byId.Keys.OrderBy(x => x))}.");

    public Task<TypedRowBatch> ReadAsync(string id, CancellationToken cancellationToken = default) =>
        Resolve(id).ReadAsync(cancellationToken);

    public async Task<SinkWriteResult> WriteAsync(
        string id,
        SinkWrite write,
        SinkAccess callerAccess,
        CancellationToken cancellationToken = default)
    {
        var sink = Resolve(id);
        if (callerAccess < sink.RequiredAccess)
        {
            return new SinkWriteResult(
                SinkWriteOutcome.Forbidden,
                $"Sink '{sink.Id}' requires {sink.RequiredAccess} access.");
        }

        return await sink.WriteAsync(write, cancellationToken).ConfigureAwait(false);
    }
}

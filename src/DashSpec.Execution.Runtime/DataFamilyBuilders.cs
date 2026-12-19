using DashSpec.Abstractions.Data;

namespace DashSpec.Execution.Runtime;

/// <summary>Typed handle of a declared data family: reads its payload back as <typeparamref name="T"/> without a cast.</summary>
public sealed record FamilyKey<T>(string Id)
    where T : class;

/// <summary>What a family builder sees: the effective card, its rows and the filter state; the pipeline's I/O stays outside.</summary>
public sealed class FamilyBuildContext
{
    public required CardDefinition Card { get; init; }

    public SpecLibrary? Library { get; init; }

    public required TypedRowBatch Rows { get; init; }

    public required FilterState Filters { get; init; }

    public required IReadOnlyDictionary<string, FilterDefinition> FilterIndex { get; init; }

    /// <summary>Filter names of the card as authored (bound plus local), before presets are resolved.</summary>
    public IReadOnlyList<string> CardFilterNames { get; init; } = [];

    public string? ColorPalette { get; init; }

    /// <summary>Runs the same card again under other filters (for period comparison); null where the pipeline offers no second query.</summary>
    public Func<FilterState, Task<TypedRowBatch>>? QueryWithFilters { get; init; }
}

public interface IFamilyBuilder
{
    string Id { get; }

    Type PayloadType { get; }

    Task<object> BuildAsync(FamilyBuildContext context);

    /// <summary>Payload of a card that has no data yet (loading, error): what the renderer needs to lay itself out. Null for none.</summary>
    object? Skeleton(CardDefinition card, SpecLibrary? library);
}

/// <summary>The builders of data families, by id (language/diagram/data-families-by-plugins).</summary>
public static class DataFamilyBuilders
{
    private sealed class Builder<T>(
        string id,
        Func<FamilyBuildContext, Task<T>> build,
        Func<CardDefinition, SpecLibrary?, T?>? skeleton) : IFamilyBuilder
        where T : class
    {
        public string Id => id;

        public Type PayloadType => typeof(T);

        public async Task<object> BuildAsync(FamilyBuildContext context) =>
            await build(context).ConfigureAwait(false);

        public object? Skeleton(CardDefinition card, SpecLibrary? library) => skeleton?.Invoke(card, library);
    }

    private static readonly Lock Gate = new();
    private static readonly Dictionary<string, IFamilyBuilder> Builders = new(StringComparer.OrdinalIgnoreCase);

    static DataFamilyBuilders()
    {
        ScalarFamily.Register();
        TableFamily.Register();
        ChartFamily.Register();
        MatrixFamily.Register();
        GanttFamily.Register();
    }

    /// <summary>Declares the builder of a family. Declaring the same id again with another payload type is an error.</summary>
    public static FamilyKey<T> Declare<T>(
        string id,
        Func<FamilyBuildContext, Task<T>> build,
        Func<CardDefinition, SpecLibrary?, T?>? skeleton = null)
        where T : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(build);

        lock (Gate)
        {
            if (Builders.TryGetValue(id.Trim(), out var existing) && existing.PayloadType != typeof(T))
            {
                throw new InvalidOperationException(
                    $"Data family '{id}' is already declared with payload {existing.PayloadType.Name}; cannot redeclare as {typeof(T).Name}.");
            }

            Builders[id.Trim()] = new Builder<T>(id.Trim(), build, skeleton);
        }

        return new FamilyKey<T>(id.Trim());
    }

    /// <summary>Ids of the declared families, for messages.</summary>
    public static IReadOnlyList<string> Ids
    {
        get
        {
            lock (Gate)
            {
                return [.. Builders.Keys.Order(StringComparer.OrdinalIgnoreCase)];
            }
        }
    }

    public static bool TryGet(string id, out IFamilyBuilder builder)
    {
        lock (Gate)
        {
            if (!string.IsNullOrWhiteSpace(id) && Builders.TryGetValue(id.Trim(), out var found))
            {
                builder = found;
                return true;
            }
        }

        builder = null!;
        return false;
    }
}

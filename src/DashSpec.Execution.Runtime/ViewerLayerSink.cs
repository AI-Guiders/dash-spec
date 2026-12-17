using DashSpec.Abstractions.Connectors;
using DashSpec.Abstractions.Data;
using DashSpec.Abstractions.Viewer;

namespace DashSpec.Execution.Runtime;

/// <summary>
/// The viewer's saved layer as a sink (dash/input/input-module): one row per saved property
/// (target, property, value). Writes go through <see cref="ViewerPreferences"/>, which validates the value
/// against the declaring provider and persists to the viewer's own cookie — nothing else is reachable.
/// </summary>
public sealed class ViewerLayerSink(ViewerPreferences preferences) : IDataSink
{
    private static readonly RowTypeSchema Schema = new(
        "viewer_layer_row",
        [
            new RowFieldSchema("target", DashPrimitiveKind.String),
            new RowFieldSchema("property", DashPrimitiveKind.String),
            new RowFieldSchema("value", DashPrimitiveKind.String),
            new RowFieldSchema("input", DashPrimitiveKind.String),
            new RowFieldSchema("min", DashPrimitiveKind.Int),
            new RowFieldSchema("max", DashPrimitiveKind.Int),
            new RowFieldSchema("options", DashPrimitiveKind.String),
        ]);

    public string Id => "viewer_layer";

    public SinkAccess RequiredAccess => SinkAccess.Viewer;

    /// <summary>One row per setting a provider declared for a target; the value is empty until the viewer sets it.</summary>
    public Task<TypedRowBatch> ReadAsync(CancellationToken cancellationToken = default)
    {
        var rows = preferences.Declarations
            .SelectMany(d => d.AppliesTo.Select(target => (target, d)))
            .OrderBy(x => x.target, StringComparer.Ordinal)
            .Select(x => Row(x.target, x.d))
            .ToList();
        return Task.FromResult(TypedRowBatch.Create(Schema, rows));
    }

    private DashValue[] Row(string target, ViewerPropertyDeclaration declaration)
    {
        var saved = preferences.LayerFor(target).TryGetValue(declaration.Name, out var value) ? value : null;
        return
        [
            DashValue.FromString(target),
            DashValue.FromString(declaration.Name),
            saved is null ? DashValue.NullOf(DashPrimitiveKind.String) : DashValue.FromString(saved),
            DashValue.FromString(declaration.Input.ToString().ToLowerInvariant()),
            declaration.Min is { } min ? DashValue.FromInt(min) : DashValue.NullOf(DashPrimitiveKind.Int),
            declaration.Max is { } max ? DashValue.FromInt(max) : DashValue.NullOf(DashPrimitiveKind.Int),
            DashValue.FromString(string.Join(',', declaration.Options)),
        ];
    }

    public async Task<SinkWriteResult> WriteAsync(SinkWrite write, CancellationToken cancellationToken = default)
    {
        var outcome = await preferences.SetAsync(write.Target, write.Property, write.Value).ConfigureAwait(false);
        return outcome switch
        {
            ViewerSetOutcome.Saved => SinkWriteResult.Saved,
            ViewerSetOutcome.TooLarge => SinkWriteResult.Rejected("The saved layer would not fit in the viewer's cookie."),
            _ => SinkWriteResult.Rejected($"'{write.Property}' does not accept '{write.Value}'."),
        };
    }
}

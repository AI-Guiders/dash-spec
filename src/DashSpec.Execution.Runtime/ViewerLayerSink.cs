using DashSpec.Abstractions.Connectors;
using DashSpec.Abstractions.Data;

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
        ]);

    public string Id => "viewer_layer";

    public SinkAccess RequiredAccess => SinkAccess.Viewer;

    public Task<TypedRowBatch> ReadAsync(CancellationToken cancellationToken = default)
    {
        var rows = preferences.All()
            .SelectMany(layer => layer.Values.Select(v => new[]
            {
                DashValue.FromString(layer.Target),
                DashValue.FromString(v.Key),
                DashValue.FromString(v.Value),
            }))
            .ToList();
        return Task.FromResult(TypedRowBatch.Create(Schema, rows));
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

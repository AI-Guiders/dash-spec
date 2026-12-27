using DashSpec.Abstractions.Connectors;
using DashSpec.Abstractions.Data;
using DashSpec.Abstractions.Viewer;

namespace DashSpec.Execution.Runtime;

/// <summary>
/// The viewer's saved layer as a sink (plugins/input/input-module): one row per saved property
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

    /// <summary>
    /// One row per setting of every diagram kind a provider declared something for. A declaration for a family
    /// (<c>chart</c>) is offered to each of its kinds (<c>bar</c>, <c>line</c>…): a kind is adjusted on its own,
    /// and a preview shows that kind. The value is empty until the viewer sets it.
    /// </summary>
    public Task<TypedRowBatch> ReadAsync(CancellationToken cancellationToken = default)
    {
        var rows = DashSpec.Modeling.Parse.Diagram.DiagramKindRegistry.knownKinds()
            .Select(kind => DashSpec.Modeling.Parse.Diagram.DiagramKindRegistry.tryResolve(kind))
            .Where(found => found.Item1)
            .Select(found => found.Item2)
            .SelectMany(spec => preferences.Declarations
                .Where(declaration => declaration.AppliesToDiagram(spec.Id, spec.DataFamily))
                .Select(declaration => Row(spec.Id, declaration)))
            .ToList();
        rows.AddRange(DashSpec.Modeling.Parse.Card.SlotRoles.roleWords.SelectMany(role => preferences.Declarations
            .Where(declaration => declaration.AppliesToDiagram(SlotRoleTargets.For(role), SlotRoleTargets.Family))
            .Select(declaration => Row(SlotRoleTargets.For(role), declaration))));
        // Surface-wide settings (the stack's theme): one row per declaration addressed to the app target.
        rows.AddRange(preferences.Declarations
            .Where(declaration => declaration.AppliesToDiagram(ViewerAppTargets.Target, ViewerAppTargets.Family))
            .Select(declaration => Row(ViewerAppTargets.Target, declaration)));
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

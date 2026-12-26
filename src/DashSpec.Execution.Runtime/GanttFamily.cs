namespace DashSpec.Execution.Runtime;

/// <summary>The gantt family, declared through the same registry as any family. Its payload is the timeline itself.</summary>
public static class GanttFamily
{
    public static FamilyKey<GanttPayload> Key { get; } = new(DataFamilyIds.Gantt);

    internal static void Register() =>
        DataFamilyBuilders.Declare(DataFamilyIds.Gantt, BuildAsync);

    private static Task<GanttPayload> BuildAsync(FamilyBuildContext context) =>
        Task.FromResult(ChartDataBuilder.BuildGantt(
            context.Rows,
            context.Card.Diagram,
            ChartChromeProperties.Merge(context.Card, context.Library)) with
        {
            VisibleRows = CompositionResolution.ResolveVisibleRows(context.Card, context.Library),
        });
}

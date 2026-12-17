namespace DashSpec.Execution.Runtime;

/// <summary>Payload of the chart family. <see cref="Detail"/> is the chart before the series cap
/// (series_transform) folded the tail into "Other"; null when no cap is set.</summary>
public sealed record ChartCardPayload(ChartPayload Chart, ChartPayload? Detail, ChartPresentation Presentation)
    : IDetailViewPayload
{
    public bool HasDetail => Detail is not null;

    public ChartCardPayload ForView(bool detailView) =>
        detailView && Detail is not null ? this with { Chart = Detail } : this;

    object IDetailViewPayload.ForView(bool detailView) => ForView(detailView);
}

/// <summary>The chart family, declared through the same registry as any family.</summary>
public static class ChartFamily
{
    public static FamilyKey<ChartCardPayload> Key { get; } = new(DataFamilyIds.Chart);

    internal static void Register() =>
        DataFamilyBuilders.Declare(DataFamilyIds.Chart, BuildAsync, Skeleton);

    private static Task<ChartCardPayload> BuildAsync(FamilyBuildContext context)
    {
        var card = context.Card;
        var transform = CompositionResolution.ResolveSeriesTransform(card, context.Library);
        // TODO(detail-chart): the capped chart is a function of the full one; derive it at display time instead of building twice.
        var chart = ChartDataBuilder.BuildChart(context.Rows, card.Diagram, transform, card, context.Library, context.ColorPalette);
        var detail = transform is null
            ? null
            : ChartDataBuilder.BuildChart(context.Rows, card.Diagram, null, card, context.Library, context.ColorPalette);
        return Task.FromResult(new ChartCardPayload(
            chart,
            detail,
            CompositionResolution.ResolveChartPresentation(card, context.Library)));
    }

    private static ChartCardPayload Skeleton(CardDefinition card, SpecLibrary? library) =>
        new(new ChartPayload([], []), null, CompositionResolution.ResolveChartPresentation(card, library));
}

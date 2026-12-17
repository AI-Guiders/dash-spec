namespace DashSpec.Execution.Runtime;

/// <summary>Payload of the matrix family. <see cref="Detail"/> is the matrix before the series cap
/// (series_transform) folded the tail into "Other"; null when no cap is set.</summary>
public sealed record MatrixCardPayload(MatrixPayload Matrix, MatrixPayload? Detail, MatrixPresentation Presentation)
    : IDetailViewPayload
{
    public bool HasDetail => Detail is not null;

    public MatrixCardPayload ForView(bool detailView) =>
        detailView && Detail is not null ? this with { Matrix = Detail } : this;

    object IDetailViewPayload.ForView(bool detailView) => ForView(detailView);
}

/// <summary>The matrix family, declared through the same registry as any family.</summary>
public static class MatrixFamily
{
    public static FamilyKey<MatrixCardPayload> Key { get; } = new(DataFamilyIds.Matrix);

    internal static void Register() =>
        DataFamilyBuilders.Declare(DataFamilyIds.Matrix, BuildAsync, Skeleton);

    private static Task<MatrixCardPayload> BuildAsync(FamilyBuildContext context)
    {
        var card = context.Card;
        var transform = CompositionResolution.ResolveSeriesTransform(card, context.Library);
        var tooltip = card.Tooltip?.Value;
        var matrix = ChartDataBuilder.BuildHeatmap(context.Rows, card.Diagram, transform, tooltip);
        var detail = transform is null
            ? null
            : ChartDataBuilder.BuildHeatmap(context.Rows, card.Diagram, null, tooltip);
        return Task.FromResult(new MatrixCardPayload(matrix, detail, MatrixPresentation.FromCard(card, context.Library)));
    }

    private static MatrixCardPayload Skeleton(CardDefinition card, SpecLibrary? library) =>
        new(new MatrixPayload([], [], [], 0, 0), null, MatrixPresentation.FromCard(card, library));
}

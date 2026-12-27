namespace DashSpec.Execution.Runtime;

/// <summary>Marker drawn in the legend's <c>sign</c> role (presentation/card-interior/legend-slot).</summary>
public enum LegendSignKind
{
    Line,
    Rectangle,
    Circle,
    Scale,
}

/// <summary>One legend element: a chart series/category or the single heatmap scale (presentation/card-interior/legend-slot).</summary>
public sealed record CardLegendItem(
    string Key,
    LegendSignKind Sign,
    string? Color = null,
    string? Description = null,
    string? Min = null,
    string? Max = null,
    string? ColorScale = null);

/// <summary>The ready legend render plan: row-template cells placed for every item and the items in data order.</summary>
public sealed record CardLegendRender(
    string TemplateName,
    RowListPlanValue Plan,
    IReadOnlyList<CardLegendItem> Items);

/// <summary>
/// Builds the legend plan after the card data is read: elements come from the diagram payload builder,
/// rows and role columns from the report's row template (presentation/card-interior/legend-slot, presentation/layout/row-template).
/// </summary>
public static class CardLegendRenderBuilder
{
    public const string ChartRowTemplate = "legend_row";
    public const string MatrixRowTemplate = "legend_scale";
    private const string Consumer = "legend";

    public static CardLegendRender? Build(
        DashboardDocument document,
        CardDefinition card,
        string resolvedKind,
        object? payload,
        SpecLibrary? library)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(card);
        ArgumentException.ThrowIfNullOrWhiteSpace(resolvedKind);

        var spec = LegendSlotSpec.Resolve(card, library, resolvedKind, document.DashboardFilters);
        if (!spec.IsVisible)
        {
            return null;
        }

        var kind = DiagramKindRegistry.Resolve(resolvedKind).Id.ToLowerInvariant();
        var family = DiagramKindRegistry.Resolve(resolvedKind).DataFamily;
        if (string.Equals(family, DataFamilyIds.Chart, StringComparison.OrdinalIgnoreCase))
        {
            if (payload is not ChartCardPayload chartCard)
            {
                return null;
            }

            var items = BuildChartItems(kind, chartCard.Chart);
            var template = RowTemplateCatalog.Resolve(document, ChartRowTemplate);
            var plan = RowListPlan.Plan(
                ChartRowTemplate,
                template,
                items.Count,
                ["sign", "description"],
                Consumer);
            return new CardLegendRender(ChartRowTemplate, plan, items);
        }

        if (string.Equals(family, DataFamilyIds.Matrix, StringComparison.OrdinalIgnoreCase))
        {
            if (payload is not MatrixCardPayload matrixCard ||
                !matrixCard.Presentation.ShowsGradientLegend)
            {
                return null;
            }

            var min = matrixCard.Presentation.FormatLegendMin(matrixCard.Matrix.Min, matrixCard.Matrix.Max);
            var max = matrixCard.Presentation.FormatLegendMax(matrixCard.Matrix.Min, matrixCard.Matrix.Max);
            var item = new CardLegendItem(
                Key: string.Empty,
                Sign: LegendSignKind.Scale,
                Min: min,
                Max: max,
                ColorScale: HeatmapColorScale.Normalize(matrixCard.Presentation.ColorScale));
            var template = RowTemplateCatalog.Resolve(document, MatrixRowTemplate);
            var plan = RowListPlan.Plan(
                MatrixRowTemplate,
                template,
                1,
                ["min", "scale", "max"],
                Consumer);
            return new CardLegendRender(MatrixRowTemplate, plan, [item]);
        }

        return null;
    }

    private static IReadOnlyList<CardLegendItem> BuildChartItems(string kind, ChartPayload chart)
    {
        if (kind is "pie" or "donut" or "doughnut")
        {
            var points = chart.Series.FirstOrDefault()?.PointColors;
            var items = new List<CardLegendItem>(chart.Labels.Count);
            for (var i = 0; i < chart.Labels.Count; i++)
            {
                var label = chart.Labels[i];
                if (string.IsNullOrWhiteSpace(label))
                {
                    continue;
                }

                var color = points is not null && i < points.Count ? points[i] : null;
                items.Add(new CardLegendItem(
                    Key: label,
                    Sign: LegendSignKind.Circle,
                    Color: color,
                    Description: label));
            }

            return items;
        }

        if (chart.Series.Count <= 1)
        {
            return [];
        }

        var sign = kind switch
        {
            "bar" or "histogram" => LegendSignKind.Rectangle,
            "scatter" => LegendSignKind.Circle,
            _ => LegendSignKind.Line,
        };
        return chart.Series
            .Select(series => new CardLegendItem(
                Key: series.Name ?? string.Empty,
                Sign: sign,
                Color: series.Color,
                Description: series.Name ?? string.Empty))
            .ToList();
    }
}

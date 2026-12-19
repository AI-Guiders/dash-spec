using DashSpec.Execution.Runtime;

namespace DashSpec.Viz;

public static class ChartHeightStyle
{
    /// <summary>The width of one category when the viewer counts the chart width in categories.</summary>
    private const int CategoryPx = 48;

    public static string Resolve(CardRenderResult card, bool detailView = false)
    {
        var style = ResolveHeight(card, detailView);
        return card.ForView(detailView).PayloadOf(ChartFamily.Key)?.Presentation?.WidthCategories is { } categories
            ? $"{style}width:{categories * CategoryPx}px;max-width:100%;overflow:auto;"
            : style;
    }

    private static string ResolveHeight(CardRenderResult card, bool detailView)
    {
        var payload = card.ForView(detailView).PayloadOf(ChartFamily.Key);
        var presentation = payload?.Presentation;
        var baseHeight = presentation?.HeightPx ?? 280;
        var chart = payload?.Chart;

        // stretch_mode = fill (WPF Stretch vocabulary): the chart takes the slot height;
        // the resolved px height rides as the floor (up_only) / cap (down_only).
        if (presentation is { StretchMode: VizStretchMode.Fill })
        {
            return VizStretch.ContainerStyle(presentation.StretchMode, presentation.StretchDirection, baseHeight);
        }

        // Horizontal bars give every category its own row — Radzen's vertical category
        // axis does not skip overlapping labels (chartjs autoSkip did), so the wrap grows
        // with the category count on the board as well as in the detail view.
        if (chart is not null &&
            presentation?.Orientation is ChartOrientation.Horizontal &&
            chart.Labels.Count > 8)
        {
            var expanded = Math.Clamp(chart.Labels.Count * 26 + 64, baseHeight, 2400);
            return detailView
                ? $"height:{expanded}px;min-height:{baseHeight}px;"
                : $"height:{expanded}px;";
        }

        if (!detailView)
        {
            return $"height:{baseHeight}px;";
        }

        if (chart is null)
        {
            return $"height:{Math.Max(baseHeight, 420)}px;";
        }

        if (chart.Labels.Count > 24 || chart.Series.Count > 8)
        {
            return $"height:{Math.Max(baseHeight, 480)}px;";
        }

        return $"height:{Math.Max(baseHeight, 420)}px;";
    }
}

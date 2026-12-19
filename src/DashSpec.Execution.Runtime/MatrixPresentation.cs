

namespace DashSpec.Execution.Runtime;

public sealed record MatrixPresentation(
    int HeightPx = 320,
    int? VisibleRows = null,
    string? XLabel = null,
    string? YLabel = null,
    string? ValueLabel = null,
    string? TooltipLabel = null,
    TooltipFormat TooltipFormat = TooltipFormat.Inline,
    string TooltipSplit = ", ",
    string XFormat = "date.short",
    string YFormat = "user.short",
    string ColorScale = "heat",
    VizValueLabelMode ValueLabels = VizValueLabelMode.Auto,
    int ValueLabelsThresholdPx = VizAxisPresentationParser.DefaultValueLabelsThresholdPx,
    bool AxisLabelsX = true,
    bool AxisLabelsY = true,
    MatrixAxisScrollMode AxisScroll = MatrixAxisScrollMode.Sticky,
        string? ToolbarValueLabels = null,
        string? ToolbarAxisLabelsX = null,
        string? ToolbarAxisLabelsY = null,
        LegendDefinition? Legend = null,
        bool HasTooltip = false,
        VizStretchMode StretchMode = VizStretchMode.None,
        VizStretchDirection StretchDirection = VizStretchDirection.UpOnly,
        string? XAxisPlacement = null,
        string? YAxisPlacement = null,
        string? Align = null,
        int CellPx = 32,
        VizFrame? Frame = null) : IVizAxisPresentationSpec
{
    public static MatrixPresentation FromCard(CardDefinition card, SpecLibrary? library = null)
    {
        var diagram = card.Diagram;
        var height = CompositionResolution.ResolveMatrixHeightPx(card, library);
        var visibleRows = CompositionResolution.ResolveVisibleRows(card, library);

        var tooltipFormat = InspectPresentationParser.ToTooltipFormat(card.Inspect?.Value);
        var tooltipSplit = card.Inspect?.Value.Split ?? ", ";
        var tooltipLabel = card.Inspect?.Value?.Label?.Value;

        var xFormat = LabelFormat.ResolveAxisFormat(diagram.Properties.GetValueOrDefault("x_format"));
        var yFormat = diagram.Properties.GetValueOrDefault("y_format") ?? "user.short";
        var valueLabels = VizAxisPresentationParser.ParseValueLabels(diagram.Properties);
        var valueLabelsThreshold = VizAxisPresentationParser.ParseValueLabelsThreshold(diagram.Properties);
        var axisLabelsX = VizAxisPresentationParser.ParseAxisLabels(diagram.Properties, "axis_labels_x");
        var axisLabelsY = VizAxisPresentationParser.ParseAxisLabels(diagram.Properties, "axis_labels_y");
        var toolbarValueLabels = VizAxisPresentationParser.ParseToolbarLabel(diagram.Properties, "toolbar_value_labels");
        var toolbarAxisLabelsX = VizAxisPresentationParser.ParseToolbarLabel(diagram.Properties, "toolbar_axis_labels_x");
        var toolbarAxisLabelsY = VizAxisPresentationParser.ParseToolbarLabel(diagram.Properties, "toolbar_axis_labels_y");
        var axisScroll = VizAxisPresentationParser.ParseAxisScroll(diagram.Properties);

        var stretchProps = ChartChromeProperties.Merge(card, library);
        var colorScale = ResolveKnob(stretchProps, diagram.Properties, "color_scale") ?? "heat";

        return new MatrixPresentation(
            height,
            visibleRows,
            DiagramBindings.Label(diagram, "x"),
            DiagramBindings.Label(diagram, "y"),
            DiagramBindings.Label(diagram, "value"),
            tooltipLabel,
            tooltipFormat,
            tooltipSplit,
            xFormat,
            yFormat,
            colorScale,
            valueLabels,
            valueLabelsThreshold,
            axisLabelsX,
            axisLabelsY,
            axisScroll,
            toolbarValueLabels,
            toolbarAxisLabelsX,
            toolbarAxisLabelsY,
            card.Legend?.Value,
            card.Tooltip is not null,
            VizStretch.ResolveMode(stretchProps),
            VizStretch.ResolveDirection(stretchProps),
            ParsePlacement(ResolveKnob(stretchProps, diagram.Properties, "x_axis_placement"), "x_axis_placement", "top", "bottom"),
            ParsePlacement(ResolveKnob(stretchProps, diagram.Properties, "y_axis_placement"), "y_axis_placement", "left", "right"),
            ParsePlacement(ResolveKnob(stretchProps, diagram.Properties, "align"), "align", "left", "center"),
            ResolveCellPx(ResolveKnob(stretchProps, diagram.Properties, "cell_size")),
            VizFrame.From(ResolveKnob(stretchProps, diagram.Properties, "frame_width"), ResolveKnob(stretchProps, diagram.Properties, "frame_height")));
    }

    private static int ResolveCellPx(string? raw) =>
        int.TryParse(raw?.Trim(), out var px) ? Math.Clamp(px, 20, 48) : 32;

    /// <summary>Placement knobs resolve from the presentation preset (stdlib heatmap_tall
    /// carries the explicit defaults) with the per-diagram property as an override —
    /// the same precedence as height/visible_rows. Without the preset lookup the knob
    /// never reaches the renderer and the loud "align is not declared" gate fires on
    /// every spec that only uses the preset.</summary>
    private static string? ResolveKnob(
        IReadOnlyDictionary<string, string> chromeProps,
        IReadOnlyDictionary<string, string> diagramProps,
        string key)
    {
        if (chromeProps.TryGetValue(key, out var fromChrome) && !string.IsNullOrWhiteSpace(fromChrome))
        {
            return fromChrome;
        }

        return diagramProps.TryGetValue(key, out var fromDiagram) && !string.IsNullOrWhiteSpace(fromDiagram)
            ? fromDiagram
            : null;
    }

    /// <summary>Placement knobs (<c>x_axis_placement = top|bottom</c>,
    /// <c>y_axis_placement = left|right</c>, <c>align = left|center</c>): no silent
    /// fallbacks — absent stays null (the renderer's documented natural layout applies),
    /// an unknown word is a loud parse error. Explicit defaults live in the spec
    /// presentation presets (stdlib heatmap_tall), not in code.</summary>
    private static string? ParsePlacement(string? raw, string property, string first, string second)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var value = raw.Trim().ToLowerInvariant();
        return value switch
        {
            var v when v == first || v == second => v,
            _ => throw new DashSpecParseException(
                $"diagram: unknown {property} '{raw.Trim()}' — expected {first} or {second}."),
        };
    }

    public bool ShowsGradientLegend =>
        Legend?.Show?.Value is false
            ? false
            : Legend is not null &&
              (!string.IsNullOrWhiteSpace(Legend.MinLabel?.Value) || !string.IsNullOrWhiteSpace(Legend.MaxLabel?.Value));

    public string? FormatLegendMin(double min, double max) =>
        ShowsGradientLegend ? FormatLegendTemplate(Legend?.MinLabel?.Value, min, max) : null;

    public string? FormatLegendMax(double min, double max) =>
        ShowsGradientLegend ? FormatLegendTemplate(Legend?.MaxLabel?.Value, min, max) : null;

    private static string? FormatLegendTemplate(string? template, double min, double max)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return null;
        }

        return template
            .Replace("{min}", min.ToString("0"), StringComparison.Ordinal)
            .Replace("{max}", max.ToString("0"), StringComparison.Ordinal);
    }
}

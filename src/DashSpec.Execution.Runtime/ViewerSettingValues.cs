using System.Globalization;

namespace DashSpec.Execution.Runtime;

/// <summary>
/// The values a My View form starts with: the presentation that is in effect for the report's card right now,
/// defaults included. Only the settings the card itself can show are listed; a missing key means the setting has
/// no explicit value (for example a chart width that follows the card).
/// </summary>
public static class ViewerSettingValues
{
    public static IReadOnlyDictionary<string, string> ForChart(ChartPresentation presentation)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["legend"] = presentation.Legend,
            ["stacked"] = presentation.Stacked ? "true" : "false",
            ["orientation"] = presentation.Orientation == ChartOrientation.Horizontal ? "horizontal" : "vertical",
            ["grid_lines"] = GridLines(presentation.GridLinesX, presentation.GridLinesY),
            ["markers"] = presentation.Markers ? "true" : "false",
        };
        if (presentation.WidthCategories is { } width)
        {
            values["width"] = width.ToString(CultureInfo.InvariantCulture);
        }

        return values;
    }

    public static IReadOnlyDictionary<string, string> ForMatrix(MatrixPresentation presentation)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["cell_size"] = presentation.CellPx.ToString(CultureInfo.InvariantCulture),
            ["color_scale"] = presentation.ColorScale,
        };
        if (presentation.VisibleRows is { } rows)
        {
            values["visible_rows"] = rows.ToString(CultureInfo.InvariantCulture);
        }

        if (presentation.WidthCells is { } width)
        {
            values["width"] = width.ToString(CultureInfo.InvariantCulture);
        }

        return values;
    }

    public static IReadOnlyDictionary<string, string> ForTable(TablePresentation presentation) => new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["page_size"] = presentation.PageSize.ToString(CultureInfo.InvariantCulture),
        ["density"] = presentation.Density == TableDensity.Compact ? "compact" : "comfortable",
        ["column_filters"] = presentation.ColumnFilters ? "true" : "false",
        ["grouping"] = presentation.AllowGrouping ? "true" : "false",
        ["frozen_columns"] = presentation.FrozenColumns.ToString(CultureInfo.InvariantCulture),
        ["column_size"] = ColumnSize(presentation.DefaultColumnSize),
        ["align"] = Align(presentation.DefaultAlign),
    };

    public static IReadOnlyDictionary<string, string> ForSlot(SlotSide side) => new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["position"] = side.ToString().ToLowerInvariant(),
    };

    private static string GridLines(bool x, bool y) => (x, y) switch
    {
        (true, true) => "both",
        (true, false) => "x",
        (false, true) => "y",
        _ => "none",
    };

    private static string ColumnSize(DashSpec.Modeling.Parse.Syntax.TableColumnSize? size) =>
        size is null ? "content"
        : size.IsHeader ? "header"
        : size.IsCells ? "cells"
        : size.IsFill ? "fill"
        : "content";

    private static string Align(DashSpec.Modeling.Parse.Syntax.TableColumnAlign? align) =>
        align is null ? "left"
        : align.IsCenter ? "center"
        : align.IsRight ? "right"
        : align.IsJustify ? "justify"
        : "left";
}

using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

public sealed class ViewerSettingValuesTests
{
    [Fact]
    public void Chart_values_are_the_effective_presentation_defaults_and_overrides()
    {
        var defaults = ViewerSettingValues.ForChart(new ChartPresentation());
        Assert.Equal("bottom", defaults["legend"]);
        Assert.Equal("false", defaults["stacked"]);
        Assert.Equal("vertical", defaults["orientation"]);
        Assert.Equal("both", defaults["grid_lines"]);
        Assert.Equal("true", defaults["markers"]);
        Assert.False(defaults.ContainsKey("width"));

        var changed = ViewerSettingValues.ForChart(new ChartPresentation(
            Legend: "right",
            Stacked: true,
            Orientation: ChartOrientation.Horizontal,
            GridLinesX: true,
            GridLinesY: false,
            Markers: false,
            WidthCategories: 12));
        Assert.Equal("right", changed["legend"]);
        Assert.Equal("true", changed["stacked"]);
        Assert.Equal("horizontal", changed["orientation"]);
        Assert.Equal("x", changed["grid_lines"]);
        Assert.Equal("false", changed["markers"]);
        Assert.Equal("12", changed["width"]);
        Assert.Equal("none", ViewerSettingValues.ForChart(new ChartPresentation(GridLinesX: false, GridLinesY: false))["grid_lines"]);
        Assert.Equal("y", ViewerSettingValues.ForChart(new ChartPresentation(GridLinesX: false, GridLinesY: true))["grid_lines"]);
    }

    [Fact]
    public void Matrix_values_include_the_effective_cell_size_and_color_scale()
    {
        var defaults = ViewerSettingValues.ForMatrix(new MatrixPresentation());
        Assert.Equal("32", defaults["cell_size"]);
        Assert.Equal("heat", defaults["color_scale"]);
        Assert.False(defaults.ContainsKey("visible_rows"));
        Assert.False(defaults.ContainsKey("width"));

        var changed = ViewerSettingValues.ForMatrix(new MatrixPresentation(
            ColorScale: "mono",
            VisibleRows: 6,
            CellPx: 20,
            WidthCells: 14));
        Assert.Equal("6", changed["visible_rows"]);
        Assert.Equal("20", changed["cell_size"]);
        Assert.Equal("14", changed["width"]);
        Assert.Equal("mono", changed["color_scale"]);
    }

    [Fact]
    public void Table_values_are_the_effective_presentation_defaults_and_overrides()
    {
        var defaults = ViewerSettingValues.ForTable(new TablePresentation());
        Assert.Equal("15", defaults["page_size"]);
        Assert.Equal("comfortable", defaults["density"]);
        Assert.Equal("true", defaults["column_filters"]);
        Assert.Equal("false", defaults["grouping"]);
        Assert.Equal("0", defaults["frozen_columns"]);
        Assert.Equal("content", defaults["column_size"]);
        Assert.Equal("left", defaults["align"]);

        var changed = ViewerSettingValues.ForTable(new TablePresentation(
            Density: TableDensity.Compact,
            ColumnFilters: false,
            AllowGrouping: true,
            FrozenColumns: 2,
            PageSize: 50,
            DefaultColumnSize: DashSpec.Modeling.Parse.Syntax.TableColumnSize.Header,
            DefaultAlign: DashSpec.Modeling.Parse.Syntax.TableColumnAlign.Right));
        Assert.Equal("50", changed["page_size"]);
        Assert.Equal("compact", changed["density"]);
        Assert.Equal("false", changed["column_filters"]);
        Assert.Equal("true", changed["grouping"]);
        Assert.Equal("2", changed["frozen_columns"]);
        Assert.Equal("header", changed["column_size"]);
        Assert.Equal("right", changed["align"]);
    }

    [Fact]
    public void Availability_keeps_hidden_settings_and_current_values_per_target()
    {
        var availability = new ViewerPropertyAvailability();
        var changed = 0;
        availability.Changed += () => changed++;

        availability.Set("bar", ["stacked"], ViewerSettingValues.ForChart(new ChartPresentation(Legend: "top")));

        Assert.False(availability.IsAvailable("bar", "stacked"));
        Assert.True(availability.IsAvailable("line", "stacked"));
        Assert.Equal("top", availability.CurrentValue("bar", "legend"));
        Assert.Null(availability.CurrentValue("line", "legend"));
        Assert.Equal(1, changed);

        availability.Set("bar", ["stacked"], ViewerSettingValues.ForChart(new ChartPresentation(Legend: "top")));
        Assert.Equal(1, changed);

        availability.Set("bar", [], ViewerSettingValues.ForChart(new ChartPresentation(Legend: "top")));
        Assert.True(availability.IsAvailable("bar", "stacked"));
        Assert.Equal(2, changed);
    }
}

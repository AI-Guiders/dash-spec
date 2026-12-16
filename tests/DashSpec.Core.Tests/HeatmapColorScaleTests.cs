using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

public sealed class HeatmapColorScaleTests
{
    [Fact]
    public void CellBackground_degenerate_range_uses_scale_not_flat_blue()
    {
        var color = HeatmapColorScale.CellBackground("heat", 1d, 1d, 1d);
        Assert.DoesNotContain("80%, 48%", color, StringComparison.Ordinal);
        Assert.StartsWith("hsl(", color, StringComparison.Ordinal);
    }

    [Fact]
    public void Heat_palette_uses_a_muted_high_end()
    {
        Assert.Equal("hsl(0, 67%, 52%)", HeatmapColorScale.CellBackground("heat", 1d, 0d, 1d));
    }

    [Fact]
    public void Mono_palette_uses_reduced_saturation()
    {
        Assert.Equal("hsl(210, 45%, 52%)", HeatmapColorScale.CellBackground("mono", 1d, 0d, 1d));
    }

    [Theory]
    [InlineData(0d, 0d, 0d)]
    [InlineData(5d, 5d, 5d)]
    public void CellBackground_degenerate_range_maps_single_value_to_scale_end(double value, double min, double max)
    {
        var atMin = HeatmapColorScale.CellBackground("heat", min, min, max);
        var atValue = HeatmapColorScale.CellBackground("heat", value, min, max);
        Assert.Equal(atMin, atValue);
    }
}

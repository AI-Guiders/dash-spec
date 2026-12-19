using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>dash/presentation/slot-fill-and-fixed-frame: the viewer's frame is "width x height" in cells, or fit.</summary>
public sealed class VizFrameTests
{
    [Fact]
    public void A_frame_is_width_and_height_in_cells()
    {
        var frame = VizFrame.From("25", " 15 ");

        Assert.Equal(new VizFrame(25, 15), frame);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("0", "0")]
    [InlineData("a", "b")]
    public void No_side_set_is_no_frame(string? w, string? h) => Assert.Null(VizFrame.From(w, h));

    [Fact]
    public void One_side_set_frames_only_that_side()
    {
        Assert.Equal(new VizFrame(25, null), VizFrame.From("25", "0"));
        Assert.DoesNotContain("height", VizFrame.Style(new VizFrame(25, null), 20));
    }
    [Fact]
    public void The_frame_style_fixes_the_size_and_scrolls_the_overflow()
    {
        var style = VizFrame.Style(new VizFrame(25, 15), cellPx: 20);

        Assert.Contains("width:500px", style);
        Assert.Contains("height:300px", style);
        Assert.Contains("overflow:auto", style);
        Assert.Contains("max-width:100%", style);
    }
}

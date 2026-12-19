using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>presentation/layout/slot-fill-and-fixed-frame: width is the same property as height, counted in categories for charts.</summary>
public sealed class ChartWidthTests
{
    [Fact]
    public void A_chart_width_in_categories_is_read()
    {
        var props = new Dictionary<string, string> { ["width"] = "12" };

        Assert.Equal(12, ChartPresentation.FromProperties(props).WidthCategories);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("wide")]
    public void A_width_that_is_not_a_positive_number_leaves_the_chart_as_it_is(string raw) =>
        Assert.Null(ChartPresentation.FromProperties(new Dictionary<string, string> { ["width"] = raw }).WidthCategories);
}

using DashSpec.Surface.Blazor.Services.Presentation;
using Xunit;

namespace DashSpec.Architecture.Tests;

public sealed class LegendSlotTests
{
    [Fact]
    public void Legend_item_click_hides_and_returns_the_series_in_session_state()
    {
        var state = new CardVizDisplayStateService();

        state.ToggleLegendItem("c", "first");
        Assert.Contains("first", state.GetHiddenLegendItems("c"));

        state.ToggleLegendItem("c", "first");
        Assert.DoesNotContain("first", state.GetHiddenLegendItems("c"));

        state.ToggleLegendItem("c", "second");
        state.ClearAll();
        Assert.Empty(state.GetHiddenLegendItems("c"));
    }
}

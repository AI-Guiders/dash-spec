using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

public class DeriveToolbarExpanderTests
{
    static readonly IReadOnlyDictionary<string, FilterDefinition> Index =
        new Dictionary<string, FilterDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            ["usage_date"] = FilterTestData.Create(FilterKind.Date, "usage_date", "-7d..today", "usage_date"),
            ["period_start"] = FilterTestData.Create(
                FilterKind.Date,
                "period_start",
                "today",
                "period_start",
                grainFilterName: "period_grain"),
            ["period_grain"] = FilterTestData.Create(
                FilterKind.Field,
                "period_grain",
                "day",
                "period_grain",
                widget: "combobox",
                singleSelect: true),
            ["user_name"] = FilterTestData.Create(FilterKind.Field, "user_name", null, "user_name", widget: "chips"),
        };

    [Fact]
    public void Expand_replaces_derived_target_with_source_and_grain()
    {
        var derive = new FilterDeriveDefinition("usage_date", "period_start", "period_grain", FilterDeriveScope.Page);
        var visible = DeriveToolbarExpander.Expand(
            ["usage_date", "user_name"],
            derive,
            Index);

        Assert.Equal(["period_grain", "period_start", "user_name"], visible);
    }

    [Fact]
    public void DeriveControls_lists_grain_then_source_and_skips_the_ones_that_are_not_filters()
    {
        var withGrain = new FilterDeriveDefinition("usage_date", "period_start", "period_grain", FilterDeriveScope.Page);
        Assert.Equal(["period_grain", "period_start"], DeriveToolbarExpander.DeriveControls(withGrain, Index));

        var withoutGrain = new FilterDeriveDefinition("usage_date", "period_start", null, FilterDeriveScope.Page);
        Assert.Equal(["period_start"], DeriveToolbarExpander.DeriveControls(withoutGrain, Index));

        var unknownGrain = new FilterDeriveDefinition("usage_date", "period_start", "no_such_grain", FilterDeriveScope.Page);
        Assert.Equal(["period_start"], DeriveToolbarExpander.DeriveControls(unknownGrain, Index));
    }
}


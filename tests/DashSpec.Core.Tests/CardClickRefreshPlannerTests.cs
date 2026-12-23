using Xunit;
using DashSpec.Execution.Runtime;

namespace DashSpec.Core.Tests;

public class CardClickRefreshPlannerTests
{
    [Fact]
    public void Plan_drill_table_from_cell_refreshes_interior_slots_only()
    {
        var effects = new CardClickEffect[]
        {
            CardClickEffect.NewDrillTableFromCell(
                new[]
                {
                    System.Tuple.Create("usage_date", "x"),
                    System.Tuple.Create("app_name", "y"),
                },
                new DashSpec.Modeling.Parse.Card.DrillTarget(
                    DashSpec.Modeling.Parse.Syntax.DotSyntax.NewIdent("drill"),
                    "drill",
                    Microsoft.FSharp.Core.FSharpOption<string>.None,
                    Microsoft.FSharp.Core.FSharpOption<string>.None)),
        };

        Assert.Equal(CardInteractionRefresh.CardInteriorSlots, CardClickRefreshPlanner.Plan(effects));
    }

    [Fact]
    public void Plan_session_set_filter_refreshes_report()
    {
        var effects = new CardClickEffect[]
        {
            CardClickEffect.NewSetFilterFromField("app_name", "y"),
        };

        Assert.Equal(CardInteractionRefresh.Report, CardClickRefreshPlanner.Plan(effects));
    }

    [Fact]
    public void Plan_card_local_set_filter_refreshes_card_only()
    {
        var effects = new CardClickEffect[]
        {
            CardClickEffect.NewSetFilterFromField("app_name", "y"),
        };
        var card = CardTestData.Create("programs", "Programs", default!, default!, LocalFilters: ["app_name"]);

        Assert.Equal(CardInteractionRefresh.CardLocal, CardClickRefreshPlanner.Plan(effects, card));
    }

    [Fact]
    public void Plan_mixed_session_and_card_local_sets_refreshes_report()
    {
        var effects = new CardClickEffect[]
        {
            CardClickEffect.NewSetFilterFromField("app_name", "y"),
            CardClickEffect.NewSetFilterFromField("usage_date", "x"),
        };
        var card = CardTestData.Create("programs", "Programs", default!, default!, LocalFilters: ["app_name"]);

        Assert.Equal(CardInteractionRefresh.Report, CardClickRefreshPlanner.Plan(effects, card));
    }

    [Fact]
    public void Plan_show_only_does_not_refresh()
    {
        var effects = new CardClickEffect[]
        {
            CardClickEffect.NewShowSelection(ShowPlacement.Below, ShowFormat.List, ShowSource.Tooltip, true, Microsoft.FSharp.Core.FSharpOption<string>.None),
        };

        Assert.Equal(CardInteractionRefresh.None, CardClickRefreshPlanner.Plan(effects));
    }
}

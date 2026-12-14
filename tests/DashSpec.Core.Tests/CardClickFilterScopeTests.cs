using DashSpec.Core.Interaction;
using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

public sealed class CardClickFilterScopeTests
{
    [Fact]
    public void Local_set_updates_card_state_without_changing_session_state()
    {
        var card = CardTestData.Create("programs", "Programs", default!, default!, LocalFilters: ["app_name"]);
        var filter = FilterTestData.Create(FilterKind.Field, "app_name", columnReference: "app_name");
        var filters = new FilterState();
        var localValues = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sessionWrites = 0;
        var context = new HeatmapCellContext(0, 0, "2026-01-01", "AutoCAD", null, null);
        var filterIndex = new Dictionary<string, FilterDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            [filter.Name] = filter,
        };

        var scope = HeatmapCellFilterResolver.ApplyToUi(
            CardClickEffect.NewSetFilterFromField("app_name", "y"),
            context,
            card,
            filterIndex,
            filters,
            (_, _, _) => { },
            (_, _) => sessionWrites++,
            (_, _, _) => { },
            (_, value) => localValues.Add(value));

        Assert.Equal(CardClickFilterScope.CardLocal, scope);
        Assert.Equal(0, sessionWrites);
        Assert.Equal(["AutoCAD"], localValues);
        Assert.Null(filters.GetField("app_name"));

        var queryFilters = CardQueryFilterState.Compose(
            filters,
            card,
            filterIndex,
            null,
            new Dictionary<string, FieldFilterValue>(StringComparer.OrdinalIgnoreCase)
            {
                [filter.Name] = new(localValues.ToList()),
            },
            null);
        Assert.Equal(["AutoCAD"], queryFilters.GetField("app_name")!.Value.Values);
    }

    [Fact]
    public void Session_set_updates_session_state_for_non_local_filter()
    {
        var card = CardTestData.Create("programs", "Programs", default!, default!);
        var filter = FilterTestData.Create(FilterKind.Field, "app_name", columnReference: "app_name");
        var filters = new FilterState();
        var sessionValues = new List<string>();
        var localWrites = 0;
        var context = new HeatmapCellContext(0, 0, "2026-01-01", "AutoCAD", null, null);
        var filterIndex = new Dictionary<string, FilterDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            [filter.Name] = filter,
        };

        var scope = HeatmapCellFilterResolver.ApplyToUi(
            CardClickEffect.NewSetFilterFromField("app_name", "y"),
            context,
            card,
            filterIndex,
            filters,
            (_, _, _) => { },
            (name, value) =>
            {
                sessionValues.Add(value);
                filters.SetField(name, [value]);
            },
            (_, _, _) => { },
            (_, _) => localWrites++);

        Assert.Equal(CardClickFilterScope.Session, scope);
        Assert.Equal(0, localWrites);
        Assert.Equal(["AutoCAD"], sessionValues);
        Assert.Equal(["AutoCAD"], filters.GetField("app_name")!.Value.Values);
    }
}

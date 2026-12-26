using System.Globalization;
using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>
/// presentation/filter/derive-from-source-grain: a derived date filter is resolved when read — the period
/// bounds of its source filter for the grain. A stored value counts only while the source has none, so a
/// card follows a change of the period or the grain at once. The rule is scoped: a page-scoped derive
/// (the default) resolves on its declaring page only; a report-scoped derive resolves on every page.
/// </summary>
public class FilterStateDeriveTests
{
    private const string PageId = "p";

    private static readonly FilterDeriveDefinition Derive = new("usage_date", "period_start", "period_grain", FilterDeriveScope.Page);

    private static FilterDeriveRules Rules(FilterDeriveDefinition derive, string pageId = PageId)
    {
        if (derive.Scope?.IsReport == true)
        {
            return new FilterDeriveRules(
                new Dictionary<string, IReadOnlyDictionary<string, FilterDeriveDefinition>>(StringComparer.OrdinalIgnoreCase),
                new Dictionary<string, FilterDeriveDefinition>(StringComparer.OrdinalIgnoreCase)
                {
                    [derive.TargetFilter] = derive,
                });
        }

        return new FilterDeriveRules(
            new Dictionary<string, IReadOnlyDictionary<string, FilterDeriveDefinition>>(StringComparer.OrdinalIgnoreCase)
            {
                [pageId] = new Dictionary<string, FilterDeriveDefinition>(StringComparer.OrdinalIgnoreCase)
                {
                    [derive.TargetFilter] = derive,
                },
            },
            new Dictionary<string, FilterDeriveDefinition>(StringComparer.OrdinalIgnoreCase));
    }

    private static FilterState StateWithSource(string grain, string readPageId = PageId)
    {
        var filters = new FilterState();
        filters.SetDerives(Rules(Derive, readPageId));
        filters.SetDate("period_start", new DateOnly(2026, 12, 22), new DateOnly(2026, 12, 22));
        filters.SetField("period_grain", [grain]);
        return filters;
    }

    [Theory]
    [InlineData("day", "2026-12-22", "2026-12-22")]
    [InlineData("month", "2026-12-01", "2026-12-31")]
    [InlineData("year", "2026-01-01", "2026-12-31")]
    public void GetDate_of_a_derived_filter_is_the_period_of_its_source_for_the_grain(string grain, string from, string to)
    {
        var range = StateWithSource(grain).GetDate("usage_date", PageId);

        Assert.NotNull(range);
        Assert.Equal(DateOnly.ParseExact(from, "yyyy-MM-dd", CultureInfo.InvariantCulture), range.Value.From);
        Assert.Equal(DateOnly.ParseExact(to, "yyyy-MM-dd", CultureInfo.InvariantCulture), range.Value.To);
    }

    [Fact]
    public void GetDate_of_a_derived_filter_follows_a_change_of_the_grain_at_once()
    {
        // The copy the surface wrote on page entry is that day; the scale changed to month on the page.
        var filters = StateWithSource("day");
        filters.SetDate("usage_date", new DateOnly(2026, 12, 22), new DateOnly(2026, 12, 22));
        Assert.Equal(new DateOnly(2026, 12, 22), filters.GetDate("usage_date", PageId)!.Value.To);

        filters.SetField("period_grain", ["month"]);

        var range = filters.GetDate("usage_date", PageId)!.Value;
        Assert.Equal(new DateOnly(2026, 12, 1), range.From);
        Assert.Equal(new DateOnly(2026, 12, 31), range.To);
    }

    [Fact]
    public void GetDate_of_a_derived_filter_follows_a_change_of_the_period_at_once()
    {
        var filters = StateWithSource("month");

        filters.SetDate("period_start", new DateOnly(2026, 11, 5), new DateOnly(2026, 11, 5));

        var range = filters.GetDate("usage_date", PageId)!.Value;
        Assert.Equal(new DateOnly(2026, 11, 1), range.From);
        Assert.Equal(new DateOnly(2026, 11, 30), range.To);
    }

    [Fact]
    public void GetDate_of_a_derived_filter_keeps_its_own_value_while_the_source_has_none()
    {
        var filters = new FilterState();
        filters.SetDerives(Rules(Derive));
        filters.SetDate("usage_date", new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 21));

        var range = filters.GetDate("usage_date", PageId)!.Value;

        Assert.Equal(new DateOnly(2026, 12, 15), range.From);
        Assert.Equal(new DateOnly(2026, 12, 21), range.To);
    }

    [Fact]
    public void GetDate_of_a_page_derive_does_not_apply_on_another_page()
    {
        // The derive of page p must not hijack the same filter on a page that never declared it —
        // the other page reads the stored value (scope page).
        var filters = StateWithSource("day");
        filters.SetDate("usage_date", new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 21));

        var range = filters.GetDate("usage_date", "another_page")!.Value;

        Assert.Equal(new DateOnly(2026, 12, 15), range.From);
        Assert.Equal(new DateOnly(2026, 12, 21), range.To);
    }

    [Fact]
    public void GetDate_of_a_report_derive_applies_on_every_page()
    {
        var filters = new FilterState();
        filters.SetDerives(Rules(new FilterDeriveDefinition("usage_date", "period_start", "period_grain", FilterDeriveScope.Report)));
        filters.SetDate("period_start", new DateOnly(2026, 12, 22), new DateOnly(2026, 12, 22));
        filters.SetField("period_grain", ["day"]);
        filters.SetDate("usage_date", new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 21));

        var range = filters.GetDate("usage_date", "any_page")!.Value;

        Assert.Equal(new DateOnly(2026, 12, 22), range.From);
        Assert.Equal(new DateOnly(2026, 12, 22), range.To);
    }

    [Fact]
    public void Clone_keeps_the_derive_rules()
    {
        var range = StateWithSource("month").Clone().GetDate("usage_date", PageId);

        Assert.Equal(new DateOnly(2026, 12, 1), range!.Value.From);
    }

    [Fact]
    public void CreateInitialFilters_gives_the_state_the_derive_rules_of_the_pages()
    {
        var document = DashSpecTestRowTypes.ParseDashboard("""
            module section t
                  import types from Fixtures.QueryRowTypes
                  connect
                    use flow fixture_flow
                  end connect
              report
              title = "R"
              defaults
                filter.usage_date.range = -7d..today
                filter.period_start.range = today..today
              end defaults
              filter usage_date
                bind date
                  column = usage_date
                end bind
                show
                  label = "Дата"
                end show
              end filter
              filter period_start
                bind date
                  column = period_start
                  grain_filter = period_grain
                end bind
                show
                  label = "Период"
                end show
              end filter
              filter period_grain
                bind field
                  column = period_grain
                end bind
                show
                  label = "Масштаб"
                end show
              end filter
              page p
              show flow
                usage_date -> [toolbar] chrome.page.p
              end show flow
              derive usage_date from period_start grain period_grain
              card c as "C"
              diagram number
                value = peak_concurrent_proxy
              end number
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              bind
                usage_date
              end bind
              end card
              end page
              end report
            end section
            """);

        var filters = DashboardBootstrap.CreateInitialFilters(document, new DateOnly(2026, 12, 22));
        filters.SetDate("period_start", new DateOnly(2026, 12, 22), new DateOnly(2026, 12, 22));
        filters.SetField("period_grain", ["month"]);

        Assert.Equal(new DateOnly(2026, 12, 1), filters.GetDate("usage_date", "p")!.Value.From);
    }
}

using DashSpec.Execution.Compilation;
using DashSpec.Execution.Parsing;
using DashSpec.Execution.Runtime;
using Xunit;
using ExecutionDashSpecParser = DashSpec.Execution.Parsing.DashSpecParser;
using DashSpec.Compiler.Contract;

namespace DashSpec.Core.Tests;

/// <summary>
/// A page toolbar that carries a derived date shows the date's grain and source controls in its place
/// (presentation/filter/derive-from-source-grain). A card of the page may bind the derived date and those
/// two controls; a filter that is nowhere on the page is still an error.
/// </summary>
public sealed class FilterPlacementAnalyzerTests
{
    static readonly string DemoDir = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory,
        "..", "..", "..", "..", "..",
        "samples", "demo"));

    public FilterPlacementAnalyzerTests() => ExecutionDashSpecParser.EnsureModuleParsersRegistered();

    [Fact]
    public void Card_may_bind_the_controls_of_a_derived_date_placed_on_the_page_toolbar()
    {
        var document = Compile("""
            usage_date -> [toolbar] chrome.page.p
            """, "usage_date, period_start, period_grain");

        Assert.Single(document.Cards);
        Assert.Equal(["usage_date", "period_start", "period_grain"], document.Cards[0].BoundFilters);
    }

    [Fact]
    public void Card_binding_a_filter_that_is_nowhere_on_the_page_is_an_error()
    {
        var error = Assert.Throws<DashSpec.Execution.Runtime.DashSpecParseException>(() =>
            Compile("""
                usage_date -> [toolbar] chrome.page.p
                """, "usage_date, user_name"));

        Assert.Contains("Card 'c': bound filter 'user_name' must be placed", error.Message);
    }

    [Fact]
    public void Controls_of_a_derived_date_count_as_placed_only_when_the_derived_date_is_on_the_toolbar()
    {
        // The toolbar carries the grain alone: the derived date is not placed, so binding it is an error.
        var error = Assert.Throws<DashSpec.Execution.Runtime.DashSpecParseException>(() =>
            Compile("""
                period_grain -> [toolbar] chrome.page.p
                """, "usage_date"));

        Assert.Contains("Card 'c': bound filter 'usage_date' must be placed", error.Message);
    }

    static DashboardDocument Compile(string toolbarFlow, string boundFilters)
    {
        var text = $"""
            module section placement_probe
            namespace Demo.Placement

            import diagrams from Demo.Diagrams
            import types from Demo.Types
            import flows from Demo.Flows as demo_report_flow
            import presentations from DashSpec.Std

            runtime
                manifest = "demo.toml"
            end runtime

            report
                title = "Placement Probe"
                defaults
                    filter.usage_date.range = -7d..today
                    filter.period_start.range = today..today
                end defaults
                filter usage_date
                    bind date
                        column = usage_date
                    end bind
                    show
                        label = "Date"
                    end show
                end filter
                filter period_start
                    bind date
                        column = period_start
                        grain_filter = period_grain
                    end bind
                    show
                        label = "Period"
                    end show
                end filter
                filter period_grain
                    bind field
                        column = period_grain
                        single = true
                    end bind
                    show
                        label = "Grain"
                    end show
                end filter
                filter user_name
                    bind field
                        column = user_name
                    end bind
                    show
                        label = "User"
                    end show
                end filter

                page p
                    title = "P"
                    show flow
                        {toolbarFlow}
                    end show flow
                    derive usage_date from period_start grain period_grain

                    card c as "C"
                        data flow
                            daily_peak_tz [rows] -> [rows] __diagram__
                        end data flow
                        diagram demo_peak_kpi
                            bind
                                {boundFilters}
                            end bind
                    end card
                end page
            end report
            end section
            """;

        return new ReportCompiler()
            .Compile(text, DemoDir, DashSpecParseOptions.Default)
            .Document;
    }
}

using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>
/// language/block-grammar/diagram-block-from-tree: an unknown property of a diagram block is read as a scalar, so a
/// dotted format (`x_format = date.short` of a line) keeps its dots. `date . short` is not a format: a date formatted
/// with it came out as `14aAe . 012orA` on the axis.
/// </summary>
public sealed class ChartAxisFormatFromSpecTests
{
    [Fact]
    public void Line_axis_dates_use_the_dotted_format_written_in_the_block()
    {
        var document = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard axis_format_test
              import types from Fixtures.QueryRowTypes
              connect
                use flow fixture_flow
              end connect
              report
                title = "T"
                card peak
                  title = "Peak"
                  diagram line
                    x = usage_date
                    x_format = date.short
                    y = peak_concurrent_proxy
                    scale_y = integer
                    series = user_sam
                  end line
                  data flow { fixture_src [rows] -> [rows] __diagram__ }
                end card
              end report
            end dashboard
            """);

        var diagram = document.Cards.Single().Diagram;
        Assert.Equal("date.short", diagram.Properties["x_format"]);

        var rows = TypedRowBatchTestKit.FromDictionaries(
        [
            new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase) { ["usage_date"] = new DateOnly(2026, 12, 14), ["user_sam"] = "a", ["peak_concurrent_proxy"] = 3d },
            new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase) { ["usage_date"] = new DateOnly(2026, 12, 15), ["user_sam"] = "a", ["peak_concurrent_proxy"] = 5d },
        ]);

        var chart = ChartDataBuilder.BuildChart(rows, diagram, null, document.Cards.Single(), null);

        Assert.Equal(["14.12", "15.12"], chart.Labels);
    }
}

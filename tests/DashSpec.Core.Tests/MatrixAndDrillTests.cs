using DashSpec.Execution.Runtime;
using Xunit;

using DashSpec.Compiler.Contract;

namespace DashSpec.Core.Tests;

public sealed class MatrixRenderLimitsTests
{
    [Theory]
    [InlineData(50, 50, false)]
    [InlineData(80, 30, false)]
    [InlineData(100, 30, true)]
    [InlineData(100, 100, true)]
    [InlineData(90, 90, true)]
    public void IsOversized(int x, int y, bool expected) =>
        Assert.Equal(expected, MatrixRenderLimits.IsOversized(x, y));

    [Fact]
    public void Axis_limit_is_distinct_from_cell_product()
    {
        var limits = MatrixRenderLimitsDefinition.Default;

        // Oversize verdict comes from the axis limit alone; the cell product stays within the cells limit.
        Assert.True(limits.IsOversized(120, 16));
        Assert.True(120 * 16 <= limits.EffectiveMaxCells);
        Assert.True(120 > limits.EffectiveMaxAxisLabels);
    }
}

public sealed class DrillDownPhraseTests
{
    [Fact]
    public void Parse_phrase_drill_to_section()
    {
        var options = new DashSpecParseOptions
        {
            PhraseTemplates =
            [
                new DashSpec.Abstractions.Plugins.PhraseTemplateDescriptor(
                    "on_click_default",
                    "drill_down",
                    DashSpec.Abstractions.Plugins.PhraseScopes.OnClick,
                    "drill to {section} with {target} from {from}",
                    [
                        new("section", DashSpec.Abstractions.Plugins.PhraseSlotKind.Ident),
                        new("target", DashSpec.Abstractions.Plugins.PhraseSlotKind.Ident),
                        new("from", DashSpec.Abstractions.Plugins.PhraseSlotKind.Ident),
                    ]),
            ],
        };

        var doc = DashSpecTestRowTypes.ParseDashboard("""
            module section t
              import types from Fixtures.QueryRowTypes
              import flows from Fixtures.Flow as fixture_flow
              connect
              use flow fixture_flow
              end connect
              report
              title = "T"
              card c as "C"
              on click
              invoke drill_down(section = detail, target = user_name, from = y)
              end click
              diagram heatmap
              x = a
              y = value
              value = c
              end heatmap
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end section
            """, specDirectory: null, options);

        var effect = doc.Cards[0].ClickBehaviour!.Value.Effects[0];
        var fields = CardClickEffectTestData.Fields(effect);
        Assert.Equal("InvokeHandler", CardClickEffectTestData.CaseName(effect));
        Assert.Equal("drill_down", fields[0]!);
        var args = (IReadOnlyDictionary<string, string>)fields[1]!;
        Assert.Equal("detail", args["section"]);
        Assert.Equal("user_name", args["target"]);
        Assert.Equal("y", args["from"]);
    }
}

using DashSpec.Execution.Parsing;
using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

public sealed class EffectivePresentationTests
{
    private static CardDefinition Card() =>
        DashSpecTestRowTypes.ParseDashboard("""
            module dashboard t
                  import types from Fixtures.QueryRowTypes
              configuration
              diagramlibrary = "lib.toml"
              end configuration
              report
              title = "T"
              card c as "C"
              presentation
              use = line_base
              legend = right
              stacked = true
              end presentation
              diagram line
              x = usage_date
              y = value
              end line
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              end report
            end dashboard
            """).Cards[0];

    private static SpecLibrary Library() => SpecLibraryLoader.Parse(
    [
        "[presentation.line_base]",
        "legend = \"bottom\"",
        "height = \"320\"",
    ]);

    [Fact]
    public void Resolve_names_each_property_value_and_its_layer()
    {
        var effective = PresentationResolver.Resolve(Card(), Library());

        Assert.Equal(new EffectivePresentationValue("right", PresentationSource.Card), effective.Get("legend"));
        Assert.Equal(new EffectivePresentationValue("320", PresentationSource.NamedPreset), effective.Get("height"));
        Assert.Null(effective.Get("width"));
    }

    [Fact]
    public void Resolve_viewer_layers_over_card_and_keeps_kind_over_family()
    {
        var effective = PresentationResolver.Resolve(
            Card(),
            Library(),
            new Dictionary<string, string> { ["legend"] = "left", ["height"] = "300" },
            new Dictionary<string, string> { ["legend"] = "top" });

        Assert.Equal(new EffectivePresentationValue("top", PresentationSource.ViewerKind), effective.Get("legend"));
        Assert.Equal(new EffectivePresentationValue("300", PresentationSource.ViewerFamily), effective.Get("height"));
        Assert.Equal(new EffectivePresentationValue("true", PresentationSource.Card), effective.Get("stacked"));
    }
}

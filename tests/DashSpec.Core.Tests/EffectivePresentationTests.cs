using DashSpec.Execution.Parsing;
using DashSpec.Execution.Runtime;
using Microsoft.FSharp.Core;
using Xunit;

namespace DashSpec.Core.Tests;

public sealed class EffectivePresentationTests
{
    private static CardDefinition Card() =>
        CardTestData.Create(
            "c",
            "C",
            new DiagramDefinition("line", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase), null),
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "dbo.t"),
            BoundFilters: [],
            LocalFilters: [],
            Presentation: new PresentationBlock(
                FSharpOption<string>.Some("line_base"),
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["legend"] = "right",
                    ["stacked"] = "true",
                }));

    private static SpecLibrary Library() => SpecLibraryLoader.Parse(
    [
        "[presentation.line_base]",
        "legend = \"bottom\"",
        "height = \"320\"",
    ]);

    [Fact]
    public void Resolve_names_each_property_value_and_its_author_layer()
    {
        var effective = PresentationResolver.Resolve(Card(), Library());

        Assert.Equal(new EffectivePresentationValue("right", PresentationSource.Author), effective.Get("legend"));
        Assert.Equal(new EffectivePresentationValue("320", PresentationSource.Author), effective.Get("height"));
        Assert.Equal(new EffectivePresentationValue("true", PresentationSource.Author), effective.Get("stacked"));
        Assert.Null(effective.Get("width"));
    }

    [Fact]
    public void Resolve_viewer_layers_over_author_and_keeps_kind_over_family()
    {
        var effective = PresentationResolver.Resolve(
            Card(),
            Library(),
            new Dictionary<string, string> { ["legend"] = "left", ["height"] = "300" },
            new Dictionary<string, string> { ["legend"] = "top" });

        Assert.Equal(new EffectivePresentationValue("top", PresentationSource.ViewerKind), effective.Get("legend"));
        Assert.Equal(new EffectivePresentationValue("300", PresentationSource.ViewerFamily), effective.Get("height"));
        Assert.Equal(new EffectivePresentationValue("true", PresentationSource.Author), effective.Get("stacked"));
    }
}

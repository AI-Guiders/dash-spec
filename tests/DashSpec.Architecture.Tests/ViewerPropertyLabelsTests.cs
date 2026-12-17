using DashSpec.Abstractions.Viewer;
using DashSpec.Composition.Plugins.Builtins;
using DashSpec.Composition.Plugins;
using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Architecture.Tests;

/// <summary>Labels of viewer properties live in module texts under the diagram's own name (no second vocabulary).</summary>
public sealed class ViewerPropertyLabelsTests
{
    private static IReadOnlyList<ViewerPropertyDeclaration> CoreDeclarations()
    {
        var registry = new DashSpecContributorRegistry();
        registry.RegisterPlugin(new ViewerPresentationBuiltinPlugin());
        return registry.ViewerProperties;
    }

    [Fact]
    public void Label_is_found_under_the_diagram_kind_and_property()
    {
        Assert.Equal("Число видимых строк", ViewerPropertyLabels.Label("heatmap", "visible_rows", "ru-RU"));
        Assert.Equal("Visible rows", ViewerPropertyLabels.Label("heatmap", "visible_rows", "en-US"));
    }

    [Fact]
    public void Missing_label_is_reported_as_missing_not_invented()
    {
        Assert.Null(ViewerPropertyLabels.TryLabel("heatmap", "no_such_property", "ru-RU"));
    }

    [Fact]
    public void Every_core_property_has_a_label_in_both_languages_for_each_diagram_it_applies_to()
    {
        foreach (var declaration in CoreDeclarations())
        {
            Assert.NotEmpty(declaration.AppliesTo);
            foreach (var target in declaration.AppliesTo)
            {
                foreach (var language in new[] { "ru-RU", "en-US" })
                {
                    Assert.True(
                        ViewerPropertyLabels.TryLabel(target, declaration.Name, language) is not null,
                        $"no label for {target}.{declaration.Name} ({language})");
                }
            }
        }
    }

    [Fact]
    public void A_declaration_applies_to_a_card_by_kind_or_by_family()
    {
        var stacked = ViewerPropertyDeclaration.Flag("stacked").WithAppliesTo("chart");
        var rows = ViewerPropertyDeclaration.Integer("visible_rows", 1, 500).WithAppliesTo("heatmap", "gantt");

        Assert.True(stacked.AppliesToDiagram("bar", "chart"));
        Assert.False(stacked.AppliesToDiagram("heatmap", "matrix"));
        Assert.True(rows.AppliesToDiagram("heatmap", "matrix"));
        Assert.False(rows.AppliesToDiagram("table", "table"));
    }

    [Fact]
    public void Properties_offered_for_a_card_are_only_the_ones_it_has()
    {
        var names = ViewerPropertyLabels.ForDiagram(CoreDeclarations(), "table", "table")
            .Select(d => d.Name).Order(StringComparer.Ordinal).ToArray();

        Assert.Contains("page_size", names);
        Assert.Contains("density", names);
        Assert.DoesNotContain("visible_rows", names);
        Assert.DoesNotContain("stacked", names);
    }
}

using DashSpec.Abstractions.Plugins;
using DashSpec.Composition.Plugins;
using DashSpec.Composition.Plugins.Builtins;
using Xunit;

namespace DashSpec.Architecture.Tests;

/// <summary>The core is the provider of the engine's own presentation properties for the viewer layer.</summary>
public sealed class CoreViewerPropertiesTests
{
    private static DashSpecContributorRegistry Registry()
    {
        var registry = new DashSpecContributorRegistry();
        registry.RegisterPlugin(new ViewerPresentationBuiltinPlugin());
        return registry;
    }

    [Fact]
    public void Core_declares_visible_rows_with_a_positive_integer_range()
    {
        var declaration = Registry().ViewerProperties.Single(p => p.Name == "visible_rows");

        Assert.True(declaration.Accepts("25"));
        Assert.False(declaration.Accepts("0"));
        Assert.False(declaration.Accepts("many"));
        Assert.Equal("viewer_presentation", Registry().ViewerPropertyProviders["visible_rows"]);
    }

    [Fact]
    public void Every_core_declaration_is_a_known_presentation_property()
    {
        var known = DashSpec.Modeling.Parse.PropertySchemas.presentation()
            .Select(spec => spec.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var declaration in Registry().ViewerProperties)
        {
            if (declaration.AppliesToDiagram(
                    DashSpec.Abstractions.Viewer.ViewerAppTargets.Target,
                    DashSpec.Abstractions.Viewer.ViewerAppTargets.Family))
            {
                // Surface-wide viewer settings (tile density) are not card presentation properties.
                continue;
            }

            Assert.Contains(declaration.Name, known);
        }
    }

    [Fact]
    public void No_declaration_is_about_data()
    {
        var forbidden = new[] { "max_rows", "bind", "filter", "datasource", "query", "limit" };

        Assert.DoesNotContain(
            Registry().ViewerProperties,
            p => forbidden.Contains(p.Name, StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void Plugin_is_a_core_tier_builtin()
    {
        Assert.Equal(PluginTier.Core, new ViewerPresentationBuiltinPlugin().Tier);
    }
}

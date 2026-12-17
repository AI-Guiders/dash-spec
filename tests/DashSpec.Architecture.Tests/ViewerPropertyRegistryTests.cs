using DashSpec.Abstractions.Plugins;
using DashSpec.Abstractions.Viewer;
using DashSpec.Composition.Plugins;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DashSpec.Architecture.Tests;

/// <summary>dash/presentation/viewer-local-overrides: the core collects provider declarations, owns none.</summary>
public sealed class ViewerPropertyRegistryTests
{
    [Fact]
    public void Declarations_from_every_plugin_are_collected()
    {
        var registry = new DashSpecContributorRegistry();
        registry.RegisterPlugin(new Provider("provider_a", ViewerPropertyDeclaration.Integer("visible_rows", 1, 200)));
        registry.RegisterPlugin(new Provider("provider_b", ViewerPropertyDeclaration.Flag("grid_lines")));

        Assert.Equal(
            ["grid_lines", "visible_rows"],
            registry.ViewerProperties.Select(p => p.Name).Order(StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void A_registry_without_providers_declares_nothing()
    {
        Assert.Empty(new DashSpecContributorRegistry().ViewerProperties);
    }

    [Fact]
    public void Property_names_are_unique_without_regard_to_case()
    {
        var registry = new DashSpecContributorRegistry();
        registry.RegisterPlugin(new Provider("provider_a", ViewerPropertyDeclaration.Flag("grid_lines")));

        var exception = Assert.Throws<InvalidOperationException>(
            () => registry.RegisterPlugin(new Provider("provider_b", ViewerPropertyDeclaration.Flag("GRID_LINES"))));

        Assert.Contains("grid_lines", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Declaration_is_attributed_to_the_plugin_that_made_it()
    {
        var registry = new DashSpecContributorRegistry();
        registry.RegisterPlugin(new Provider("provider_a", ViewerPropertyDeclaration.Flag("grid_lines")));

        Assert.Equal("provider_a", registry.ViewerPropertyProviders["grid_lines"]);
    }

    private sealed class Provider(string id, ViewerPropertyDeclaration declaration) : IDashSpecPlugin
    {
        public string Id => id;

        public string DisplayName => id;

        public PluginTier Tier => PluginTier.Extended;

        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
        }

        public void RegisterContributors(IDashSpecContributorRegistry registry) =>
            registry.AddViewerProperty(Id, declaration);
    }
}

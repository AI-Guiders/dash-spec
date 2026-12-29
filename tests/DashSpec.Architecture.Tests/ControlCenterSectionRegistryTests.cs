using DashSpec.Abstractions.Plugins;
using DashSpec.Composition.Plugins;
using DashSpec.Host.Plugins;
using DashSpec.Plugin.Git;
using DashSpec.Plugin.Links;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DashSpec.Architecture.Tests;

public sealed class ControlCenterSectionRegistryTests
{
    [Fact]
    public void Host_and_plugins_contribute_sections_to_the_same_registry()
    {
        var registry = new DashSpecContributorRegistry();
        registry.RegisterPlugin(new HostControlCenterPlugin());
        registry.RegisterPlugin(new GitCatalogPlugin());
        registry.RegisterPlugin(new LinksPlugin());
        registry.RegisterPlugin(new PluginSectionContributor());

        Assert.Equal(8, registry.ControlCenterSections.Count);
        Assert.Equal("access", registry.ControlCenterSections[0].Id);
        Assert.Equal("dashspec_host_control_center", registry.ControlCenterSections.Single(section => section.Id == "export").PluginId);
        Assert.Equal("dashspec_git", registry.ControlCenterSections.Single(section => section.Id == "catalog").PluginId);
        Assert.Equal("dashspec_git", registry.ControlCenterSections.Single(section => section.Id == "sync").PluginId);
        Assert.Equal("dashspec_links", registry.ControlCenterSections.Single(section => section.Id == "links").PluginId);
        Assert.Contains(registry.ControlCenterSections, section => section.Id == "plugin-tools");
    }

    [Fact]
    public void Section_ids_are_unique_without_regard_to_case()
    {
        var registry = new DashSpecContributorRegistry();
        registry.RegisterPlugin(new HostControlCenterPlugin());

        var exception = Assert.Throws<InvalidOperationException>(
            () => registry.RegisterPlugin(new PluginSectionContributor("test_duplicate", "ACCESS")));

        Assert.Contains("Duplicate Control Center section id", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Admin_routes_are_owned_by_the_admin_plugin()
    {
        var repoRoot = RepositoryRootLocator.Find();
        var pluginPage = Path.Combine(
            repoRoot,
            "plugins",
            "DashSpec.Plugin.Admin",
            "Components",
            "Pages",
            "Admin.razor");
        var formerHostPage = Path.Combine(
            repoRoot,
            "src",
            "DashSpec.Host",
            "Components",
            "Pages",
            "Admin.razor");

        Assert.True(File.Exists(pluginPage), $"not found: {pluginPage}");
        Assert.False(File.Exists(formerHostPage), $"Host must not own the Control Center route: {formerHostPage}");

        var text = File.ReadAllText(pluginPage);
        Assert.Contains("@page \"/admin\"", text, StringComparison.Ordinal);
        Assert.Contains("@page \"/admin/{SectionId}\"", text, StringComparison.Ordinal);
        Assert.Contains("@page \"/admin/{SectionId}/{PageId}\"", text, StringComparison.Ordinal);
    }

    private sealed class PluginSectionContributor(string id = "test_settings", string sectionId = "plugin-tools") : IDashSpecPlugin
    {
        public string Id => id;

        public string DisplayName => "Test settings";

        public PluginTier Tier => PluginTier.Extended;

        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
        }

        public void RegisterContributors(IDashSpecContributorRegistry registry) =>
            registry.AddControlCenterSection(new ControlCenterSectionDescriptor(
                Id,
                sectionId,
                "Plugin tools",
                "Plugin-contributed settings",
                typeof(ComponentBase)));
    }
}

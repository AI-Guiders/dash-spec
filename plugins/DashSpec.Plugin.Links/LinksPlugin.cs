using DashSpec.Abstractions.Plugins;
using DashSpec.Abstractions.Viewer;
using DashSpec.Plugin.Links.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DashSpec.Plugin.Links;

/// <summary>Renders external links contributed by the active host module.</summary>
public sealed class LinksPlugin : IDashSpecPlugin
{
    public string Id => "dashspec_links";

    public string DisplayName => "Host links";

    public PluginTier Tier => PluginTier.Product;

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void RegisterContributors(IDashSpecContributorRegistry registry) =>
        registry.AddControlCenterSection(new ControlCenterSectionDescriptor(
            Id,
            "links",
            "Links",
            "External URLs from the active host module (read-only)",
            typeof(LinksControlCenterSection)));
}

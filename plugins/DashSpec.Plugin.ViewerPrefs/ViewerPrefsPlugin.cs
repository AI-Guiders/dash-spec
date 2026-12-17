using DashSpec.Abstractions.Plugins;
using DashSpec.Plugin.ViewerPrefs.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DashSpec.Plugin.ViewerPrefs;

/// <summary>
/// The viewer's "My view" settings section (dash/presentation/viewer-local-overrides): lists the
/// overrides the viewer saved and resets them. Without the plugin the layer still applies; there is
/// just no screen to review or reset it.
/// </summary>
public sealed class ViewerPrefsPlugin : IDashSpecPlugin
{
    public string Id => "dashspec_viewer_prefs";

    public string DisplayName => "My view";

    public PluginTier Tier => PluginTier.Product;

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void RegisterContributors(IDashSpecContributorRegistry registry) =>
        registry.AddControlCenterSection(new ControlCenterSectionDescriptor(
            Id,
            "my-view",
            "My view",
            "How diagrams look to you, by diagram type (stored in this browser only)",
            typeof(ViewerPrefsSection)));
}
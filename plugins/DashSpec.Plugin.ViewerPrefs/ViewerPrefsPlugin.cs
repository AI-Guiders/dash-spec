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

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddScoped<ViewerPrefsPanelState>();

    public void RegisterContributors(IDashSpecContributorRegistry registry)
    {
        registry.AddCardChrome(new CardChromeContributorDescriptor(Id, "my_view", CardChromeRenderKind.Buttons));
        registry.RegisterCardChromeComponent(Id, typeof(ViewerPrefsCardChrome));
        registry.AddControlCenterSection(new ControlCenterSectionDescriptor(
            Id,
            "my-view",
            "My view",
            "Your saved display settings for cards (stored in this browser only)",
            typeof(ViewerPrefsSection)));
    }
}
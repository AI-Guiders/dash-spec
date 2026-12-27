using DashSpec.Abstractions.Plugins;
using DashSpec.Abstractions.Viz;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DashSpec.Stack.Radzen;

/// <summary>
/// The Radzen render stack as a plugin (presentation/render-stack/stack-as-plugin-family): the spine of the
/// Radzen visual-language family. Registers the <see cref="IRenderStack"/> — chrome, controls, theme and
/// assets of the stack. Renderers (viz_radzen, viz_echarts, …) are separate plugins of the viz family and are
/// not owned here.
/// </summary>
public sealed class RadzenStackPlugin : IDashSpecPlugin
{
    public string Id => "radzen";

    public string DisplayName => "Radzen render stack";

    public PluginTier Tier => PluginTier.Core;

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        // Ensure DashSpec.Plugin.Viz.Radzen is loaded so plugin discovery registers its renderer.
        _ = typeof(DashSpec.Plugin.Viz.RadzenUI.Plugins.RadzenVizDashSpecPlugin).Assembly;
        services.AddSingleton<IRenderStack, RadzenRenderStack>();
    }

    public void RegisterContributors(IDashSpecContributorRegistry registry)
    {
        // The stack's viewer section: the theme dictionary and the viewer's choice live with the stack
        // (presentation/render-stack/effective-theme) — like the Input plugin's «My view».
        registry.AddControlCenterSection(new ControlCenterSectionDescriptor(
            Id,
            "theme",
            "Theme",
            "How the interface looks for you (stored in this browser only)",
            typeof(Components.RadzenThemeSection)));
    }
}

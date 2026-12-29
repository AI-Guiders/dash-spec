using DashSpec.Abstractions.Plugins;
using DashSpec.Abstractions.Viewer;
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
        // The stack's theme is a surface-wide viewer property (presentation/render-stack/effective-theme): its options
        // are the stack's own dictionary; «My view» shows the control with the stack's ChoiceInputComponent.
        registry.AddViewerProperty(
            Id,
            ViewerPropertyDeclaration.Choice("theme", [.. RadzenColorSchemes.All.Select(theme => theme.Token)])
                .WithAppliesTo(ViewerAppTargets.Target));

        // How the viewer navigates a report's sections is theirs to choose (presentation/render-stack/sidebar-menu):
        // the stack owns both roles — SidebarComponent and SectionBarComponent — so the choice is a viewer property.
        registry.AddViewerProperty(
            Id,
            ViewerPropertyDeclaration.Choice(
                    ViewerSectionNavigation.Property,
                    ViewerSectionNavigation.Sidebar,
                    ViewerSectionNavigation.Bar)
                .WithAppliesTo(ViewerAppTargets.Target));
    }
}

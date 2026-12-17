using DashSpec.Abstractions.Plugins;
using DashSpec.Abstractions.Viewer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DashSpec.Composition.Plugins.Builtins;

/// <summary>
/// The core's presentation properties offered to the viewer layer (dash/presentation/viewer-local-overrides).
/// Provider of the engine's own knobs; viz plugins declare theirs. Value rules mirror what the
/// resolvers accept (positive integers, <c>compact</c> density, boolean flags).
/// </summary>
public sealed class ViewerPresentationBuiltinPlugin : IDashSpecPlugin
{
    public string Id => "viewer_presentation";

    public string DisplayName => "Viewer presentation properties";

    public PluginTier Tier => PluginTier.Core;

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void RegisterContributors(IDashSpecContributorRegistry registry)
    {
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Integer("visible_rows", 1, 500).WithAppliesTo("heatmap", "gantt"));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Integer("height", 50, 4000).WithAppliesTo("chart", "heatmap", "gantt", "table"));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Integer("max_height", 50, 4000).WithAppliesTo("table"));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Integer("page_size", 1, 1000).WithAppliesTo("table"));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Choice("density", "comfortable", "compact").WithAppliesTo("table"));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Flag("stacked").WithAppliesTo("chart"));    }
}

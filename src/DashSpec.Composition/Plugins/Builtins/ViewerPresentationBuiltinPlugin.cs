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
        string[] cartesian = ["bar", "line", "area", "scatter", "histogram"];

        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Integer("visible_rows", 1, 500).WithAppliesTo("heatmap"));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Integer("height", 50, 4000).WithAppliesTo("chart", "heatmap", "table"));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Integer("cell_size", 20, 48).WithAppliesTo("heatmap"));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Integer("frame_width", 0, 200).WithAppliesTo("chart", "heatmap"));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Integer("frame_height", 0, 200).WithAppliesTo("chart", "heatmap"));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Choice("color_scale", "heat", "mono").WithAppliesTo("heatmap"));

        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Flag("stacked").WithAppliesTo("bar", "area", "line"));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Choice("orientation", "vertical", "horizontal").WithAppliesTo("bar", "histogram"));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Choice("legend", "hidden", "top", "bottom", "left", "right").WithAppliesTo("chart"));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Choice("grid_lines", "both", "x", "y", "none").WithAppliesTo(cartesian));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Flag("markers").WithAppliesTo("line", "scatter"));

        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Integer("max_height", 50, 4000).WithAppliesTo("table"));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Integer("page_size", 1, 1000).WithAppliesTo("table"));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Choice("density", "comfortable", "compact").WithAppliesTo("table"));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Flag("column_filters").WithAppliesTo("table"));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Flag("grouping").WithAppliesTo("table"));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Integer("frozen_columns", 0, 8).WithAppliesTo("table"));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Choice("column_size", "content", "header", "cells", "fill").WithAppliesTo("table"));
        registry.AddViewerProperty(Id, ViewerPropertyDeclaration.Choice("align", "left", "center", "right", "justify").WithAppliesTo("table"));
    }
}

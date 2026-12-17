using DashSpec.Abstractions.Viz;

namespace DashSpec.Plugin.Viz.Builtins.Plugins;

public sealed class MatrixCanvasVizBackend : IVizPlugin
{
    public string Id => VizPluginIds.MatrixCanvas;
}
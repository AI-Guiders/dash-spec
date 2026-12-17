using DashSpec.Abstractions.Plugins;

namespace DashSpec.Plugin.Viz.Builtins.Plugins;

public static class VizBuiltinsPluginCatalog
{
    public static IReadOnlyList<IDashSpecPlugin> CreateAll() =>
    [
        new MatrixCanvasVizDashSpecPlugin(),
    ];
}
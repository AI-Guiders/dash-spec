using DashSpec.Abstractions.Viz;
using DashSpec.Composition.Plugins;
using Xunit;

namespace DashSpec.Architecture.Tests;

/// <summary>
/// presentation/card-click/sourced-clicks: a renderer plugin declares the click sources its component emits, and the
/// registry hands them to the parser. The parser rejects a source word nobody declares — but only when something is
/// declared: an empty set skips the check, and a misspelt source passes without a word.
/// </summary>
public sealed class ClickSourceDeclarationsTests
{
    private static DashSpecContributorRegistry RegistryWithRendererPlugins()
    {
        var registry = new DashSpecContributorRegistry();
        registry.RegisterPlugin(new DashSpec.Plugin.Viz.EChartsUI.Plugins.EChartsVizDashSpecPlugin());
        registry.RegisterPlugin(new DashSpec.Plugin.Viz.RadzenUI.Plugins.RadzenVizDashSpecPlugin());
        return registry;
    }

    [Fact]
    public void Each_renderer_plugin_declares_the_click_sources_its_component_emits()
    {
        var registry = RegistryWithRendererPlugins();

        Assert.Equal(
            new[] { MatrixClickSources.CategoryItem, MatrixClickSources.Cell, ChartClickSources.Point, TableClickSources.Row },
            registry.ClickSources.Keys.OrderBy(source => source, StringComparer.OrdinalIgnoreCase));
        Assert.Equal("viz_echarts", registry.ClickSources[MatrixClickSources.Cell].PluginId);
        Assert.Equal("viz_echarts", registry.ClickSources[MatrixClickSources.CategoryItem].PluginId);
        Assert.Equal("viz_radzen", registry.ClickSources[TableClickSources.Row].PluginId);
        Assert.Equal("viz_radzen", registry.ClickSources[ChartClickSources.Point].PluginId);
    }

    [Fact]
    public void The_parser_options_carry_every_declared_click_source()
    {
        var options = new DashSpecParseOptionsProvider(RegistryWithRendererPlugins()).CreateOptions();

        Assert.Equal(
            new[] { MatrixClickSources.CategoryItem, MatrixClickSources.Cell, ChartClickSources.Point, TableClickSources.Row },
            options.KnownClickSources.OrderBy(source => source, StringComparer.OrdinalIgnoreCase));
    }
}

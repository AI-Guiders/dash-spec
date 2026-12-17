using DashSpec.Abstractions.Plugins;
using DashSpec.Plugin.Viz.Builtins.Components.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DashSpec.Plugin.Viz.Builtins.Plugins;

/// <summary>The component that hosts a diagram inside a card slot: it looks the renderer up by id and mounts it. Renderers plug into it; they do not each bring their own.</summary>
public sealed class VizHostDashSpecPlugin : IDashSpecPlugin
{
    public string Id => "viz_host";

    public string DisplayName => "Diagram host";

    public PluginTier Tier => PluginTier.Core;

    public Type? HeadComponent => typeof(VizBuiltinsHead);

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void RegisterContributors(IDashSpecContributorRegistry registry) =>
        registry.RegisterPluginComponent(DashSpecPluginComponents.CardDiagram, typeof(CardVizHost));
}
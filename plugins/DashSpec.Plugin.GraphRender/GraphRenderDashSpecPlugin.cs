#nullable enable

using AIGuiders.Platform.Execution.Graphs.Mermaid;
using DashSpec.Abstractions.Plugins;
using DashSpec.Plugin.GraphRender.Endpoints;
using DashSpec.Plugin.GraphRender.Services;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DashSpec.Plugin.GraphRender;

/// <summary>
/// Vertical slice plugin (<c>id = "graph_render"</c>) that projects DashSpec <c>FlowGraph</c>
/// and <c>WiringGraph</c> models to Mermaid ELK diagrams and renders them to SVG/PNG via
/// <see cref="IMermaidGraphRenderer"/> (mmdc CLI with zero-IO built-in SVG fallback).
/// </summary>
public sealed class GraphRenderDashSpecPlugin : IDashSpecPlugin, IDashSpecEndpointContributor
{
    public const string PluginId = "graph_render";

    public string Id => PluginId;

    public string DisplayName => "Graph Render (Mermaid ELK / mmdc / SVG)";

    public PluginTier Tier => PluginTier.Extended;

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IMermaidGraphRenderer, MermaidCliRenderer>();
        services.AddSingleton<DashSpecGraphRenderService>();
    }

    public void RegisterContributors(IDashSpecContributorRegistry registry)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints) =>
        endpoints.MapDashSpecGraphRenderEndpoints();
}

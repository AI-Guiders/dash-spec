using DashSpec.Abstractions.Viz;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DashSpec.Abstractions.Plugins;

/// <summary>
/// Viz plugin contract base (plugins/composition/dsc-cli-composition-root): kernel ABI without a UI stack — registers the
/// renderer descriptor, card viz component, optional toolbar and the click sources the component emits. Card chrome (the diagram
/// host inside a card) is surface-owned, never a plugin concern: plugins are vertical.
/// </summary>
public abstract class VizDashSpecPluginBase : IDashSpecPlugin
{
    public abstract string Id { get; }

    public abstract string DisplayName { get; }

    public PluginTier Tier => PluginTier.Core;

    protected abstract string RendererId { get; }

    protected abstract string RendererDisplayName { get; }

    protected abstract Type CardVizComponentType { get; }

    protected virtual Type? CardToolbarComponentType => null;

    protected virtual Type? PluginHeadComponentType => null;

    protected virtual Type? PluginScriptsComponentType => null;

    /// <summary>Click sources the card viz component emits (presentation/card-click/sourced-clicks, e.g.
    /// <see cref="MatrixClickSources.Cell"/>): declared to the registry so the parser can reject an unknown
    /// source word. A source nobody declares is never rejected.</summary>
    protected virtual IReadOnlyList<string> ClickSources => [];

    protected abstract IVizPlugin CreateBackend();

    /// <summary>This renderer's presentation knobs (see IDashSpecPlugin.PresentationProperties).</summary>
    public virtual IEnumerable<string> PresentationProperties => [];

    public virtual Type? HeadComponent => PluginHeadComponentType;

    public virtual Type? ScriptsComponent => PluginScriptsComponentType;

    public virtual void ConfigureServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddSingleton(CreateBackend());

    public virtual void RegisterContributors(IDashSpecContributorRegistry registry)
    {
        registry.AddVizRenderer(new VizRendererDescriptor(Id, RendererId, RendererDisplayName));
        registry.RegisterCardVizComponent(RendererId, CardVizComponentType);
        if (CardToolbarComponentType is not null)
        {
            registry.RegisterVizCardToolbar(RendererId, CardToolbarComponentType);
        }

        foreach (var source in ClickSources)
        {
            registry.AddClickSource(new ClickSourceContributorDescriptor(Id, source));
        }
    }
}

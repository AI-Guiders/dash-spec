using DashSpec.Abstractions.Plugins;
using DashSpec.Plugin.Portal.Builtins.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DashSpec.Plugin.Portal.Builtins;

/// <summary>
/// Built-in documentation markup &amp; KaTeX math plugin (DASHSPEC-ADR-0143).
/// Mounts KaTeX CSS/JS assets and ensures the <c>DocMarkupBridge</c> Markdown/LaTeX/fenced-block
/// pipeline is active.
/// </summary>
public sealed class PortalMarkupBuiltinPlugin : IDashSpecPlugin
{
    public string Id => "portal_markup_builtin";

    public string DisplayName => "Documentation markup & KaTeX math";

    public PluginTier Tier => PluginTier.Core;

    public Type? HeadComponent => typeof(PortalMarkupHead);

    public Type? ScriptsComponent => typeof(PortalMarkupScripts);

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void RegisterContributors(IDashSpecContributorRegistry registry)
    {
    }
}

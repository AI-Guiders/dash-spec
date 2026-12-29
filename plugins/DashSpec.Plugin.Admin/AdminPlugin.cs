using DashSpec.Abstractions.Plugins;
using DashSpec.Plugin.Admin.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DashSpec.Plugin.Admin;

/// <summary>Owns the Control Center routes and their composition shell.</summary>
public sealed class AdminPlugin : IDashSpecPlugin
{
    public string Id => "dashspec_admin";

    public string DisplayName => "Control Center";

    public PluginTier Tier => PluginTier.Product;

    /// <summary>The page's own styles (host/control-center/stack-menu) — the stack's layout.css holds none of them.</summary>
    public Type? HeadComponent => typeof(AdminHead);

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void RegisterContributors(IDashSpecContributorRegistry registry)
    {
    }
}

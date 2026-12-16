using DashSpec.Abstractions.Hosting;
using DashSpec.Abstractions.Plugins;
using DashSpec.Plugin.Git.Components;
using DashSpec.Plugin.Git.Configuration;
using DashSpec.Plugin.Git.Endpoints;
using DashSpec.Plugin.Git.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DashSpec.Plugin.Git;

/// <summary>Owns Git catalog settings, synchronization, polling, and its webhook endpoint.</summary>
public sealed class GitCatalogPlugin : IDashSpecPlugin, IDashSpecEndpointContributor
{
    public string Id => "dashspec_git";

    public string DisplayName => "Git catalog";

    public PluginTier Tier => PluginTier.Product;

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(GitCatalogOptions.FromConfiguration(configuration));
        services.AddSingleton<IGitCatalogSynchronizer, GitCatalogSynchronizer>();
        services.AddSingleton<GitCatalogSettingsHandler>();
        services.AddSingleton<IHostSettingsSectionHandler>(sp => sp.GetRequiredService<GitCatalogSettingsHandler>());
        services.AddSingleton<GitCatalogSyncService>();
        services.AddHostedService<GitCatalogSyncBackgroundService>();
    }

    public void RegisterContributors(IDashSpecContributorRegistry registry)
    {
        Register("catalog", "Catalog", "Git catalog source and polling");
        Register("sync", "Sync webhook", "Inbound push URL and HMAC secret");

        void Register(string id, string title, string description)
        {
            registry.AddControlCenterSection(new ControlCenterSectionDescriptor(
                Id,
                id,
                title,
                description,
                typeof(GitCatalogSettingsSection),
                new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    [nameof(GitCatalogSettingsSection.SectionId)] = id,
                }));
        }
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/v1/admin/catalog/sync", GitCatalogSyncEndpoint.HandleAsync)
            .DisableAntiforgery();

}

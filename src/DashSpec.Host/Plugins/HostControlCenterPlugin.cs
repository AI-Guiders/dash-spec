using DashSpec.Abstractions.Plugins;
using DashSpec.Host.Components.ControlCenter;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DashSpec.Host.Plugins;

/// <summary>Contributes the Host's own settings pages to the shared Control Center registry.</summary>
public sealed class HostControlCenterPlugin : IDashSpecPlugin
{
    public string Id => "dashspec_host_control_center";

    public string DisplayName => "Host Control Center sections";

    public PluginTier Tier => PluginTier.Product;

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void RegisterContributors(IDashSpecContributorRegistry registry)
    {
        Register("access", "Access", "Host API key");
        Register("presentation", "Presentation", "Display time zone and appearance");
        Register("monitoring", "Monitoring & Logs", "Host telemetry, query latency, memory, and logs");
        Register("export", "Export", "TOML fragment for air-gap backup");

        void Register(string id, string title, string description)
        {
            registry.AddControlCenterSection(new ControlCenterSectionDescriptor(
                Id,
                id,
                title,
                description,
                typeof(HostAdminSection),
                new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    [nameof(HostAdminSection.SectionId)] = id,
                }));
        }
    }
}

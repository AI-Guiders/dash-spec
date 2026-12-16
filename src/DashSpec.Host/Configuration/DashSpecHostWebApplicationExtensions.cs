using DashSpec.Host.Components;
using DashSpec.Host.Endpoints;
using DashSpec.Host.Middleware;
using DashSpec.Surface.Blazor;
using DashSpec.Surface.Blazor.Configuration;

namespace DashSpec.Host.Configuration;

public static class DashSpecHostWebApplicationExtensions
{
    public static WebApplication UseDashSpecHost(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/Error", createScopeForErrors: true);
        }

        var urlsEnv = Environment.GetEnvironmentVariable("ASPNETCORE_URLS") ?? string.Empty;
        if (urlsEnv.Contains("https://", StringComparison.OrdinalIgnoreCase))
        {
            app.UseHsts();
            app.UseHttpsRedirection();
        }

        app.UseMiddleware<DashSpecAccessMiddleware>();
        app.UseMiddleware<DashSpecClientIdMiddleware>();
        app.UseDashSpecBlazorViewerFoundation();

        app.MapAccessEndpoints();
        app.MapPluginEndpoints();

        var contributorRegistry = app.Services.GetRequiredService<DashSpec.Composition.Plugins.DashSpecContributorRegistry>();

        // One source of truth for routable assemblies: the core viewer surface plus every loaded
        // plugin's assembly. The client-side <Router> reads the same set (Components/Routes.razor),
        // so the two routers cannot drift — a plugin-owned @page is routable on both sides.
        var componentAssemblies = new HashSet<System.Reflection.Assembly>
        {
            typeof(SurfaceAssemblyMarker).Assembly,
        };
        componentAssemblies.UnionWith(contributorRegistry.ComponentAssemblies);
        componentAssemblies.Remove(typeof(App).Assembly);

        app.MapDashSpecBlazorViewer<App>(componentAssemblies.ToArray());

        app.MapDevEndpoints();

        return app;
    }
}

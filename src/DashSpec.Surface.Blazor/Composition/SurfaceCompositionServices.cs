using DashSpec.Abstractions.Plugins;
using DashSpec.Composition.Plugins;
using DashSpec.Surface.Blazor.Components.Dashboard;
using DashSpec.Viz;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DashSpec.Surface.Blazor.Composition;

/// <summary>UI-binding registries and the session dispatcher, built from the kernel's component maps (plugins/composition/dsc-cli-composition-root).</summary>
public static class SurfaceCompositionServices
{
    /// <summary>Auto-discovers and registers vertical UI plugins (`DashSpec.Plugin.*`) from loaded assemblies (plugins/composition/dsc-cli-composition-root / host/host/ui-copy-ssot).</summary>
    public static void RegisterBuiltInPlugins(
        DashSpecContributorRegistry registry,
        IServiceCollection services,
        IConfiguration configuration,
        Action<IDashSpecPlugin> onPluginRegistered)
    {
        void Register(IDashSpecPlugin plugin)
        {
            if (registry.ContainsPlugin(plugin.Id))
            {
                return;
            }

            plugin.ConfigureServices(services, configuration);
            registry.RegisterPlugin(plugin);
            onPluginRegistered(plugin);
        }

        // Ensure core builtin UI plugin assemblies and stacks referenced by the surface/kernel are loaded into AppDomain.
        _ = typeof(DashSpec.Plugin.Viz.Builtins.Plugins.VizHostDashSpecPlugin).Assembly;
        _ = typeof(DashSpec.Plugin.Filter.Builtins.FilterBuiltinsPluginCatalog).Assembly;
        _ = typeof(DashSpec.Plugin.Viz.EChartsUI.Plugins.EChartsVizDashSpecPlugin).Assembly;

        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            var name = assembly.GetName().Name ?? string.Empty;
            if (!name.StartsWith("DashSpec.Plugin.", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var type in assembly.GetExportedTypes())
            {
                if (!type.IsAbstract &&
                    typeof(IDashSpecPlugin).IsAssignableFrom(type) &&
                    type.GetConstructor(Type.EmptyTypes) is not null &&
                    Activator.CreateInstance(type) is IDashSpecPlugin plugin)
                {
                    Register(plugin);
                }
            }
        }

        // The surface supplies the component that shows a Control Center section which is a built-in module
        // (plugins/input/input-module): the page is the module itself.
        registry.RegisterPluginComponent(DashSpecPluginComponents.EmbeddedReport, typeof(DashSpecEmbeddedReport));
    }

    public static void RegisterComponentRegistries(IServiceCollection services, DashSpecContributorRegistry registry)
    {
        var cardVizComponents = new CardVizComponentRegistry();
        foreach (var (rendererId, componentType) in registry.VizComponents)
        {
            cardVizComponents.Register(rendererId, componentType);
        }

        services.AddSingleton(cardVizComponents);
        services.AddSingleton<ICardVizComponentResolver>(cardVizComponents);

        var toolbars = new VizCardToolbarRegistry();
        foreach (var (rendererId, componentType) in registry.VizToolbars)
        {
            toolbars.Register(rendererId, componentType);
        }

        services.AddSingleton(toolbars);

        var filterWidgetComponents = new FilterWidgetComponentRegistry();
        foreach (var (widgetId, componentType) in registry.FilterWidgetComponents)
        {
            filterWidgetComponents.Register(widgetId, componentType);
        }

        services.AddSingleton(filterWidgetComponents);
        services.AddScoped<DashSpecActionDispatcher>();
    }
}

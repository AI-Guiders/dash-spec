using DashSpec.Abstractions.Viz;
using DashSpec.Admin;
using DashSpec.Plugin.Admin.Radzen.Components;
using DashSpec.Plugin.Portal.Radzen.Components;
using DashSpec.Portal;
using Microsoft.Extensions.DependencyInjection;

namespace DashSpec.Stack.Radzen;

public static class RadzenStackServiceCollectionExtensions
{
    /// <summary>Register the Radzen render stack (ADR-0112 / ADR-0140): the Radzen visual language across Reports, Portal, and Admin.</summary>
    public static IServiceCollection AddRadzenRenderStack(this IServiceCollection services)
    {
        // Ensure DashSpec.Plugin.Viz.Radzen is loaded so plugin discovery registers it.
        _ = typeof(DashSpec.Plugin.Viz.RadzenUI.Plugins.RadzenVizDashSpecPlugin).Assembly;
        services.AddSingleton(new PortalRendererRegistration("radzen", typeof(RadzenDocPortal)));
        services.AddSingleton(new AdminRendererRegistration("radzen", typeof(RadzenAdminView)));
        return services.AddSingleton<IRenderStack, RadzenRenderStack>();
    }
}

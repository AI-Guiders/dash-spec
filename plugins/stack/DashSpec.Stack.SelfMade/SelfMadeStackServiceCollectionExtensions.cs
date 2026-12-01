using DashSpec.Abstractions.Viz;
using DashSpec.Admin;
using DashSpec.Plugin.Admin.Builtins.Components;
using DashSpec.Plugin.Portal.Builtins.Components;
using DashSpec.Portal;
using Microsoft.Extensions.DependencyInjection;

namespace DashSpec.Stack.SelfMade;

public static class SelfMadeStackServiceCollectionExtensions
{
    /// <summary>Register the SelfMade render stack (ADR-0112 / ADR-0140): the SelfMade visual language across Reports, Portal, and Admin.</summary>
    public static IServiceCollection AddSelfMadeRenderStack(this IServiceCollection services)
    {
        services.AddSingleton(new PortalRendererRegistration("selfmade", typeof(BuiltinsDocPortal)));
        services.AddSingleton(new AdminRendererRegistration("selfmade", typeof(BuiltinsAdminView)));
        return services.AddSingleton<IRenderStack, SelfMadeRenderStack>();
    }
}

using DashSpec.Plugin.Portal.Builtins.Components;
using DashSpec.Portal;

namespace DashSpec.Plugin.Portal.Builtins;

public static class BuiltinsPortalRegistration
{
    public static void Register(IPortalRendererRegistry registry) =>
        registry.RegisterRenderer("selfmade", typeof(BuiltinsDocPortal));
}

using DashSpec.Plugin.Portal.Radzen.Components;
using DashSpec.Portal;

namespace DashSpec.Plugin.Portal.Radzen;

public static class RadzenPortalRegistration
{
    public static void Register(IPortalRendererRegistry registry) =>
        registry.RegisterRenderer("radzen", typeof(RadzenDocPortal));
}

using DashSpec.Admin;
using DashSpec.Plugin.Admin.Radzen.Components;

namespace DashSpec.Plugin.Admin.Radzen;

public static class RadzenAdminRegistration
{
    public static void Register(IAdminRendererRegistry registry) =>
        registry.RegisterRenderer("radzen", typeof(RadzenAdminView));
}

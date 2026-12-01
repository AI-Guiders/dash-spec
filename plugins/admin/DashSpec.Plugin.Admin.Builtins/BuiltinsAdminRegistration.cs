using DashSpec.Admin;
using DashSpec.Plugin.Admin.Builtins.Components;

namespace DashSpec.Plugin.Admin.Builtins;

public static class BuiltinsAdminRegistration
{
    public static void Register(IAdminRendererRegistry registry) =>
        registry.RegisterRenderer("selfmade", typeof(BuiltinsAdminView));
}

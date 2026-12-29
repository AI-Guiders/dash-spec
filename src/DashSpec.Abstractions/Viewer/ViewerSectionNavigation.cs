namespace DashSpec.Abstractions.Viewer;

/// <summary>
/// The viewer's choice of how a report's sections are navigated (presentation/render-stack/sidebar-menu): the stack's
/// SidebarComponent (the default) or its SectionBarComponent (the horizontal bar). The stack declares the choice as
/// the app-target viewer property «sections_nav»; the surface reads the viewer layer and picks the role.
/// </summary>
public static class ViewerSectionNavigation
{
    /// <summary>The app-target viewer property the stack declares the choice under.</summary>
    public const string Property = "sections_nav";

    /// <summary>Sections live in the left sidebar menu (the default).</summary>
    public const string Sidebar = "sidebar";

    /// <summary>Sections live in the horizontal section bar above the report.</summary>
    public const string Bar = "bar";

    public const string Default = Sidebar;

    /// <summary>The choice in effect for an app viewer layer: anything but an explicit «bar» is the sidebar.</summary>
    public static string Resolve(IReadOnlyDictionary<string, string>? appLayer) =>
        appLayer is not null
        && appLayer.TryGetValue(Property, out var value)
        && string.Equals(value, Bar, StringComparison.OrdinalIgnoreCase)
            ? Bar
            : Default;

    public static bool UsesSidebar(IReadOnlyDictionary<string, string>? appLayer) =>
        string.Equals(Resolve(appLayer), Sidebar, StringComparison.Ordinal);
}

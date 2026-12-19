namespace DashSpec.Abstractions.Plugins;

/// <summary>
/// Well-known host parts a plugin can supply a component for. The host renders whatever
/// component is registered here, so it never names plugin types (host/host/ui-copy-ssot: plugins are vertical).
/// Not to be confused with layout slots (<c>LayoutSlotDescriptor</c>) — those are grid places.
/// </summary>
public static class DashSpecPluginComponents
{
    /// <summary>Diagram component (supplied by a viz plugin) — used for any diagram, primary or from an inner slot.</summary>
    public const string CardDiagram = "card.diagram";

    /// <summary>Filter widget component (supplied by a filter plugin).</summary>
    public const string FilterWidget = "filter.widget";

    /// <summary>Host command bar + palette component (supplied by the commands plugin).</summary>
    public const string HostCommandBar = "host.command_bar";

    /// <summary>Topbar link/launcher for DashSpec Studio (supplied by the studio plugin).</summary>
    public const string HostStudioLink = "host.studio_link";

    /// <summary>A report-shaped module shown inside another page — a Control Center section that is a built-in
    /// module (plugins/input/input-module); supplied by the surface.</summary>
    public const string EmbeddedReport = "page.embedded_report";
}

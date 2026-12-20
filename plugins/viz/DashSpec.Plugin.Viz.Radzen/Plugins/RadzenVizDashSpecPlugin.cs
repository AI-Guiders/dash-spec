using DashSpec.Abstractions.Plugins;
using DashSpec.Abstractions.Viz;
using DashSpec.Plugin.Viz.Builtins.Components.Matrix;
using DashSpec.Plugin.Viz.RadzenUI.Components;
using DashSpec.Plugin.Viz.RadzenUI.Resources;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Radzen;

namespace DashSpec.Plugin.Viz.RadzenUI.Plugins;

/// <summary>
/// Radzen Blazor viz plugin ([presentation/layout/assembled-slot-plane] visual layer pilot): one MIT package, 100% native C#
/// components — charts (30+ types), Gantt, DataGrid, themes. The pilot renders the line chart
/// family via RadzenChart; the rest of the families follow the same plugin path.
/// </summary>
public sealed class RadzenVizDashSpecPlugin : VizDashSpecPluginBase
{
    public const string RendererIdValue = "radzen";

    public override string Id => "viz_radzen";

    public override string DisplayName => "Radzen renderer";

    protected override string RendererId => RendererIdValue;

    protected override string RendererDisplayName => "Radzen";

    protected override Type CardVizComponentType => typeof(RadzenCardViz);

    protected override Type? PluginHeadComponentType => typeof(RadzenVizHead);

    protected override Type? PluginScriptsComponentType => typeof(RadzenVizScripts);

    /// <summary>The matrix display toolbar (D/X/Y label glyphs) — widget semantics live in
    /// the builtins plugin and are stack-agnostic; the Radzen consumers read the same
    /// ICardVizDisplayState overrides.</summary>
    protected override Type? CardToolbarComponentType => typeof(MatrixLabelToolbar);

    protected override IVizPlugin CreateBackend() => new RadzenVizBackend();

    public override IEnumerable<string> PresentationProperties => [];

    /// <summary>The click <see cref="RadzenCardViz"/> emits from a table — a body row
    /// (presentation/card-click/sourced-clicks).</summary>
    protected override IReadOnlyList<string> ClickSources => [TableClickSources.Row, ChartClickSources.Point];

    /// <summary>
    /// Radzen component services (tooltip/dialog/notification): RadzenChart injects
    /// Radzen.TooltipService — without it the component render fails on property injection.
    /// The plugin carries its own services; the host stays out of it.
    /// </summary>
    public override void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        base.ConfigureServices(services, configuration);
        services.AddRadzenComponents();
        // Russian chrome for Radzen's built-in strings (presentation/radzen/table-grid-extras, radzen-table.radzen-strings-localized-by-plugin): no ru satellites upstream.
        services.AddSingleton<ILocalizer, RadzenRuLocalizer>();
    }

    private sealed class RadzenVizBackend : IVizPlugin
    {
        public string Id => RendererIdValue;

        public IReadOnlyList<string> Families { get; } = ["chart", "table", "gantt", "scalar"];
    }
}

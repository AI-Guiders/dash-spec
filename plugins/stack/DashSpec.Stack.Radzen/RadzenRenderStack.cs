using DashSpec.Abstractions.Viz;
using DashSpec.Stack.Radzen.Components;

namespace DashSpec.Stack.Radzen;

/// <summary>
/// Complete UI controls specification for the Radzen render stack (ADR-0112 / ADR-0118).
/// </summary>
public sealed class RadzenStackControlsSpecification : IRenderStackControlsSpecification
{
    public Type ViewSwitchComponent => typeof(RadzenCardViewSwitch);

    public Type ButtonComponent => typeof(RadzenCardButton);

    public Type NumberInputComponent => typeof(RadzenNumberInput);

    public Type ChoiceInputComponent => typeof(RadzenChoiceInput);

    public Type FlagInputComponent => typeof(RadzenFlagInput);

    public Type SidebarComponent => typeof(RadzenSidebar);

    public Type TabBarComponent => typeof(RadzenTabBar);

    public bool UsesSidebarNavigation => true;

    public Type FilterSelectorComponent => typeof(RadzenSelectorValues);

    public Type FilterDateInputComponent => typeof(RadzenDateInput);

    public Type FilterRangeInputComponent => typeof(RadzenRangeDateInput);
}

/// <summary>
/// Radzen render stack (ADR-0112): the surface speaks Radzen — chart, table, scalar and
/// gantt families render through the Radzen plugin; what Radzen cannot express well is
/// delegated to a guest renderer (matrix → matrix-canvas; kind heatmap → ECharts — Radzen's
/// responsive sizing fights square cells, and a hand-rolled grid inside the Radzen stack
/// would not be Radzen's visual language anyway).
/// </summary>
public sealed class RadzenRenderStack : IRenderStack
{
    public const string RendererId = "radzen";

    public string Name => "radzen";

    public IReadOnlyDictionary<string, string> FamilyPlugins { get; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Chart"] = RendererId,
            ["Table"] = RendererId,
            ["Gantt"] = RendererId,
            ["Matrix"] = VizPluginIds.MatrixCanvas, // guest: no Radzen matrix canvas
            ["Scalar"] = RendererId // KPI numbers: RadzenRadialGauge / value tile (RadzenCardViz)
        };

    public IReadOnlyDictionary<string, string> KindPlugins { get; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // Square-cell heatmap: the ECharts guest draws it (ADR-0112 §1 — the stack
            // routes kinds; the canvas geometry keeps cells square at any filter width).
            ["heatmap"] = VizPluginIds.ECharts,
        };

    public IReadOnlyList<ViewerTheme> Themes { get; } =
        RadzenColorSchemes.All
            .Select(t => new ViewerTheme(t.Token, t.Label))
            .ToList();

    public string DefaultThemeToken => RadzenColorSchemes.DefaultToken;

    public Type? HeadComponent => typeof(RadzenStackHead);

    public Type? ScriptsComponent => typeof(RadzenStackScripts);

    public IRenderStackControlsSpecification Controls { get; } = new RadzenStackControlsSpecification();
}

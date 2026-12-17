using DashSpec.Abstractions.Viz;
using DashSpec.Plugin.Filter.Builtins.Components.Shared;
using DashSpec.Stack.SelfMade.Components;

namespace DashSpec.Stack.SelfMade;

/// <summary>
/// Complete UI controls specification for the SelfMade render stack (ADR-0112 / ADR-0118).
/// </summary>
public sealed class SelfMadeStackControlsSpecification : IRenderStackControlsSpecification
{
    public Type ViewSwitchComponent => typeof(SelfMadeCardViewSwitch);

    public Type ButtonComponent => typeof(SelfMadeCardButton);

    public Type NumberInputComponent => typeof(SelfMadeNumberInput);

    public Type ChoiceInputComponent => typeof(SelfMadeChoiceInput);

    public Type FlagInputComponent => typeof(SelfMadeFlagInput);

    public Type SidebarComponent => typeof(SelfMadeSidebar);

    public Type TabBarComponent => typeof(SelfMadeTabBar);

    public bool UsesSidebarNavigation => false;

    public Type FilterSelectorComponent => typeof(SelfMadeSelectorValues);

    public Type FilterDateInputComponent => typeof(CultureAwareDateInput);

    public Type FilterRangeInputComponent => typeof(RangeDateInput);
}

/// <summary>
/// SelfMade render stack (ADR-0112): the pre-Radzen visual language — every family is
/// expressed by the builtin renderers (chartjs, table-html, scalar-html, matrix-canvas,
/// gantt). Exactly how it looked before Radzen.
/// </summary>
public sealed class SelfMadeRenderStack : IRenderStack
{
    public string Name => "selfmade";

    public IReadOnlyDictionary<string, string> FamilyPlugins { get; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Chart"] = VizPluginIds.ChartJs,
            ["Table"] = VizPluginIds.TableHtml,
            ["Scalar"] = VizPluginIds.ScalarHtml,
            ["Matrix"] = VizPluginIds.MatrixCanvas,
            ["Gantt"] = VizPluginIds.GanttHtml,
        };

    public IReadOnlyDictionary<string, string> KindPlugins { get; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public Type? HeadComponent => typeof(SelfMadeStackHead);

    public Type? ScriptsComponent => typeof(SelfMadeStackScripts);

    public IRenderStackControlsSpecification Controls { get; } = new SelfMadeStackControlsSpecification();
}

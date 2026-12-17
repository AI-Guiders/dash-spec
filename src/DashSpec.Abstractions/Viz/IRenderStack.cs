namespace DashSpec.Abstractions.Viz;

/// <summary>
/// Render stack (ADR-0112): the visual language of the surface. The stack routes each
/// data family to a renderer and may delegate a single kind to a guest renderer
/// (Radzen stack: "heatmap is not mine — builtin renders it"). The author never picks
/// a renderer; the stack is chosen once (host module <c>presentation render =</c>,
/// spec <c>configuration render =</c> override).
/// </summary>
public interface IRenderStack
{
    /// <summary>Stack name as used in <c>render =</c> (e.g. <c>selfmade</c>, <c>radzen</c>).</summary>
    string Name { get; }

    /// <summary>
    /// Data family name (<c>Chart</c>, <c>Table</c>, <c>Scalar</c>, <c>Matrix</c>, <c>Gantt</c>;
    /// case-insensitive) → renderer plugin id. The stack's own routing.
    /// </summary>
    IReadOnlyDictionary<string, string> FamilyPlugins { get; }

    /// <summary>Kind id → renderer plugin id: the stack delegates this kind to a guest.</summary>
    IReadOnlyDictionary<string, string> KindPlugins { get; }

    /// <summary>Themes this stack can render (ADR-0112 §2).</summary>
    IReadOnlyList<ViewerTheme> Themes => [];

    /// <summary>Default theme token for this stack.</summary>
    string DefaultThemeToken => "dark";

    /// <summary>Head component type mounting this stack's CSS assets.</summary>
    Type? HeadComponent => null;

    /// <summary>Scripts component type mounting this stack's JS assets.</summary>
    Type? ScriptsComponent => null;

    /// <summary>Complete specification of UI chrome and filter controls owned by this render stack (ADR-0112 / ADR-0118).</summary>
    IRenderStackControlsSpecification Controls { get; }
}

/// <summary>
/// Specification pattern (ADR-0112 / ADR-0118): declares the concrete UI component types
/// for every chrome and filter control role in a render stack. Every component type is
/// non-null — each stack (SelfMade, Radzen, etc.) owns its complete set of controls.
/// </summary>
public interface IRenderStackControlsSpecification
{
    /// <summary>Component for card view-switcher (<c>StackViewSwitchContext</c>).</summary>
    Type ViewSwitchComponent { get; }

    /// <summary>Component for card chrome action/icon buttons (<c>StackButtonContext</c>).</summary>
    Type ButtonComponent { get; }

    /// <summary>Component for a number setting with up/down (<c>StackValueInputContext</c>).</summary>
    Type NumberInputComponent { get; }

    /// <summary>Component for picking one value from a list (<c>StackValueInputContext</c>).</summary>
    Type ChoiceInputComponent { get; }

    /// <summary>Component for an on/off setting (<c>StackValueInputContext</c>).</summary>
    Type FlagInputComponent { get; }

    /// <summary>Component for left navigation sidebar (<c>StackSidebarContext</c>).</summary>
    Type SidebarComponent { get; }

    /// <summary>Component for horizontal section tab bar (<c>StackTabBarContext</c>).</summary>
    Type TabBarComponent { get; }

    /// <summary>Whether this stack navigates sections via the left sidebar instead of topbar catalog + horizontal tabs.</summary>
    bool UsesSidebarNavigation { get; }

    /// <summary>Component for field selector/multi-select filters (<c>Options</c>, <c>Selected</c>, <c>SelectedChanged</c>, <c>Density</c>, <c>SingleSelect</c>, <c>Label</c>, <c>Disabled</c>).</summary>
    Type FilterSelectorComponent { get; }

    /// <summary>Component for single-date / grain-aware date inputs (<c>Grain</c>, <c>Value</c>, <c>ValueChanged</c>, <c>Disabled</c>, <c>InputClass</c>, <c>AriaLabel</c>).</summary>
    Type FilterDateInputComponent { get; }

    /// <summary>Component for date-range inputs (<c>From</c>, <c>To</c>, <c>RangePicked</c>, <c>Disabled</c>, <c>InputClass</c>, <c>AriaLabel</c>).</summary>
    Type FilterRangeInputComponent { get; }
}

/// <summary>A theme the active stack can render (ADR-0112 §2): the token is the
/// author's/viewer's word, the label is for pickers. The dictionary itself lives in
/// the stack; the host copies it here for surface chrome (the per-user picker).</summary>
public sealed record ViewerTheme(string Token, string Label);

/// <summary>Host-level render stack selection (ADR-0112 §6): filled from host bootstrap.</summary>
public interface IRenderStackSettings
{
    /// <summary>Viewer-layer cookie name for per-user theme override.</summary>
    public const string ViewerCookieName = "dashspec_color_scheme";

    /// <summary>Effective host stack name; empty/unknown = selfmade.</summary>
    string HostStack { get; }

    /// <summary>Color scheme token (existing <c>color_scheme</c>): each stack reads it its own way.</summary>
    string ColorScheme { get; }

    /// <summary>Default theme token for the active stack.</summary>
    string DefaultThemeToken => "dark";

    /// <summary>Themes the active stack can render (empty = the stack does not read the
    /// token; surface chrome hides the picker). The admin sets the host default; each
    /// viewer may override it locally (cookie).</summary>
    IReadOnlyList<ViewerTheme> Themes { get; }

    /// <summary>Head component type for the active stack.</summary>
    Type? HeadComponent => null;

    /// <summary>Scripts component type for the active stack.</summary>
    Type? ScriptsComponent => null;
}

/// <summary>Mutable singleton behind <see cref="IRenderStackSettings"/> — filled once at host bootstrap.</summary>
public sealed class RenderStackSettings : IRenderStackSettings
{
    public string HostStack { get; set; } = "selfmade";

    public string ColorScheme { get; set; } = "dark";

    public string DefaultThemeToken { get; set; } = "dark";

    public IReadOnlyList<ViewerTheme> Themes { get; set; } = [];

    public Type? HeadComponent { get; set; }

    public Type? ScriptsComponent { get; set; }
}

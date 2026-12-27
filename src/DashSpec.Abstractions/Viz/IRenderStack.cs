namespace DashSpec.Abstractions.Viz;

/// <summary>
/// Render stack (presentation/render-stack/stack-choice-and-theme-token): the visual language of the surface — controls by role, themes and
/// assets. It does not route renderers: the host renderer is the plugin whose id equals the stack
/// name, and that renderer declares its own families and delegations (<see cref="IVizPlugin"/>).
/// The author never picks a renderer; the stack is chosen once (host module
/// <c>presentation render =</c>, spec <c>configuration render =</c> override).
/// </summary>
public interface IRenderStack
{
    /// <summary>Stack name as used in <c>render =</c> (e.g. <c>radzen</c>); also the id of its host renderer.</summary>
    string Name { get; }

    /// <summary>Themes this stack can render (presentation/render-stack/stack-choice-and-theme-token, render-stack.theme-is-token).</summary>
    IReadOnlyList<ViewerTheme> Themes => [];

    /// <summary>Default theme token for this stack.</summary>
    string DefaultThemeToken => "dark";

    /// <summary>Head component type mounting this stack's CSS assets.</summary>
    Type? HeadComponent => null;

    /// <summary>Scripts component type mounting this stack's JS assets.</summary>
    Type? ScriptsComponent => null;

    /// <summary>Complete specification of UI chrome and filter controls owned by this render stack (presentation/render-stack/stack-choice-and-theme-token / presentation/filter/widget-role-contract).</summary>
    IRenderStackControlsSpecification Controls { get; }

    /// <summary>
    /// The stack's reading of a viewer's theme word (a cookie value, presentation/render-stack/effective-theme): a
    /// word from this stack's <see cref="Themes"/> wins, anything else falls back to
    /// <see cref="DefaultThemeToken"/>. The host passes the raw word and knows neither the dictionary nor the
    /// default.
    /// </summary>
    EffectiveTheme ResolveTheme(string? word) => ThemeResolver.Resolve(Themes, DefaultThemeToken, word);
}

/// <summary>
/// Specification pattern (presentation/render-stack/stack-choice-and-theme-token / presentation/filter/widget-role-contract): declares the concrete UI component types
/// for every chrome and filter control role in a render stack. Every component type is
/// non-null — each stack owns its complete set of controls.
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

/// <summary>A theme the active stack can render (presentation/render-stack/stack-choice-and-theme-token, render-stack.theme-is-token): the token is the
/// author's/viewer's word, the label is for pickers. The dictionary itself lives in
/// the stack; the host copies it here for surface chrome (the per-user picker).</summary>
public sealed record ViewerTheme(string Token, string Label);

/// <summary>Which layer supplied the effective theme (presentation/render-stack/effective-theme).</summary>
public enum ThemeSource
{
    /// <summary>The stack's own default token — no viewer word matched the stack dictionary.</summary>
    StackDefault,

    /// <summary>The viewer's cookie word, matched the stack's theme dictionary.</summary>
    ViewerCookie,
}

/// <summary>The theme the surface shows: the token plus the layer it came from.</summary>
public sealed record EffectiveTheme(string Value, ThemeSource Source);

/// <summary>
/// The stack's theme resolver (presentation/render-stack/effective-theme): two layers only — the viewer's word
/// (cookie) if the stack's dictionary knows it, else the stack default. There is no host default.
/// </summary>
public static class ThemeResolver
{
    public static EffectiveTheme Resolve(
        IReadOnlyList<ViewerTheme> themes,
        string defaultToken,
        string? word)
    {
        var trimmed = (word ?? string.Empty).Trim();
        if (trimmed.Length > 0)
        {
            foreach (var theme in themes)
            {
                if (string.Equals(theme.Token, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return new EffectiveTheme(theme.Token, ThemeSource.ViewerCookie);
                }
            }
        }

        return new EffectiveTheme(defaultToken, ThemeSource.StackDefault);
    }
}

/// <summary>Host-level render stack selection (presentation/render-stack/stack-choice-and-theme-token, host block): filled from host bootstrap.</summary>
public interface IRenderStackSettings
{
    /// <summary>Viewer-layer cookie name carrying the viewer's theme word (presentation/render-stack/effective-theme).</summary>
    public const string ViewerCookieName = "dashspec_color_scheme";

    /// <summary>Effective host stack name; must name a registered stack.</summary>
    string HostStack { get; }

    /// <summary>Head component type for the active stack.</summary>
    Type? HeadComponent => null;

    /// <summary>Scripts component type for the active stack.</summary>
    Type? ScriptsComponent => null;
}

/// <summary>Mutable singleton behind <see cref="IRenderStackSettings"/> — filled once at host bootstrap.</summary>
public sealed class RenderStackSettings : IRenderStackSettings
{
    public string HostStack { get; set; } = "radzen";

    public Type? HeadComponent { get; set; }

    public Type? ScriptsComponent { get; set; }
}

namespace DashSpec.Stack.Radzen;

/// <summary>One theme of the Radzen stack (presentation/render-stack/stack-choice-and-theme-token, render-stack.theme-is-token): the token is the author's
/// word; the reading — which Radzen base css carries it and whether the stack's own
/// palette override rides on top — is entirely the stack's.</summary>
public sealed record RadzenTheme(
    string Token,
    string Label,
    string BaseCss,
    string? OverrideCss = null);

/// <summary>The Radzen stack's theme dictionary (presentation/render-stack/stack-choice-and-theme-token, render-stack.theme-is-token / render-stack.theme-registry-missing-impl-warns): the
/// base set of popular words the stack carries itself. An unknown token is the stack
/// default + a loud bootstrap warning — never a silent lie (the old admin option
/// "High contrast" rendered plain dark). Theme plugins may extend the dictionary
/// later; this set is what ships with the stack.</summary>
public static class RadzenColorSchemes
{
    public const string DefaultToken = "dark";

    /// <summary>The viewer-layer cookie: a per-user override of the host default
    /// (the shell picker writes it; App.razor reads it on every page load).</summary>
    public const string ViewerCookieName = "dashspec_color_scheme";

    public static readonly IReadOnlyList<RadzenTheme> All =
    [
        new("dark", "Морская (тёмная)", "_content/Radzen.Blazor/css/dark.css",
            "_content/DashSpec.Stack.Radzen/css/theme-dark.css"),
        new("light", "Морская (светлая)", "_content/Radzen.Blazor/css/default.css",
            "_content/DashSpec.Stack.Radzen/css/theme-light.css"),
        new("material", "Material (светлая)", "_content/Radzen.Blazor/css/material.css"),
        new("material_dark", "Material (тёмная)", "_content/Radzen.Blazor/css/material-dark.css"),
    ];

    /// <summary>The empty-token default — the theme <see cref="DefaultToken"/> names.</summary>
    public static RadzenTheme Default => All.First(t => string.Equals(t.Token, DefaultToken, StringComparison.OrdinalIgnoreCase));

    /// <summary>The stack's reading of the token: empty/null → the default; a known
    /// token → its theme; anything else → null (the caller decides the loud path).</summary>
    public static RadzenTheme? Find(string? token)
    {
        var normalized = (token ?? string.Empty).Trim();
        return normalized.Length == 0
            ? Default
            : All.FirstOrDefault(t => string.Equals(t.Token, normalized, StringComparison.OrdinalIgnoreCase));
    }
}

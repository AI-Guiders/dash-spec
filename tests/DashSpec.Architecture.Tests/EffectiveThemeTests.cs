using DashSpec.Abstractions.Viz;
using DashSpec.Composition.Plugins;
using Xunit;

namespace DashSpec.Architecture.Tests;

/// <summary>presentation/render-stack/effective-theme: the stack owns the theme dictionary, default and resolver; the host passes the raw viewer word.</summary>
public sealed class EffectiveThemeTests
{
    private static readonly IReadOnlyList<ViewerTheme> Themes =
    [
        new("dark", "Dark"),
        new("light", "Light"),
    ];

    [Fact]
    public void A_viewer_word_from_the_stack_dictionary_wins()
    {
        var theme = ThemeResolver.Resolve(Themes, "dark", " LIGHT ");

        Assert.Equal("light", theme.Value);
        Assert.Equal(ThemeSource.ViewerCookie, theme.Source);
    }

    [Fact]
    public void An_unknown_or_missing_word_falls_back_to_the_stack_default()
    {
        Assert.Equal(new EffectiveTheme("dark", ThemeSource.StackDefault), ThemeResolver.Resolve(Themes, "dark", "contrast"));
        Assert.Equal(new EffectiveTheme("dark", ThemeSource.StackDefault), ThemeResolver.Resolve(Themes, "dark", null));
        Assert.Equal(new EffectiveTheme("dark", ThemeSource.StackDefault), ThemeResolver.Resolve(Themes, "dark", " "));
    }

    [Fact]
    public void The_radzen_stack_resolves_its_own_word()
    {
        IRenderStack stack = new DashSpec.Stack.Radzen.RadzenRenderStack();

        Assert.Equal(new EffectiveTheme("light", ThemeSource.ViewerCookie), stack.ResolveTheme("light"));
        Assert.Equal(new EffectiveTheme(stack.DefaultThemeToken, ThemeSource.StackDefault), stack.ResolveTheme("contrast"));
    }

    [Fact]
    public void The_stack_declares_its_theme_as_a_viewer_property()
    {
        var registry = new DashSpecContributorRegistry();
        var plugin = new DashSpec.Stack.Radzen.RadzenStackPlugin();
        registry.RegisterPlugin(plugin);

        var declaration = Assert.Single(registry.ViewerProperties, d => d.Name == "theme");
        Assert.Equal(plugin.Id, registry.ViewerPropertyProviders["theme"]);
        Assert.Equal(DashSpec.Abstractions.Viewer.ViewerInputKind.Choice, declaration.Input);
        Assert.Equal(
            [.. DashSpec.Stack.Radzen.RadzenColorSchemes.All.Select(t => t.Token)],
            declaration.Options);
        Assert.True(declaration.AppliesToDiagram(
            DashSpec.Abstractions.Viewer.ViewerAppTargets.Target,
            DashSpec.Abstractions.Viewer.ViewerAppTargets.Family));
        Assert.DoesNotContain(registry.ControlCenterSections, s => s.Id == "theme");
    }

    [Fact]
    public async Task The_viewer_layer_offers_the_app_theme_row_to_a_form()
    {
        var declaration = DashSpec.Abstractions.Viewer.ViewerPropertyDeclaration
            .Choice("theme", "dark", "light")
            .WithAppliesTo(DashSpec.Abstractions.Viewer.ViewerAppTargets.Target);
        var preferences = new DashSpec.Execution.Runtime.ViewerPreferences([declaration], new NullCookieWriter());
        var sink = new DashSpec.Execution.Runtime.ViewerLayerSink(preferences);

        var batch = await sink.ReadAsync();
        var appRows = Enumerable.Range(0, batch.Count)
            .Select(i => batch[i])
            .Where(row => row.Get("target").AsString() == DashSpec.Abstractions.Viewer.ViewerAppTargets.Target)
            .ToList();

        var row = Assert.Single(appRows);
        Assert.Equal("theme", row.Get("property").AsString());
        Assert.Equal("choice", row.Get("input").AsString());
        Assert.Equal("dark,light", row.Get("options").AsString());
    }

    [Fact]
    public void A_legacy_theme_cookie_seeds_the_app_viewer_layer()
    {
        var declaration = DashSpec.Abstractions.Viewer.ViewerPropertyDeclaration
            .Choice("theme", "dark", "light")
            .WithAppliesTo(DashSpec.Abstractions.Viewer.ViewerAppTargets.Target);
        var preferences = new DashSpec.Execution.Runtime.ViewerPreferences([declaration], new NullCookieWriter());

        preferences.Seed(new Dictionary<string, string>
        {
            [DashSpec.Abstractions.Viz.IRenderStackSettings.ViewerCookieName] = "light",
        });

        Assert.Equal("light", preferences.LayerFor(DashSpec.Abstractions.Viewer.ViewerAppTargets.Target)["theme"]);
    }

    [Fact]
    public void Tile_density_is_an_app_viewer_property_and_its_legacy_cookie_seeds_the_app_layer()
    {
        var registry = new DashSpecContributorRegistry();
        registry.RegisterPlugin(new DashSpec.Composition.Plugins.Builtins.ViewerPresentationBuiltinPlugin());

        var declaration = Assert.Single(registry.ViewerProperties, d => d.Name == "tile_density");
        Assert.Equal(DashSpec.Abstractions.Viewer.ViewerInputKind.Choice, declaration.Input);
        Assert.Equal(["compact", "large"], declaration.Options);
        Assert.True(declaration.AppliesToDiagram(
            DashSpec.Abstractions.Viewer.ViewerAppTargets.Target,
            DashSpec.Abstractions.Viewer.ViewerAppTargets.Family));

        var preferences = new DashSpec.Execution.Runtime.ViewerPreferences([declaration], new NullCookieWriter());
        preferences.Seed(new Dictionary<string, string> { ["dashspec_tile_density"] = "compact" });

        Assert.Equal("compact", preferences.LayerFor(DashSpec.Abstractions.Viewer.ViewerAppTargets.Target)["tile_density"]);
    }

    private sealed class NullCookieWriter : DashSpec.Execution.Runtime.IViewerCookieWriter
    {
        public Task WriteAsync(string name, string? value) => Task.CompletedTask;
    }

    [Fact]
    public void The_host_does_not_hold_a_theme_dictionary_or_default()
    {
        var settingsProps = typeof(IRenderStackSettings).GetProperties().Select(p => p.Name).ToArray();

        Assert.DoesNotContain("Themes", settingsProps);
        Assert.DoesNotContain("DefaultThemeToken", settingsProps);
        Assert.DoesNotContain("ColorScheme", settingsProps);
    }

    [Fact]
    public void The_host_app_passes_the_raw_word_and_does_not_know_the_dictionary()
    {
        var app = File.ReadAllText(Path.Combine(RepoRoot(), "src/DashSpec.Host/Components/App.razor"));

        Assert.DoesNotContain("Themes", app, StringComparison.Ordinal);
        Assert.DoesNotContain("DefaultThemeToken", app, StringComparison.Ordinal);
        Assert.DoesNotContain("ColorScheme", app, StringComparison.Ordinal);
        Assert.Contains("ViewerCookieName", app, StringComparison.Ordinal);
    }

    [Fact]
    public void There_is_no_theme_picker_in_the_shell_chrome()
    {
        var repo = RepoRoot();

        Assert.False(File.Exists(Path.Combine(repo, "src/DashSpec.Surface.Blazor/Components/Layout/ThemePicker.razor")));
        var shellSlot = File.ReadAllText(Path.Combine(repo, "src/DashSpec.Surface.Blazor/Components/Layout/HostShellSlot.razor"));
        Assert.DoesNotContain("ThemePicker", shellSlot, StringComparison.Ordinal);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DashSpec.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("DashSpec.slnx not found above the test output.");
    }
}

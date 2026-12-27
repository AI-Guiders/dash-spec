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
    public void The_stack_registers_its_own_viewer_section_in_control_center()
    {
        var registry = new DashSpecContributorRegistry();
        var plugin = new DashSpec.Stack.Radzen.RadzenStackPlugin();
        registry.RegisterPlugin(plugin);

        var section = Assert.Single(registry.ControlCenterSections, s => s.Id == "theme");
        Assert.Equal(plugin.Id, section.PluginId);
        Assert.Equal(typeof(DashSpec.Stack.Radzen.Components.RadzenThemeSection), section.ComponentType);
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

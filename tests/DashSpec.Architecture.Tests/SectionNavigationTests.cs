using DashSpec.Abstractions.Viz;
using DashSpec.Abstractions.Viewer;
using DashSpec.Composition.Plugins;
using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Architecture.Tests;

/// <summary>
/// presentation/render-stack/sidebar-menu: how a report navigates its sections is the viewer's choice
/// («sections_nav»: sidebar | bar), declared by the stack as an app-target viewer property. The stack keeps both
/// roles; the surface reads the viewer layer, and the Control Center tells its embedded report that the host
/// menu already carries the navigation.
/// </summary>
public sealed class SectionNavigationTests
{
    private static string RepoRoot => RepositoryRootLocator.Find();

    private static string Source(params string[] relative) =>
        File.ReadAllText(Path.Combine([RepoRoot, .. relative]));

    private static Dictionary<string, string> Layer(params (string Key, string Value)[] pairs) =>
        pairs.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void The_stack_declares_the_sections_nav_viewer_property()
    {
        var registry = new DashSpecContributorRegistry();
        var plugin = new DashSpec.Stack.Radzen.RadzenStackPlugin();
        registry.RegisterPlugin(plugin);

        var declaration = Assert.Single(
            registry.ViewerProperties,
            d => d.Name == ViewerSectionNavigation.Property);
        Assert.Equal(plugin.Id, registry.ViewerPropertyProviders[ViewerSectionNavigation.Property]);
        Assert.Equal(ViewerInputKind.Choice, declaration.Input);
        Assert.Equal(
            [ViewerSectionNavigation.Sidebar, ViewerSectionNavigation.Bar],
            declaration.Options);
        Assert.True(declaration.AppliesToDiagram(ViewerAppTargets.Target, ViewerAppTargets.Family));
    }

    [Fact]
    public void The_sidebar_is_the_default_and_bar_is_the_explicit_choice()
    {
        Assert.True(ViewerSectionNavigation.UsesSidebar(null));
        Assert.True(ViewerSectionNavigation.UsesSidebar(Layer()));
        Assert.True(ViewerSectionNavigation.UsesSidebar(
            Layer((ViewerSectionNavigation.Property, ViewerSectionNavigation.Sidebar))));
        Assert.False(ViewerSectionNavigation.UsesSidebar(
            Layer((ViewerSectionNavigation.Property, ViewerSectionNavigation.Bar))));
        Assert.True(ViewerSectionNavigation.UsesSidebar(
            Layer((ViewerSectionNavigation.Property, "unknown"))));
    }

    [Fact]
    public void The_stack_keeps_both_roles_and_no_longer_decides_navigation_by_a_flag()
    {
        var controls = new DashSpec.Stack.Radzen.RadzenRenderStack().Controls;

        Assert.NotNull(controls.SidebarComponent);
        Assert.NotNull(controls.SectionBarComponent);
        Assert.DoesNotContain(
            "UsesSidebarNavigation",
            typeof(IRenderStackControlsSpecification).GetProperties().Select(property => property.Name));
        Assert.DoesNotContain(
            "UsesSidebarNavigation",
            controls.GetType().GetProperties().Select(property => property.Name));
        Assert.DoesNotContain(
            "UsesSidebarNavigation",
            Source("plugins", "stack", "DashSpec.Stack.Radzen", "RadzenRenderStack.cs"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void The_surface_reads_the_viewer_choice_and_the_control_center_supplies_navigation()
    {
        Assert.Contains(
            "ViewerSectionNavigation",
            Source("src", "DashSpec.Surface.Blazor", "Components", "Pages", "Home.razor.cs"),
            StringComparison.Ordinal);
        Assert.Contains(
            "ViewerSectionNavigation",
            Source("src", "DashSpec.Surface.Blazor", "Components", "Layout", "HostShellSlot.razor"),
            StringComparison.Ordinal);

        var embedded = Source("src", "DashSpec.Surface.Blazor", "Components", "Dashboard", "DashSpecEmbeddedReport.razor");
        Assert.DoesNotContain("UsesSidebarNavigation", embedded, StringComparison.Ordinal);
        Assert.Contains("HostProvidesNavigation", embedded, StringComparison.Ordinal);

        Assert.Contains(
            "HostProvidesNavigation",
            Source("plugins", "DashSpec.Plugin.Admin", "Components", "Pages", "Admin.razor"),
            StringComparison.Ordinal);
        Assert.Contains(
            "HostProvidesNavigation",
            Source("src", "DashSpec.Host", "Components", "ControlCenter", "HostAdminSection.razor"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void The_choice_is_named_in_both_languages()
    {
        foreach (var language in new[] { "ru-RU", "en-US" })
        {
            var label = ViewerPropertyLabels.Label("app", ViewerSectionNavigation.Property, language);
            Assert.NotEqual(ViewerSectionNavigation.Property, label);

            foreach (var value in new[] { ViewerSectionNavigation.Sidebar, ViewerSectionNavigation.Bar })
            {
                var option = ViewerPropertyLabels.TryOptionLabel(
                    "app",
                    "app",
                    ViewerSectionNavigation.Property,
                    value,
                    language);
                Assert.False(string.IsNullOrWhiteSpace(option));
                Assert.NotEqual(value, option);
            }
        }
    }

    [Fact]
    public async Task The_viewer_layer_offers_the_sections_nav_row_to_the_app_form()
    {
        var registry = new DashSpecContributorRegistry();
        registry.RegisterPlugin(new DashSpec.Stack.Radzen.RadzenStackPlugin());
        var preferences = new ViewerPreferences(registry.ViewerProperties, new NullCookieWriter());
        var sink = new ViewerLayerSink(preferences);

        var batch = await sink.ReadAsync();
        var row = Enumerable.Range(0, batch.Count)
            .Select(index => batch[index])
            .Single(candidate => candidate.Get("target").AsString() == ViewerAppTargets.Target
                && candidate.Get("property").AsString() == ViewerSectionNavigation.Property);

        Assert.Equal("choice", row.Get("input").AsString());
        Assert.Equal(
            $"{ViewerSectionNavigation.Sidebar},{ViewerSectionNavigation.Bar}",
            row.Get("options").AsString());
        Assert.True(row.Get("value").IsNull);
    }

    private sealed class NullCookieWriter : IViewerCookieWriter
    {
        public Task WriteAsync(string name, string? value) => Task.CompletedTask;
    }
}

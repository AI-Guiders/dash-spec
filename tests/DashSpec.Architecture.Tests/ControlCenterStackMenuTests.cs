using DashSpec.Abstractions.Plugins;
using DashSpec.Composition.Plugins;
using DashSpec.Host.Plugins;
using DashSpec.Modeling.Parse.Document;
using DashSpec.Plugin.Admin;
using Microsoft.AspNetCore.Components;
using Microsoft.FSharp.Core;
using Xunit;

namespace DashSpec.Architecture.Tests;

/// <summary>host/control-center/stack-menu, presentation/render-stack/sidebar-menu: the Control Center menu is the
/// stack's SidebarComponent (StackSidebarContext); Admin.razor holds no item markup, the stack's layout.css holds no
/// .admin-* classes, sections follow the registry order and the section's pages are the third level.</summary>
public sealed class ControlCenterStackMenuTests
{
    private static string RepoRoot => RepositoryRootLocator.Find();

    private static string AdminRazor => File.ReadAllText(Path.Combine(
        RepoRoot, "plugins", "DashSpec.Plugin.Admin", "Components", "Pages", "Admin.razor"));

    private static string StackLayoutCss => File.ReadAllText(Path.Combine(
        RepoRoot, "plugins", "stack", "DashSpec.Stack.Radzen", "wwwroot", "css", "parts", "layout.css"));

    [Fact]
    public void Menu_is_rendered_by_the_stack_sidebar_role()
    {
        var text = AdminRazor;

        Assert.Contains("StackControls.SidebarComponent", text, StringComparison.Ordinal);
        Assert.Contains("ControlCenterSidebar.Create", text, StringComparison.Ordinal);
        Assert.Contains("Contributors.ControlCenterSections", text, StringComparison.Ordinal);

        // No hand-written item markup: the stack draws the items.
        Assert.DoesNotContain("admin-list-title", text, StringComparison.Ordinal);
        Assert.DoesNotContain("admin-list-desc", text, StringComparison.Ordinal);
        Assert.DoesNotContain("is-active", text, StringComparison.Ordinal);
        Assert.DoesNotContain("<nav", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Control_center_classes_are_not_defined_in_the_stack_css()
    {
        Assert.DoesNotContain(".admin", StackLayoutCss, StringComparison.Ordinal);

        var adminCss = Path.Combine(RepoRoot, "plugins", "DashSpec.Plugin.Admin", "wwwroot", "css", "admin.css");
        Assert.True(File.Exists(adminCss), $"not found: {adminCss}");
        var css = File.ReadAllText(adminCss);
        Assert.Contains(".admin-shell", css, StringComparison.Ordinal);
        Assert.Contains(".admin-data", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".admin-list", css, StringComparison.Ordinal);

        var head = File.ReadAllText(Path.Combine(
            RepoRoot, "plugins", "DashSpec.Plugin.Admin", "Components", "AdminHead.razor"));
        Assert.Contains("_content/DashSpec.Plugin.Admin/css/admin.css", head, StringComparison.Ordinal);
    }

    [Fact]
    public void Sidebar_context_sections_follow_registry_order()
    {
        var registry = new DashSpecContributorRegistry();
        registry.RegisterPlugin(new HostControlCenterPlugin());

        var context = ControlCenterSidebar.Create(
            registry.ControlCenterSections,
            registry.ControlCenterSections[0],
            [],
            null,
            default,
            default,
            default);

        Assert.Equal(
            registry.ControlCenterSections.Select(section => section.Id),
            context.Sections.Select(section => section.Id));
        Assert.Equal(
            registry.ControlCenterSections.Select(section => section.Title),
            context.Sections.Select(section => section.Label!.Value));
        Assert.Equal(registry.ControlCenterSections[0].Id, context.ActiveSectionId);
        Assert.Single(context.Entries);
        Assert.Equal(ControlCenterSidebar.EntryId, context.ActiveEntryId);
        Assert.Equal(ControlCenterSidebar.EntryId, context.Entries[0].Id);
        Assert.Empty(context.Groups);
    }

    [Fact]
    public void Sidebar_context_carries_the_active_sections_pages()
    {
        var sections = new[]
        {
            new ControlCenterSectionDescriptor("p", "my-view", "My view", "Viewer settings", "stdlib/input/my_view.ds"),
            new ControlCenterSectionDescriptor("p", "access", "Access", "Host API key", typeof(ComponentBase)),
        };
        var pages = new[]
        {
            new ReportPageDefinition
            {
                Id = "bar",
                Title = FSharpOption<string>.Some("Столбчатая диаграмма"),
                LayoutBoard = FSharpOption<DashSpec.Modeling.Parse.Layout.LayoutBoardDefinition>.None,
                SectionId = FSharpOption<string>.Some("my_view"),
                ToolbarBoard = FSharpOption<DashSpec.Modeling.Parse.Layout.LayoutBoardDefinition>.None,
                UsageDateDerive = FSharpOption<DashSpec.Modeling.Parse.Card.FilterDeriveDefinition>.None,
                FilterDefaults = FSharpOption<IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>>.None,
                DisplayBindings = FSharpOption<IReadOnlyDictionary<string, string>>.None,
                ScopeFlow = FSharpOption<ScopeFlowDefinition>.None,
            },
        };

        var context = ControlCenterSidebar.Create(sections, sections[0], pages, "bar", default, default, default);

        Assert.Equal(["bar"], context.Pages.Select(page => page.Id));
        Assert.Equal("bar", context.ActivePageId);
        Assert.Equal(["my-view", "access"], context.Sections.Select(section => section.Id));
    }
}

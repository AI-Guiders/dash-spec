using DashSpec.Abstractions.Plugins;
using DashSpec.Abstractions.Viewer;
using DashSpec.Modeling.Parse.Catalog;
using DashSpec.Modeling.Parse.Document;
using DashSpec.Modeling.Parse.Layout;
using DashSpec.Viz;
using Microsoft.AspNetCore.Components;
using Microsoft.FSharp.Core;

namespace DashSpec.Plugin.Admin;

/// <summary>host/control-center/stack-menu, presentation/render-stack/sidebar-menu: the Control Center's
/// <see cref="StackSidebarContext"/> — the same shape a report has. The page itself is the one entry ("Settings");
/// its sections are the registered <see cref="ControlCenterSectionDescriptor"/> list in registry order; the
/// third level is the pages of the active section when that section is a built-in report module (My view).
/// The stack's SidebarComponent draws it — the page holds no menu markup.</summary>
public static class ControlCenterSidebar
{
    public const string EntryId = "settings";

    /// <summary>The one catalog entry of the Control Center: the page itself.</summary>
    public static CatalogEntryDefinition Entry { get; } = new(
        EntryId,
        "Settings",
        string.Empty,
        FSharpOption<string>.None,
        FSharpOption<string>.None,
        FSharpOption<string>.None);

    /// <summary>The sections in registry order: a section is an ordinary report section definition named by its title.</summary>
    public static IReadOnlyList<SectionDefinition> Sections(
        IEnumerable<ControlCenterSectionDescriptor> sections) =>
        sections
            .Select(section => new SectionDefinition(
                section.Id,
                FSharpOption<string>.Some(section.Title),
                [],
                FSharpOption<string>.None,
                FSharpOption<LayoutBoardDefinition>.None))
            .ToArray();

    public static StackSidebarContext Create(
        IReadOnlyList<ControlCenterSectionDescriptor> sections,
        ControlCenterSectionDescriptor? activeSection,
        IReadOnlyList<ReportPageDefinition> pages,
        string? activePageId,
        EventCallback<string> onSelectEntry,
        EventCallback<string> onSelectSection,
        EventCallback<string> onSelectPage) =>
        new()
        {
            Entries = [Entry],
            Groups = [],
            ActiveEntryId = Entry.Id,
            SidebarLabel = Entry.Title,
            Sections = Sections(sections),
            ActiveSectionId = activeSection?.Id,
            Pages = pages,
            ActivePageId = activePageId,
            SectionsMode = ViewerMenuSectionsMode.All,
            CollapseDuplicateSection = false,
            OnSelectEntry = onSelectEntry,
            OnSelectSection = onSelectSection,
            OnSelectPage = onSelectPage,
        };
}

using DashSpec.Execution.Runtime;
using DashSpec.Execution.Parsing;
using DashSpec.Abstractions.Hosting;
using DashSpec.Viz.Platform;
using DashSpec.Viz;

namespace DashSpec.Surface.Blazor.Services.Presentation;

/// <summary>Host wiring for <see cref="DisplayResolution"/> (compiler/resolution/registry).</summary>
internal static class DisplayResolutionHost
{
    public static ResolutionContext CreateContext(
        IDashboardSession session,
        CatalogBootstrap catalog,
        string? activeSectionId = null)
    {
        var document = session.Document;
        var section = ResolveSection(document, activeSectionId);
        var entry = ResolveCatalogEntry(session, catalog.Document);
        return DisplayResolution.InferContext(document, entry, section);
    }

    public static string ResolveReportHeaderTitle(ResolutionContext context) =>
        DisplayResolution.ResolveReportHeaderTitle(context);

    public static CardRenderResult ApplyCardChrome(
        ResolutionContext context,
        CardDefinition card,
        CardRenderResult render,
        FilterDisplayContext? filterDisplay = null,
        IReadOnlyDictionary<string, string>? displayBindings = null)
    {
        var chrome = DisplayResolution.ResolveCardChrome(context, card);
        var title = filterDisplay is null
            ? chrome.Title
            : DisplayTitleResolver.Resolve(chrome.Title, displayBindings, filterDisplay) ?? chrome.Title;
        return render with
        {
            Title = title,
            ShowChromeTitle = chrome.ShowChromeTitle,
        };
    }

    public static string? ResolveDisplayTitle(
        string? template,
        FilterDisplayContext filterDisplay,
        IReadOnlyDictionary<string, string>? displayBindings = null) =>
        DisplayTitleResolver.Resolve(template, displayBindings, filterDisplay);

    public static string ResolveSectionLabel(ResolutionContext context) =>
        DisplayResolution.ResolveSectionLabel(context);

    public static string ResolvePageNavTitle(ReportPageDefinition page) =>
        DisplayResolution.ResolvePageNavTitle(page);

    public static string ResolveFilterLabel(FilterDefinition filter) =>
        DisplayResolution.ResolveFilterLabel(filter);

    public static string ResolveCatalogEntryTitle(CatalogEntryDefinition entry) =>
        DisplayResolution.ResolveCatalogEntryTitle(entry);

    public static string ResolveCatalogGroupTitle(CatalogGroupDefinition group) =>
        DisplayResolution.ResolveCatalogGroupTitle(group);

    private static CatalogEntryDefinition? ResolveCatalogEntry(
        IDashboardSession session,
        DashSpecReportCatalogDocument catalogDocument)
    {
        if (string.IsNullOrWhiteSpace(session.ActiveCatalogEntryId))
        {
            return null;
        }

        return catalogDocument.Entries.FirstOrDefault(entry =>
            string.Equals(entry.Id, session.ActiveCatalogEntryId, StringComparison.OrdinalIgnoreCase));
    }

    private static SectionDefinition? ResolveSection(DashboardDocument document, string? activeSectionId)
    {
        if (document.Sections.Count == 0)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(activeSectionId))
        {
            return document.Sections.FirstOrDefault(section =>
                string.Equals(section.Id, activeSectionId, StringComparison.OrdinalIgnoreCase));
        }

        return document.Sections[0];
    }
}

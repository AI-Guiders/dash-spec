

namespace DashSpec.Execution.Runtime;

internal static class PageAnalyzer
{
    public static void Validate(DashboardDocument document)
    {
        var pages = document.Pages?.Value ?? [];
        if (pages.Count == 0)
        {
            return;
        }

        var duplicatePage = pages
            .GroupBy(
                page => (SectionKey: page.SectionId?.Value?.ToLowerInvariant() ?? "", PageKey: page.Id.ToLowerInvariant()))
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicatePage is not null)
        {
            var sample = duplicatePage.First();
            throw new DashSpecParseException(
                $"Report declares duplicate page id '{sample.Id}'" +
                (string.IsNullOrWhiteSpace(sample.SectionId?.Value) ? "." : $" on section '{sample.SectionId?.Value}'."));
        }

        if (document.Sections.Count == 0)
        {
            ValidateSectionCardsInPages(document.Cards, pages, "report");
            ValidatePageLayouts(document.Cards, pages, document.Layout.Columns);
            return;
        }

        foreach (var section in document.Sections)
        {
            if (!PageSectionScope.SectionDeclaresPages(pages, section.Id, document.Sections.Count))
            {
                continue;
            }

            var sectionPages = PageSectionScope.FilterForSection(pages, section.Id);
            if (sectionPages.Any(page => string.Equals(page.SectionId?.Value, section.Id, StringComparison.OrdinalIgnoreCase)))
            {
                sectionPages = sectionPages
                    .Where(page => string.Equals(page.SectionId?.Value, section.Id, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            var sectionCards = document.Cards
                .Where(card => string.Equals(card.SectionId?.Value, section.Id, StringComparison.OrdinalIgnoreCase))
                .ToList();

            ValidateSectionCardsInPages(sectionCards, sectionPages, section.Id);
            ValidatePageLayouts(sectionCards, sectionPages, document.Layout.Columns);
        }
    }

    private static void ValidateSectionCardsInPages(
        IReadOnlyList<CardDefinition> sectionCards,
        IReadOnlyList<ReportPageDefinition> sectionPages,
        string sectionId)
    {
        var pageIdSet = sectionPages
            .Select(page => page.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var card in sectionCards)
        {
            var pageId = card.PageId?.Value;
            if (string.IsNullOrWhiteSpace(pageId))
            {
                throw new DashSpecParseException(
                    $"Card '{card.Id}' must be inside a page block when section '{sectionId}' declares pages.");
            }

            if (!pageIdSet.Contains(pageId))
            {
                throw new DashSpecParseException(
                    $"Card '{card.Id}' references unknown page '{pageId}' on section '{sectionId}'.");
            }
        }
    }

    private static void ValidatePageLayouts(
        IReadOnlyList<CardDefinition> sectionCards,
        IReadOnlyList<ReportPageDefinition> sectionPages,
        int columns)
    {
        foreach (var page in sectionPages)
        {
            var pageCards = sectionCards
                .Where(card => string.Equals(card.PageId?.Value, page.Id, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (pageCards.Count == 0 || page.LayoutBoard is null)
            {
                continue;
            }

            var placed = SectionLayoutBoardResolver.Resolve(page.LayoutBoard!.Value, pageCards, columns, page.Id);
            if (placed.Count != pageCards.Count)
            {
                var missing = pageCards
                    .Select(card => card.Id)
                    .Where(id => !placed.ContainsKey(id))
                    .ToList();
                throw new DashSpecParseException(
                    $"Page '{page.Id}' layout board omits cards: {string.Join(", ", missing)}.");
            }
        }
    }
}

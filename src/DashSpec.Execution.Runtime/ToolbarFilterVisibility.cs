
namespace DashSpec.Execution.Runtime;

/// <summary>Which dashboard filters appear in the toolbar for the active section/page.</summary>
public static class ToolbarFilterVisibility
{
    public static IReadOnlyList<string> ResolveVisibleFilters(
        DashboardDocument document,
        string? activeSectionId,
        string? activePageId,
        FilterCardBindings filtersToCards)
    {
        var activeCardIds = ResolveActiveCardIds(document, activeSectionId, activePageId);
        var pageToolbar = PageToolbarResolver.ResolveActiveToolbarBoard(
            document,
            activeSectionId,
            activePageId);

        var candidates = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddCandidate(string? name)
        {
            if (string.IsNullOrWhiteSpace(name) || !seen.Add(name))
            {
                return;
            }

            candidates.Add(name);
        }

        foreach (var name in document.DashboardFilters)
        {
            AddCandidate(name);
        }

        if (pageToolbar is not null)
        {
            foreach (var name in pageToolbar.Rows.SelectMany(row => row))
            {
                AddCandidate(name);
            }
        }

        if (activeCardIds.Count == 0)
        {
            return candidates;
        }

        return candidates
            .Where(filterName => filtersToCards.IsBoundToAnyCard(filterName, activeCardIds))
            .ToList();
    }

    internal static HashSet<string> ResolveActiveCardIds(
        DashboardDocument document,
        string? activeSectionId,
        string? activePageId)
    {
        IEnumerable<CardDefinition> cards = document.Cards;

        if (document.Sections.Count > 0 && !string.IsNullOrWhiteSpace(activeSectionId))
        {
            var section = document.Sections.FirstOrDefault(t =>
                string.Equals(t.Id, activeSectionId, StringComparison.OrdinalIgnoreCase));
            if (section is null)
            {
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }

            var sectionCardIds = section.CardIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
            cards = cards.Where(card => sectionCardIds.Contains(card.Id));
        }

        if (!string.IsNullOrWhiteSpace(activePageId))
        {
            cards = cards.Where(card =>
                string.Equals(card.PageId?.Value, activePageId, StringComparison.OrdinalIgnoreCase));
        }

        return cards.Select(card => card.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}

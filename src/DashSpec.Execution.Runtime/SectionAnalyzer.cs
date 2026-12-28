

namespace DashSpec.Execution.Runtime;

internal static class SectionAnalyzer
{
    public static void Validate(DashboardDocument document)
    {
        if (document.Sections.Count == 0)
        {
            return;
        }

        var cardsById = document.Cards.ToDictionary(c => c.Id, StringComparer.OrdinalIgnoreCase);
        var assigned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var section in document.Sections)
        {
            var sectionCards = new List<CardDefinition>();

            foreach (var token in section.CardIds)
            {
                var cardId = CardLayoutRefBridge.Resolve(
                    token,
                    document.Cards,
                    $"Section '{section.Id}' cards");

                if (!cardsById.ContainsKey(cardId))
                {
                    throw new DashSpecParseException(
                        $"Section '{section.Id}' references unknown card '{cardId}'.");
                }

                if (!assigned.Add(cardId))
                {
                    throw new DashSpecParseException(
                        $"Card '{cardId}' is listed in more than one section.");
                }

                sectionCards.Add(cardsById[cardId]);
            }

            ValidateLayoutRefs(section, sectionCards);

            var sectionPages = PageSectionScope.FilterForSection(document.Pages?.Value, section.Id);
            if (PageSectionScope.SectionDeclaresPages(document.Pages?.Value, section.Id, document.Sections.Count))
            {
                if (sectionPages.Any(page => string.Equals(page.SectionId?.Value, section.Id, StringComparison.OrdinalIgnoreCase)))
                {
                    sectionPages = sectionPages
                        .Where(page => string.Equals(page.SectionId?.Value, section.Id, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                }

                foreach (var page in sectionPages)
                {
                    var pageCards = sectionCards
                        .Where(card => string.Equals(card.PageId?.Value, page.Id, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                    if (pageCards.Count == 0 || page.LayoutBoard is null)
                    {
                        continue;
                    }

                    ValidateLayoutBoard(section, pageCards, page.LayoutBoard.Value, document.Layout.Columns);
                }
            }
            else if (section.LayoutBoard?.Value is { } layoutBoard)
            {
                ValidateLayoutBoard(section, sectionCards, layoutBoard, document.Layout.Columns);
            }
        }

        foreach (var card in document.Cards)
        {
            if (string.IsNullOrWhiteSpace(card.SectionId?.Value))
            {
                throw new DashSpecParseException(
                    $"Card '{card.Id}' is not assigned to any section.");
            }
        }
    }

    private static void ValidateLayoutRefs(SectionDefinition section, IReadOnlyList<CardDefinition> sectionCards)
    {
        var refs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var card in sectionCards)
        {
            var layoutRef = card.LayoutRef?.Value;
            if (string.IsNullOrWhiteSpace(layoutRef))
            {
                continue;
            }

            if (!refs.Add(layoutRef))
            {
                throw new DashSpecParseException(
                    $"Section '{section.Id}': duplicate card ref '{layoutRef}'.");
            }
        }
    }

    private static void ValidateLayoutBoard(
        SectionDefinition section,
        IReadOnlyList<CardDefinition> sectionCards,
        LayoutBoardDefinition board,
        int columns)
    {
        var placed = SectionLayoutBoardResolver.Resolve(board, sectionCards, columns, section.Id);

        if (placed.Count != sectionCards.Count)
        {
            var missing = sectionCards
                .Select(c => c.Id)
                .Where(id => !placed.ContainsKey(id))
                .ToList();
            throw new DashSpecParseException(
                $"Section '{section.Id}' layout board omits cards: {string.Join(", ", missing)}.");
        }
    }
}

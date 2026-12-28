using DashSpec.Execution.Runtime;


namespace DashSpec.Execution.Runtime;

/// <summary>Resolved section cards and layout board for placement.</summary>
public sealed record SectionLayoutContext(
    SectionDefinition Section,
    IReadOnlyList<CardDefinition> SectionCards,
    LayoutBoardDefinition? Board,
    int Columns);

/// <summary>
/// Per-section grid placement: bracket board, explicit place, or auto compaction.
/// </summary>
public static class SectionLayoutCompactor
{
    public static SectionLayoutContext ResolveContext(
        DashboardDocument document,
        string sectionId,
        string? activePageId = null)
    {
        var section = document.Sections.Single(t =>
            string.Equals(t.Id, sectionId, StringComparison.OrdinalIgnoreCase));

        var sectionCards = section.CardIds
            .Select(token =>
            {
                var cardId = CardLayoutRefBridge.Resolve(
                    token,
                    document.Cards,
                    $"Section '{section.Id}' cards");
                return document.Cards.Single(c =>
                    string.Equals(c.Id, cardId, StringComparison.OrdinalIgnoreCase));
            })
            .ToList();

        var effectivePageId = activePageId;
        var sectionPages = PageSectionScope.FilterForSection(document.Pages?.Value, sectionId);
        if (string.IsNullOrWhiteSpace(effectivePageId) && sectionPages.Count > 0)
        {
            effectivePageId = sectionPages[0].Id;
        }

        if (!string.IsNullOrWhiteSpace(effectivePageId))
        {
            sectionCards = sectionCards
                .Where(card => string.Equals(card.PageId?.Value, effectivePageId, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        LayoutBoardDefinition? board = section.LayoutBoard?.Value;
        if (!string.IsNullOrWhiteSpace(effectivePageId))
        {
            var page = sectionPages.FirstOrDefault(p =>
                string.Equals(p.Id, effectivePageId, StringComparison.OrdinalIgnoreCase));
            if (page?.LayoutBoard is not null)
            {
                board = page.LayoutBoard.Value;
            }
        }

        return new SectionLayoutContext(section, sectionCards, board, document.Layout.Columns);
    }

    public static SectionLayoutPlan? TryBuildLayoutPlan(SectionLayoutContext context) =>
        context.Board is null
            ? null
            : SectionLayoutPlanner.Plan(context.Board, context.SectionCards, context.Columns, context.Section.Id);

    public static string ResolveCardRef(SectionLayoutContext context, string token) =>
        CardLayoutRefBridge.Resolve(token, context.SectionCards, $"Section '{context.Section.Id}' layout");

    public static IReadOnlyDictionary<string, PlacementDefinition> Compact(
        DashboardDocument document,
        string sectionId,
        SpecLibrary? library = null,
        string? activePageId = null)
    {
        var context = ResolveContext(document, sectionId, activePageId);
        var section = context.Section;
        var sectionCards = context.SectionCards;
        var columns = context.Columns;
        Dictionary<string, PlacementDefinition> result;
        var board = context.Board;

        if (board is not null)
        {
            result = new Dictionary<string, PlacementDefinition>(
                SectionLayoutBoardResolver.Resolve(board, sectionCards, columns, section.Id),
                StringComparer.OrdinalIgnoreCase);
        }
        else
        {
            result = new Dictionary<string, PlacementDefinition>(StringComparer.OrdinalIgnoreCase);
            var occupied = new List<RowSlot>();

            foreach (var card in sectionCards)
            {
                var kind = DiagramKindRegistry.Resolve(
                    CardResolver.ResolveKind(card, library, document.DashboardFilters));
                var placement = card.Placement?.Value ?? PlacementDefaults.ForFamily(kind.DataFamily, columns);
                var row = placement.Row > 0 ? placement.Row : 1;
                var col = placement.Col > 0 ? placement.Col : 1;
                var span = Math.Min(placement.Span, columns);

                while (Overlaps(row, col, span, occupied))
                {
                    row++;
                }

                result[card.Id] = new PlacementDefinition(row, col, span);
                occupied.Add(new RowSlot(row, col, col + span - 1));
            }

            return result;
        }

        LayoutPlacementResolution.ApplyExplicitPlacementOverrides(sectionCards, result);

        return result;
    }

    private static bool Overlaps(int row, int col, int span, IReadOnlyList<RowSlot> occupied)
    {
        var end = col + span - 1;
        foreach (var slot in occupied)
        {
            if (slot.Row != row)
            {
                continue;
            }

            if (col <= slot.ColEnd && end >= slot.ColStart)
            {
                return true;
            }
        }

        return false;
    }

    private readonly record struct RowSlot(int Row, int ColStart, int ColEnd);
}

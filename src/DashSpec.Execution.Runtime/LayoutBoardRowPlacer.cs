
using DashSpec.Modeling.Parse.Layout;

namespace DashSpec.Execution.Runtime;

/// <summary>Maps one bracket board row to grid placements (presentation/layout/card-ref-and-layout-board, presentation/layout/board-weights-and-filter-place weights).</summary>
public static class LayoutBoardRowPlacer
{
    public static void PlaceRow(
        IReadOnlyList<string> row,
        int gridRow,
        int columns,
        string context,
        Func<string, string> resolveToken,
        IDictionary<string, PlacementDefinition> result)
    {
        PlaceRow(
            row,
            gridRow,
            columns,
            context,
            token => new LayoutBoardRefTarget(LayoutBoardRefKind.Card, resolveToken(token)),
            (target, placement, cards, _, _) =>
            {
                if (target.Kind != LayoutBoardRefKind.Card)
                {
                    throw new DashSpecParseException(
                        $"{context}: row {gridRow} references nest '{target.Id}' but nest cells require SectionLayoutPlanner.");
                }

                if (!cards.TryAdd(target.Id, placement))
                {
                    throw new DashSpecParseException(
                        $"{context}: '{target.Id}' appears more than once in the layout board.");
                }
            },
            result,
            EmptyNestPlacements,
            EmptyNestDefinitions);
    }

    private static readonly Dictionary<string, LayoutNestPlacement> EmptyNestPlacements = new(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, LayoutBoardNestDefinition> EmptyNestDefinitions = new(StringComparer.OrdinalIgnoreCase);

    public static void PlaceRow(
        IReadOnlyList<string> row,
        int gridRow,
        int columns,
        string context,
        Func<string, LayoutBoardRefTarget> resolveTarget,
        Action<LayoutBoardRefTarget, PlacementDefinition, IDictionary<string, PlacementDefinition>, IDictionary<string, LayoutNestPlacement>, IReadOnlyDictionary<string, LayoutBoardNestDefinition>> assignCell,
        IDictionary<string, PlacementDefinition> cardPlacements,
        IDictionary<string, LayoutNestPlacement> nestPlacements,
        IReadOnlyDictionary<string, LayoutBoardNestDefinition> nestDefinitions)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(resolveTarget);
        ArgumentNullException.ThrowIfNull(assignCell);
        ArgumentNullException.ThrowIfNull(cardPlacements);
        ArgumentNullException.ThrowIfNull(nestPlacements);
        ArgumentNullException.ThrowIfNull(nestDefinitions);
        if (columns <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(columns));
        }

        if (row.Count == 0)
        {
            throw new DashSpecParseException($"{context}: row {gridRow} is empty.");
        }

        if (row.Count == 1)
        {
            var (refToken, _) = LayoutBoardCellParser.parseCell(row[0], context, gridRow);
            if (refToken == "[]")
            {
                // A lone rubber cell is a full-width gap — nothing to place.
                return;
            }

            var target = resolveTarget(refToken);
            var placement = new PlacementDefinition(gridRow, 1, columns);
            assignCell(target, placement, cardPlacements, nestPlacements, nestDefinitions);
            return;
        }

        var cells = row
            .Select(token =>
            {
                var (refToken, weight) = LayoutBoardCellParser.parseCell(token, context, gridRow);
                return (RefToken: refToken, Weight: weight);
            })
            .ToList();
        var totalWeight = cells.Sum(cell => cell.Weight);
        if (totalWeight <= 0)
        {
            throw new DashSpecParseException($"{context}: row {gridRow} has invalid weights.");
        }

        var col = 1;
        var allocated = 0;
        for (var cellIndex = 0; cellIndex < cells.Count; cellIndex++)
        {
            var span = cellIndex == cells.Count - 1
                ? columns - allocated
                : columns * cells[cellIndex].Weight / totalWeight;
            if (span <= 0)
            {
                throw new DashSpecParseException(
                    $"{context}: row {gridRow} weight distribution yields zero-width cell.");
            }

            // Rubber cell (shell semantics, [presentation/layout/assembled-slot-plane, slot-plane.cell-model-star-sizing]): consumes its weight's share of
            // the row, places nothing — the gap between the placed neighbours.
            if (cells[cellIndex].RefToken != "[]")
            {
                var target = resolveTarget(cells[cellIndex].RefToken);
                var placement = new PlacementDefinition(gridRow, col, span);
                assignCell(target, placement, cardPlacements, nestPlacements, nestDefinitions);
            }

            col += span;
            allocated += span;
        }
    }
}

using DashSpec.Modeling.Parse.Layout;

namespace DashSpec.Execution.Runtime;

/// <summary>The expanded card interior board and whether its legend token was written by the author.</summary>
internal sealed record PreparedInteriorBoard(LayoutBoardDefinition Board, bool AuthoredLegend);

/// <summary>Card interior grid: diagram slots + local filters from bracket board (and the synthesized legend slot).</summary>
public static class CardInteriorLayoutCompactor
{
    public static IReadOnlyDictionary<string, PlacementDefinition> Compact(
        CardDefinition card,
        IReadOnlyList<FilterDefinition> filters,
        int columns,
        LegendSlotSpec? legend = null)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(filters);
        if (columns <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(columns));
        }

        legend ??= LegendSlotSpec.Resolve(card, library: null);
        var prepared = PrepareInteriorBoard(card, legend, columns);
        var context = $"Card '{card.Id}' interior";
        var placements = LayoutBoardPlacer.Resolve(
            prepared.Board,
            columns,
            context,
            token => CardInteriorSlotResolver.Resolve(token, card, filters));

        ValidateCoverage(card, placements, context, legend);
        return placements;
    }

    internal static PreparedInteriorBoard PrepareInteriorBoard(
        CardDefinition card,
        LegendSlotSpec legend,
        int columns)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(legend);
        if (columns <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(columns));
        }

        var rawBoard = card.InteriorBoard?.Value ?? CardInteriorLayoutDefaults.Synthesize(card);
        var primarySlotRef = CardDiagramSlotCatalog.ResolvePrimarySlotRef(card);
        var primaryToken = string.Equals(primarySlotRef, CardInteriorSlots.Diagram, StringComparison.Ordinal)
            ? "diagram"
            : primarySlotRef;
        var board = DashSpec.Modeling.Parse.Layout.LayoutProjector.expandCardRoleTokens(
            card.LocalFilters,
            primaryToken,
            rawBoard);
        var authoredLegend = LegendSlotLayout.ContainsToken(board);
        if (authoredLegend)
        {
            if (legend.IsHidden)
            {
                throw new DashSpecParseException(
                    $"Card '{card.Id}': layout names slot '{CardInteriorSlots.Legend}' but legend = hidden.");
            }

            if (!legend.IsVisible)
            {
                throw new DashSpecParseException(
                    $"Card '{card.Id}': layout names slot '{CardInteriorSlots.Legend}' but the card has no legend.");
            }
        }
        else if (legend.IsVisible)
        {
            board = LegendSlotLayout.Apply(board, legend.Side, primaryToken, columns);
        }

        return new PreparedInteriorBoard(board, authoredLegend);
    }

    private static void ValidateCoverage(
        CardDefinition card,
        IReadOnlyDictionary<string, PlacementDefinition> placements,
        string context,
        LegendSlotSpec legend)
    {
        var slots = CardDiagramSlotCatalog.ResolveSlots(card);
        foreach (var slotRef in slots.Keys)
        {
            if (!placements.ContainsKey(slotRef))
            {
                var token = string.Equals(slotRef, CardInteriorSlots.Diagram, StringComparison.Ordinal)
                    ? "diagram"
                    : slotRef;
                throw new DashSpecParseException(
                    $"{context}: layout board must include diagram slot '{token}'.");
            }
        }

        if (legend.IsVisible && !placements.ContainsKey(CardInteriorSlots.Legend))
        {
            throw new DashSpecParseException(
                $"{context}: layout board must include legend slot '{CardInteriorSlots.Legend}'.");
        }

        var allowed = new HashSet<string>(card.LocalFilters, StringComparer.OrdinalIgnoreCase);
        foreach (var slotRef in slots.Keys)
        {
            allowed.Add(slotRef);
        }

        if (legend.IsVisible)
        {
            allowed.Add(CardInteriorSlots.Legend);
        }

        foreach (var slot in placements.Keys)
        {
            if (!allowed.Contains(slot))
            {
                throw new DashSpecParseException(
                    $"{context}: layout token resolves to unknown slot '{slot}'.");
            }
        }
    }
}


namespace DashSpec.Execution.Runtime;

/// <summary>Card grid placement precedence (compiler/resolution/registry, Registry v1 — layout geometry; presentation/layout/card-ref-and-layout-board).</summary>
public static class LayoutPlacementResolution
{
    /// <summary>Explicit <c>place</c> on card overrides layout board placement.</summary>
    public static PlacementDefinition ResolveCardPlacement(
        CardDefinition card,
        IReadOnlyDictionary<string, PlacementDefinition> boardPlacements)
    {
        if (card.Placement?.Value is { } placement)
        {
            return placement;
        }

        if (boardPlacements.TryGetValue(card.Id, out var boardPlacement))
        {
            return boardPlacement;
        }

        throw new KeyNotFoundException(
            $"Card '{card.Id}' has no placement on the layout board and no explicit place block.");
    }

    public static void ApplyExplicitPlacementOverrides(
        IEnumerable<CardDefinition> cards,
        IDictionary<string, PlacementDefinition> boardPlacements)
    {
        foreach (var card in cards)
        {
            if (card.Placement?.Value is { } placement)
            {
                boardPlacements[card.Id] = placement;
            }
        }
    }

    /// <summary>Explicit <c>place</c> on filter overrides toolbar board placement (presentation/layout/board-weights-and-filter-place).</summary>
    public static void ApplyFilterPlacementOverrides(
        IEnumerable<FilterDefinition> filters,
        IDictionary<string, PlacementDefinition> toolbarPlacements)
    {
        foreach (var filter in filters)
        {
            if (filter.Placement is { } placement)
            {
                toolbarPlacements[filter.Name] = placement.Value;
            }
        }
    }
}

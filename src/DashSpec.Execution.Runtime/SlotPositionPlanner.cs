using Microsoft.FSharp.Core;

namespace DashSpec.Execution.Runtime;

/// <summary>
/// The card with the viewer's side chosen for each slot role (presentation/layout/slot-position-by-viewer):
/// the author's interior board, or the synthesized one, with every slot that carries a role re-seated.
/// Returns null when nothing is chosen for the roles the card has, so the plane's own interior stays.
/// </summary>
public static class SlotPositionPlanner
{
    public static CardDefinition? Reseat(CardDefinition card, Func<string, SlotSide?> sideOfRole)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(sideOfRole);

        var roleSlots = card.DiagramSlots
            .Select(pair => (SlotRef: pair.Key, Role: OptionModule.ToObj(pair.Value.Role)))
            .Where(slot => slot.Role is not null && sideOfRole(slot.Role) is not null)
            .ToList();
        if (roleSlots.Count == 0)
        {
            return null;
        }

        var primarySlot = CardDiagramSlotCatalog.ResolvePrimarySlotRef(card);
        var primary = primarySlot == CardInteriorSlots.Diagram ? "diagram" : primarySlot;
        var board = card.InteriorBoard?.Value ?? CardInteriorLayoutDefaults.Synthesize(card);
        var moved = board;
        foreach (var (slotRef, role) in roleSlots)
        {
            var token = slotRef == CardInteriorSlots.Diagram ? "diagram" : slotRef;
            moved = SlotPosition.Apply(moved, primary, token, sideOfRole(role!)!.Value);
        }

        return ReferenceEquals(moved, board)
            ? null
            : card.WithInteriorBoard(FSharpOption<DashSpec.Modeling.Parse.Layout.LayoutBoardDefinition>.Some(moved));
    }
}

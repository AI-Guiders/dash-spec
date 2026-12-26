using Microsoft.FSharp.Core;

namespace DashSpec.Execution.Runtime;

/// <summary>
/// The side a role slot stands on in a card's own board — what the viewer sees until they choose another side.
/// </summary>
public static class SlotPositionCurrent
{
    public static SlotSide? Resolve(CardDefinition card, string role)
    {
        ArgumentNullException.ThrowIfNull(card);

        var roleSlot = card.DiagramSlots
            .FirstOrDefault(pair => string.Equals(OptionModule.ToObj(pair.Value.Role), role, StringComparison.OrdinalIgnoreCase));
        if (roleSlot.Key is null)
        {
            return null;
        }

        var primaryRef = CardDiagramSlotCatalog.ResolvePrimarySlotRef(card);
        var primary = string.Equals(primaryRef, CardInteriorSlots.Diagram, StringComparison.Ordinal) ? "diagram" : primaryRef;
        var slot = string.Equals(roleSlot.Key, CardInteriorSlots.Diagram, StringComparison.Ordinal) ? "diagram" : roleSlot.Key;
        var board = card.InteriorBoard?.Value ?? CardInteriorLayoutDefaults.Synthesize(card);
        var rows = board.Entries.OfType<LayoutBoardEntry.CardRow>().Select(row => row.Item).ToList();

        var primaryAt = Find(rows, primary, allowAtPrimary: true);
        var slotAt = Find(rows, slot, allowAtPrimary: false);
        if (primaryAt is not { } anchor || slotAt is not { } placed)
        {
            return null;
        }

        if (placed.Row == anchor.Row)
        {
            return placed.Column < anchor.Column ? SlotSide.Left : SlotSide.Right;
        }

        return placed.Row < anchor.Row ? SlotSide.Top : SlotSide.Bottom;
    }

    private static (int Row, int Column)? Find(IReadOnlyList<IReadOnlyList<string>> rows, string token, bool allowAtPrimary)
    {
        for (var row = 0; row < rows.Count; row++)
        {
            for (var column = 0; column < rows[row].Count; column++)
            {
                var cell = rows[row][column];
                var separator = cell.IndexOf(':');
                var name = separator < 0 ? cell : cell[..separator];
                if (string.Equals(name, token, StringComparison.OrdinalIgnoreCase) ||
                    (allowAtPrimary && string.Equals(name, "@primary", StringComparison.OrdinalIgnoreCase)))
                {
                    return (row, column);
                }
            }
        }

        return null;
    }
}

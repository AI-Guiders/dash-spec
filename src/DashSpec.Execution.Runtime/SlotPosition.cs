using DashSpec.Modeling.Parse.Layout;

namespace DashSpec.Execution.Runtime;

/// <summary>The side of the primary slot a role slot stands on (presentation/layout/slot-position-by-viewer).</summary>
public enum SlotSide
{
    Left,
    Right,
    Top,
    Bottom,
}

/// <summary>
/// Re-seats one slot of a card's interior board beside the primary slot. Left and right keep the slot in the
/// primary's row with its own weight; top and bottom give it a row of its own. The slots' data is not touched.
/// </summary>
public static class SlotPosition
{
    public static SlotSide? ParseSide(string? word) => word?.Trim().ToLowerInvariant() switch
    {
        "left" => SlotSide.Left,
        "right" => SlotSide.Right,
        "top" => SlotSide.Top,
        "bottom" => SlotSide.Bottom,
        _ => null,
    };

    public static LayoutBoardDefinition Apply(LayoutBoardDefinition board, string primary, string slot, SlotSide side)
    {
        ArgumentNullException.ThrowIfNull(board);

        var rows = board.Entries.OfType<LayoutBoardEntry.CardRow>().Select(r => r.Item.ToList()).ToList();
        if (rows.Count != board.Entries.Count)
        {
            return board;
        }

        var from = rows.FindIndex(row => row.Any(cell => Names(cell, slot)));
        var anchor = rows.FindIndex(row => row.Any(cell => Names(cell, primary) || Names(cell, "@primary")));
        if (from < 0 || anchor < 0)
        {
            return board;
        }

        var moved = rows[from].First(cell => Names(cell, slot));
        var primaryCell = rows[anchor].First(cell => Names(cell, primary) || Names(cell, "@primary"));
        rows[from].Remove(moved);

        switch (side)
        {
            case SlotSide.Left:
            case SlotSide.Right:
                var at = rows[anchor].IndexOf(primaryCell);
                rows[anchor].Insert(side == SlotSide.Left ? at : at + 1, moved);
                break;
            default:
                var row = rows[anchor];
                var index = rows.IndexOf(row);
                rows.Insert(side == SlotSide.Top ? index : index + 1, [Bare(moved)]);
                break;
        }

        rows.RemoveAll(row => row.Count == 0);
        return LayoutBoardDefinition.FromCardRows([.. rows.Select(r => (IReadOnlyList<string>)r)]);
    }

    private static bool Names(string cell, string slot)
    {
        var separator = cell.IndexOf(':');
        var name = separator < 0 ? cell : cell[..separator];
        return string.Equals(name, slot, StringComparison.OrdinalIgnoreCase);
    }

    private static string Bare(string cell)
    {
        var separator = cell.IndexOf(':');
        return separator < 0 ? cell : cell[..separator];
    }
}

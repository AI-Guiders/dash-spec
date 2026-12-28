using Microsoft.FSharp.Core;
using DashSpec.Modeling.Parse.Layout;

namespace DashSpec.Execution.Runtime;

/// <summary>Whether a card has a legend slot at all, and whether its word hides it (presentation/card-interior/legend-slot).</summary>
public enum LegendSlotState
{
    Absent,
    Hidden,
    Visible,
}

/// <summary>The legend word, side and row shape in effect for a card (presentation/card-interior/legend-slot).</summary>
public sealed record LegendSlotSpec(LegendSlotState State, SlotSide Side, string Shape)
{
    public const string TableShape = "table";

    public bool IsVisible => State == LegendSlotState.Visible;

    public bool IsHidden => State == LegendSlotState.Hidden;

    public static LegendSlotSpec Resolve(
        CardDefinition card,
        SpecLibrary? library,
        string? resolvedKind = null,
        IReadOnlyList<string>? dashboardFilters = null)
    {
        ArgumentNullException.ThrowIfNull(card);

        var kind = resolvedKind;
        if (string.IsNullOrWhiteSpace(kind))
        {
            if (library is not null)
            {
                kind = CardResolver.ResolveKind(card, library, dashboardFilters ?? []);
            }
            else if (!string.IsNullOrWhiteSpace(card.Diagram.Kind) &&
                     (card.Diagram.UsePreset is null || !FSharpOption<string>.get_IsSome(card.Diagram.UsePreset)))
            {
                kind = card.Diagram.Kind;
            }
            else
            {
                // A diagram preset cannot be resolved without the library (validation pass before
                // the document library loads): the plane is planned later with the library.
                return new LegendSlotSpec(LegendSlotState.Absent, SlotSide.Bottom, TableShape);
            }
        }

        var family = DiagramKindRegistry.Resolve(kind).DataFamily;
        var legendWord = PresentationResolver.Resolve(card, library).Properties
            .TryGetValue("legend", out var raw)
            ? raw.Trim().ToLowerInvariant()
            : null;
        var hidden = legendWord is "hidden" or "none";
        var side = SlotPosition.ParseSide(legendWord) ?? SlotSide.Bottom;
        var shape = card.Legend is not null &&
                    FSharpOption<LegendDefinition>.get_IsSome(card.Legend) &&
                    card.Legend.Value.Shape is not null &&
                    FSharpOption<string>.get_IsSome(card.Legend.Value.Shape) &&
                    !string.IsNullOrWhiteSpace(card.Legend.Value.Shape.Value)
            ? card.Legend.Value.Shape.Value.Trim().ToLowerInvariant()
            : TableShape;
        if (!string.Equals(shape, TableShape, StringComparison.Ordinal))
        {
            throw new DashSpecParseException(
                $"Card '{card.Id}': legend shape '{shape}' is not known; use {TableShape}.");
        }

        if (string.Equals(family, DataFamilyIds.Chart, StringComparison.OrdinalIgnoreCase))
        {
            return new LegendSlotSpec(hidden ? LegendSlotState.Hidden : LegendSlotState.Visible, side, shape);
        }

        if (string.Equals(family, DataFamilyIds.Matrix, StringComparison.OrdinalIgnoreCase))
        {
            var legend = card.Legend is not null && FSharpOption<LegendDefinition>.get_IsSome(card.Legend)
                ? card.Legend.Value
                : null;
            var shows = legend is not null &&
                        !(legend.Show is not null &&
                          FSharpOption<bool>.get_IsSome(legend.Show) &&
                          !legend.Show.Value) &&
                        (HasText(legend.MinLabel) || HasText(legend.MaxLabel));
            if (!shows)
            {
                return new LegendSlotSpec(LegendSlotState.Absent, side, shape);
            }

            return new LegendSlotSpec(hidden ? LegendSlotState.Hidden : LegendSlotState.Visible, side, shape);
        }

        return new LegendSlotSpec(LegendSlotState.Absent, side, shape);
    }

    private static bool HasText(FSharpOption<string>? value) =>
        value is not null && FSharpOption<string>.get_IsSome(value) && !string.IsNullOrWhiteSpace(value.Value);
}

/// <summary>
/// Places the legend slot in a card interior board (presentation/card-interior/legend-slot):
/// the author's token wins; without one the token <c>legend</c> puts the slot on a full-width row
/// (top/bottom) or as a three-track column in the first diagram row (left/right).
/// </summary>
public static class LegendSlotLayout
{
    public const int ColumnTracks = 3;

    public static bool ContainsToken(LayoutBoardDefinition board)
    {
        ArgumentNullException.ThrowIfNull(board);
        return ContainsToken(board.Entries);
    }

    private static bool ContainsToken(IReadOnlyList<LayoutBoardEntry> entries)
    {
        foreach (var entry in entries)
        {
            switch (entry)
            {
                case LayoutBoardEntry.CardRow row when row.Item.Any(NamesLegend):
                    return true;
                case LayoutBoardEntry.GroupRow group when ContainsToken(group.Item.Rows):
                    return true;
                case LayoutBoardEntry.NestRow nest when ContainsToken(nest.Item.Rows):
                    return true;
            }
        }

        return false;
    }

    private static bool ContainsToken(IReadOnlyList<IReadOnlyList<string>> rows) =>
        rows.Any(row => row.Any(NamesLegend));

    /// <summary>Removes the author's legend token from the board (a viewer layer hides the legend without an authoring error).</summary>
    public static LayoutBoardDefinition RemoveToken(LayoutBoardDefinition board)
    {
        ArgumentNullException.ThrowIfNull(board);

        static IReadOnlyList<LayoutBoardEntry> Strip(IReadOnlyList<LayoutBoardEntry> entries)
        {
            var result = new List<LayoutBoardEntry>();
            foreach (var entry in entries)
            {
                switch (entry)
                {
                    case LayoutBoardEntry.CardRow row:
                        var cells = row.Item.Where(cell => !NamesLegend(cell)).ToList();
                        if (cells.Count > 0)
                        {
                            result.Add(LayoutBoardEntry.NewCardRow(cells));
                        }

                        break;
                    case LayoutBoardEntry.GroupRow group:
                        var groupCells = group.Item.Rows
                            .Select(row => row.Where(cell => !NamesLegend(cell)).ToList())
                            .Where(row => row.Count > 0)
                            .Select(row => (IReadOnlyList<string>)row)
                            .ToList();
                        if (groupCells.Count > 0)
                        {
                            result.Add(LayoutBoardEntry.NewGroupRow(new LayoutBoardGroupDefinition
                            {
                                Id = group.Item.Id,
                                Title = group.Item.Title,
                                Rows = groupCells,
                            }));
                        }

                        break;
                    case LayoutBoardEntry.NestRow nest:
                        var nestCells = nest.Item.Rows
                            .Select(row => row.Where(cell => !NamesLegend(cell)).ToList())
                            .Where(row => row.Count > 0)
                            .Select(row => (IReadOnlyList<string>)row)
                            .ToList();
                        if (nestCells.Count > 0)
                        {
                            result.Add(LayoutBoardEntry.NewNestRow(new LayoutBoardNestDefinition
                            {
                                Id = nest.Item.Id,
                                Rows = nestCells,
                            }));
                        }

                        break;
                }
            }

            return result;
        }

        return new LayoutBoardDefinition
        {
            Entries = Strip(board.Entries),
            ModuleScope = board.ModuleScope,
            GridColumns = board.GridColumns,
            MidEntries = board.MidEntries is not null &&
                         FSharpOption<IReadOnlyList<LayoutBoardEntry>>.get_IsSome(board.MidEntries)
                ? FSharpOption<IReadOnlyList<LayoutBoardEntry>>.Some(Strip(board.MidEntries.Value))
                : board.MidEntries,
            NarrowEntries = board.NarrowEntries is not null &&
                            FSharpOption<IReadOnlyList<LayoutBoardEntry>>.get_IsSome(board.NarrowEntries)
                ? FSharpOption<IReadOnlyList<LayoutBoardEntry>>.Some(Strip(board.NarrowEntries.Value))
                : board.NarrowEntries,
        };
    }

    public static LayoutBoardDefinition Apply(
        LayoutBoardDefinition board,
        SlotSide side,
        string primaryToken,
        int columns)
    {
        ArgumentNullException.ThrowIfNull(board);
        if (columns <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(columns));
        }

        return new LayoutBoardDefinition
        {
            Entries = TransformEntries(board.Entries, side, primaryToken, columns),
            ModuleScope = board.ModuleScope,
            GridColumns = board.GridColumns,
            MidEntries = board.MidEntries is not null &&
                         FSharpOption<IReadOnlyList<LayoutBoardEntry>>.get_IsSome(board.MidEntries)
                ? FSharpOption<IReadOnlyList<LayoutBoardEntry>>.Some(
                    TransformEntries(board.MidEntries.Value, side, primaryToken, columns))
                : board.MidEntries,
            NarrowEntries = board.NarrowEntries is not null &&
                            FSharpOption<IReadOnlyList<LayoutBoardEntry>>.get_IsSome(board.NarrowEntries)
                ? FSharpOption<IReadOnlyList<LayoutBoardEntry>>.Some(
                    TransformEntries(board.NarrowEntries.Value, side, primaryToken, columns))
                : board.NarrowEntries,
        };
    }

    private static IReadOnlyList<LayoutBoardEntry> TransformEntries(
        IReadOnlyList<LayoutBoardEntry> entries,
        SlotSide side,
        string primaryToken,
        int columns)
    {
        var result = entries.ToList();
        if (side is SlotSide.Top or SlotSide.Bottom)
        {
            var legendRow = LayoutBoardEntry.NewCardRow([CardInteriorSlots.Legend]);
            if (side == SlotSide.Top)
            {
                result.Insert(0, legendRow);
            }
            else
            {
                result.Add(legendRow);
            }

            return result;
        }

        var targetIndex = FindFirstDiagramRow(result, primaryToken);
        if (targetIndex < 0)
        {
            result.Add(LayoutBoardEntry.NewCardRow([CardInteriorSlots.Legend]));
            return result;
        }

        var row = ((LayoutBoardEntry.CardRow)result[targetIndex]).Item;
        var cells = row
            .Select(cell => LayoutBoardCellParser.parseCell(cell, "Card interior legend placement", 1))
            .Select(parsed => (Role: parsed.Item1, Weight: parsed.Item2))
            .ToList();
        var legendTracks = Math.Clamp(columns / 4, 1, Math.Max(columns - cells.Count, 1));
        var remaining = Math.Max(columns - legendTracks, 1);
        var spans = RowListPlan.AllocateTracks(
            cells.Select(cell => cell.Weight).ToList(),
            remaining,
            $"Card interior row with legend");
        var placed = new List<string>(cells.Count + 1);
        if (side == SlotSide.Left)
        {
            placed.Add(LayoutBoardCellParser.formatCell(CardInteriorSlots.Legend, legendTracks));
        }

        for (var i = 0; i < cells.Count; i++)
        {
            placed.Add(LayoutBoardCellParser.formatCell(cells[i].Role, spans[i]));
        }

        if (side == SlotSide.Right)
        {
            placed.Add(LayoutBoardCellParser.formatCell(CardInteriorSlots.Legend, legendTracks));
        }

        result[targetIndex] = LayoutBoardEntry.NewCardRow(placed);
        return result;
    }

    private static int FindFirstDiagramRow(IReadOnlyList<LayoutBoardEntry> entries, string primaryToken)
    {
        var firstCardRow = -1;
        for (var i = 0; i < entries.Count; i++)
        {
            if (entries[i] is not LayoutBoardEntry.CardRow row)
            {
                continue;
            }

            if (firstCardRow < 0)
            {
                firstCardRow = i;
            }

            if (row.Item.Any(cell =>
                    Names(cell, primaryToken) ||
                    Names(cell, "diagram") ||
                    Names(cell, "@primary")))
            {
                return i;
            }
        }

        return firstCardRow;
    }

    private static bool NamesLegend(string cell) => Names(cell, CardInteriorSlots.Legend);

    private static bool Names(string cell, string token) =>
        string.Equals(LayoutBoardCellParser.refToken(cell), token, StringComparison.OrdinalIgnoreCase);
}

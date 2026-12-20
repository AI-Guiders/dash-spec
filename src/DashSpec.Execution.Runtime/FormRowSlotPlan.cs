using DashSpec.Modeling.Parse.Layout;

namespace DashSpec.Execution.Runtime;

/// <summary>
/// Placement of one form field row across viewport classes (presentation/layout/form-field-slots):
/// in <c>table</c> shape the row is two proportional slots (<c>| Label | Control |</c>) on Wide/Mid and
/// stacks vertically on Narrow; in <c>list</c> shape the control carries its own caption across the row.
/// </summary>
public sealed record FormRowSlot(
    PlacementVariants? LabelPlacement,
    PlacementVariants ControlPlacement,
    PlacementVariants? RejectedPlacement);

public static class FormRowSlotPlan
{
    public const int GridColumns = 12;
    public const int TableLabelSpan = 5;
    public const int TableControlSpan = 7;

    public static IReadOnlyList<FormRowSlot> Plan(IReadOnlyList<bool> rejectedRows, bool tableShape)
    {
        ArgumentNullException.ThrowIfNull(rejectedRows);
        if (rejectedRows.Count == 0)
        {
            return [];
        }

        var slots = new List<FormRowSlot>(rejectedRows.Count);
        var wideRow = 0;
        var narrowRow = 0;

        foreach (var hasRejected in rejectedRows)
        {
            PlacementVariants? labelPlacement;
            PlacementVariants controlPlacement;

            if (tableShape)
            {
                wideRow++;
                var labelNarrowRow = ++narrowRow;
                var controlNarrowRow = ++narrowRow;

                var wideLabel = new PlacementDefinition(wideRow, 1, TableLabelSpan);
                labelPlacement = new PlacementVariants
                {
                    Wide = wideLabel,
                    Mid = wideLabel,
                    Narrow = new PlacementDefinition(labelNarrowRow, 1, 1),
                };

                var wideControl = new PlacementDefinition(wideRow, TableLabelSpan + 1, TableControlSpan);
                controlPlacement = new PlacementVariants
                {
                    Wide = wideControl,
                    Mid = wideControl,
                    Narrow = new PlacementDefinition(controlNarrowRow, 1, 1),
                };
            }
            else
            {
                wideRow++;
                narrowRow++;
                labelPlacement = null;

                var wideFull = new PlacementDefinition(wideRow, 1, GridColumns);
                controlPlacement = new PlacementVariants
                {
                    Wide = wideFull,
                    Mid = wideFull,
                    Narrow = new PlacementDefinition(narrowRow, 1, 1),
                };
            }

            PlacementVariants? rejectedPlacement = null;
            if (hasRejected)
            {
                wideRow++;
                narrowRow++;
                var wideRejected = new PlacementDefinition(wideRow, 1, GridColumns);
                rejectedPlacement = new PlacementVariants
                {
                    Wide = wideRejected,
                    Mid = wideRejected,
                    Narrow = new PlacementDefinition(narrowRow, 1, 1),
                };
            }

            slots.Add(new FormRowSlot(labelPlacement, controlPlacement, rejectedPlacement));
        }

        return slots;
    }
}

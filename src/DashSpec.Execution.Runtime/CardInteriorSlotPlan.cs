
namespace DashSpec.Execution.Runtime;

/// <summary>Card-interior slot plan (presentation/layout/unified-slot-plane, migration phase M1); delegates to <see cref="LayoutSlotEngine"/>.</summary>
public static class CardInteriorSlotPlan
{
    public static IReadOnlyList<LayoutSlotDescriptor> Plan(
        IReadOnlyDictionary<string, PlacementDefinition>? interiorPlacements,
        IReadOnlyList<string>? localFilters,
        IReadOnlyCollection<string>? secondaryDiagramSlotRefs) =>
        LayoutSlotEngine.PlanCardInterior(interiorPlacements, localFilters, secondaryDiagramSlotRefs);
}

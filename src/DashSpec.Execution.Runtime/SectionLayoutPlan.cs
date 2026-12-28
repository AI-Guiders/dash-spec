
namespace DashSpec.Execution.Runtime;

/// <summary>Resolved placements for a section layout board including optional card groups (presentation/layout/card-groups).</summary>
public sealed record SectionLayoutPlan(
    IReadOnlyList<LayoutBoardEntry> Entries,
    IReadOnlyDictionary<string, PlacementDefinition> TopLevelPlacements,
    IReadOnlyDictionary<string, LayoutGroupPlacement> Groups,
    IReadOnlyDictionary<string, LayoutNestPlacement> Nests,
    IReadOnlyDictionary<string, PlacementDefinition> AllCardPlacements);

/// <summary>Outer grid row wrapper with inner card placements.</summary>
public sealed record LayoutGroupPlacement(
    string Id,
    string? Title,
    int OuterRow,
    IReadOnlyDictionary<string, PlacementDefinition> InnerPlacements);

/// <summary>Nested grid inside one bracket cell (presentation/layout/board-nest).</summary>
public sealed record LayoutNestPlacement(
    string Id,
    PlacementDefinition OuterPlacement,
    IReadOnlyList<IReadOnlyList<string>> Rows,
    IReadOnlyDictionary<string, PlacementDefinition> InnerPlacements);

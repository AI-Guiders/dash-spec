
namespace DashSpec.Execution.Runtime;

/// <summary>Maps section layout board rows to grid placements on the dashboard column count.</summary>
public static class SectionLayoutBoardResolver
{
    public static IReadOnlyDictionary<string, PlacementDefinition> Resolve(
        LayoutBoardDefinition board,
        IReadOnlyList<CardDefinition> sectionCards,
        int columns,
        string sectionId)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(sectionCards);
        if (columns <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(columns));
        }

        var plan = SectionLayoutPlanner.Plan(board, sectionCards, columns, sectionId);
        return plan.AllCardPlacements;
    }
}

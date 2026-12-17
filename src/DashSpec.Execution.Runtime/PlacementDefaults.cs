
namespace DashSpec.Execution.Runtime;

public static class PlacementDefaults
{
    public static PlacementDefinition ForFamily(string family, int columns) =>
        family is DataFamilyIds.Table or DataFamilyIds.Matrix or DataFamilyIds.Gantt
            ? new PlacementDefinition(1, 1, columns)
            : new PlacementDefinition(1, 1, columns / 2);
}

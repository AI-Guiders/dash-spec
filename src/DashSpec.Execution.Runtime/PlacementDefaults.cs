using DashSpec.Modeling.Parse.Diagram;

namespace DashSpec.Execution.Runtime;

public static class PlacementDefaults
{
    public static PlacementDefinition ForFamily(string family, int columns) =>
        DataFamilyRegistry.isFullWidth(family)
            ? new PlacementDefinition(1, 1, columns)
            : new PlacementDefinition(1, 1, columns / 2);
}

namespace DashSpec.Execution.Runtime;

public enum CardClickFilterScope
{
    Session,
    CardLocal,
}

public static class CardClickFilterScopeResolver
{
    public static CardClickFilterScope Resolve(CardDefinition? sourceCard, string filterName) =>
        sourceCard?.LocalFilters.Contains(filterName, StringComparer.OrdinalIgnoreCase) == true
            ? CardClickFilterScope.CardLocal
            : CardClickFilterScope.Session;
}

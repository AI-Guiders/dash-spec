namespace DashSpec.Execution.Runtime;

/// <summary>
/// presentation/filter/derive-from-source-grain: the derive rules of a document's pages, by target filter.
/// The first derive of a target wins. The session's filter state (DashboardBootstrap.CreateInitialFilters)
/// and the query compiler read this one map.
/// </summary>
public static class FilterDeriveIndex
{
    public static IReadOnlyDictionary<string, FilterDeriveDefinition> Of(DashboardDocument document)
    {
        var map = new Dictionary<string, FilterDeriveDefinition>(StringComparer.OrdinalIgnoreCase);
        if (document.Pages?.Value is not { } pages)
        {
            return map;
        }

        foreach (var page in pages)
        {
            var derive = page.UsageDateDerive?.Value;
            if (derive is not null && !map.ContainsKey(derive.TargetFilter))
            {
                map[derive.TargetFilter] = derive;
            }
        }

        return map;
    }
}

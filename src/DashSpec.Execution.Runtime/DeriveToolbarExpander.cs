
namespace DashSpec.Execution.Runtime;

/// <summary>
/// When a page derives a date filter, expose the source + grain controls on toolbar
/// instead of the derived target (presentation/filter/derive-from-source-grain parity).
/// </summary>
public static class DeriveToolbarExpander
{
    public static IReadOnlyList<string> Expand(
        IReadOnlyList<string> visibleFilters,
        FilterDeriveDefinition? derive,
        IReadOnlyDictionary<string, FilterDefinition> filterIndex)
    {
        if (derive is null || visibleFilters.Count == 0)
        {
            return visibleFilters;
        }

        var expanded = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var name in visibleFilters)
        {
            if (string.Equals(name, derive.TargetFilter, StringComparison.OrdinalIgnoreCase))
            {
                AddDeriveControls(expanded, seen, derive, filterIndex);
                continue;
            }

            Add(expanded, seen, name);
        }

        if (!visibleFilters.Any(name =>
                string.Equals(name, derive.TargetFilter, StringComparison.OrdinalIgnoreCase)))
        {
            AddDeriveControls(expanded, seen, derive, filterIndex);
        }

        return expanded;
    }

    /// <summary>
    /// The controls a derived filter stands for on the toolbar, in their order: the grain, then the source.
    /// Only the controls that are filters of the document are listed.
    /// </summary>
    public static IReadOnlyList<string> DeriveControls(
        FilterDeriveDefinition derive,
        IReadOnlyDictionary<string, FilterDefinition> filterIndex)
    {
        ArgumentNullException.ThrowIfNull(derive);
        ArgumentNullException.ThrowIfNull(filterIndex);

        var controls = new List<string>();
        AddDeriveControls(controls, new HashSet<string>(StringComparer.OrdinalIgnoreCase), derive, filterIndex);
        return controls;
    }

    static void AddDeriveControls(
        List<string> expanded,
        HashSet<string> seen,
        FilterDeriveDefinition derive,
        IReadOnlyDictionary<string, FilterDefinition> filterIndex)
    {
        var grainFilterName = derive.GrainFilterName?.Value;
        if (!string.IsNullOrWhiteSpace(grainFilterName)
            && filterIndex.ContainsKey(grainFilterName))
        {
            Add(expanded, seen, grainFilterName);
        }

        if (!string.IsNullOrWhiteSpace(derive.SourceFilter)
            && filterIndex.ContainsKey(derive.SourceFilter))
        {
            Add(expanded, seen, derive.SourceFilter);
        }
    }

    static void Add(List<string> expanded, HashSet<string> seen, string name)
    {
        if (seen.Add(name))
        {
            expanded.Add(name);
        }
    }
}

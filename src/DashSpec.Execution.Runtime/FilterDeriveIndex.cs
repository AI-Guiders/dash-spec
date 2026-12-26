namespace DashSpec.Execution.Runtime;

/// <summary>
/// presentation/filter/derive-from-source-grain: the derive rules of a document, scoped.
/// A page-scoped rule (the default the grammar keeps when no <c>scope</c> word is written)
/// applies only to the declaring page's cards; a report-scoped rule applies to every card of
/// the merged document. The first rule of a target wins within its scope — the derive of one
/// page must not hijack the same filter on pages that never declared it.
/// </summary>
public sealed class FilterDeriveRules
{
    public static readonly FilterDeriveRules Empty = new(
        new Dictionary<string, IReadOnlyDictionary<string, FilterDeriveDefinition>>(StringComparer.OrdinalIgnoreCase),
        new Dictionary<string, FilterDeriveDefinition>(StringComparer.OrdinalIgnoreCase));

    public FilterDeriveRules(
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, FilterDeriveDefinition>> pageDerives,
        IReadOnlyDictionary<string, FilterDeriveDefinition> reportDerives)
    {
        PageDerives = pageDerives;
        ReportDerives = reportDerives;
    }

    /// <summary>Page id → (target filter → rule) for page-scoped derives.</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, FilterDeriveDefinition>> PageDerives { get; }

    /// <summary>Target filter → rule for report-scoped derives.</summary>
    public IReadOnlyDictionary<string, FilterDeriveDefinition> ReportDerives { get; }

    /// <summary>The rule that applies on <paramref name="pageId"/>: the page's own rule first, then a
    /// report-scoped one. Without a page (or on a page without a rule) only the report scope resolves,
    /// so a reader without page context never borrows another page's rule.</summary>
    public bool TryResolve(string targetFilter, string? pageId, out FilterDeriveDefinition derive)
    {
        if (!string.IsNullOrWhiteSpace(pageId) &&
            PageDerives.TryGetValue(pageId, out var pageMap) &&
            pageMap.TryGetValue(targetFilter, out derive!))
        {
            return true;
        }

        if (ReportDerives.TryGetValue(targetFilter, out derive!))
        {
            return true;
        }

        derive = null!;
        return false;
    }
}

public static class FilterDeriveIndex
{
    public static FilterDeriveRules Of(DashboardDocument document)
    {
        var pageBuilders = new Dictionary<string, Dictionary<string, FilterDeriveDefinition>>(StringComparer.OrdinalIgnoreCase);
        var reportDerives = new Dictionary<string, FilterDeriveDefinition>(StringComparer.OrdinalIgnoreCase);
        if (document.Pages?.Value is not { } pages)
        {
            return Assemble(pageBuilders, reportDerives);
        }

        foreach (var page in pages)
        {
            var derive = page.UsageDateDerive?.Value;
            if (derive is null)
            {
                continue;
            }

            // A CLIMutable record built without the scope property carries null — read it as the page default.
            if (derive.Scope?.IsReport == true)
            {
                if (!reportDerives.ContainsKey(derive.TargetFilter))
                {
                    reportDerives[derive.TargetFilter] = derive;
                }

                continue;
            }

            var pageMap = pageBuilders.TryGetValue(page.Id, out var builder)
                ? builder
                : new Dictionary<string, FilterDeriveDefinition>(StringComparer.OrdinalIgnoreCase);
            if (!pageMap.ContainsKey(derive.TargetFilter))
            {
                pageMap[derive.TargetFilter] = derive;
            }

            pageBuilders[page.Id] = pageMap;
        }

        return Assemble(pageBuilders, reportDerives);
    }

    private static FilterDeriveRules Assemble(
        Dictionary<string, Dictionary<string, FilterDeriveDefinition>> pageBuilders,
        IReadOnlyDictionary<string, FilterDeriveDefinition> reportDerives) =>
        new(
            pageBuilders.ToDictionary(
                p => p.Key,
                p => (IReadOnlyDictionary<string, FilterDeriveDefinition>)p.Value,
                StringComparer.OrdinalIgnoreCase),
            reportDerives);
}

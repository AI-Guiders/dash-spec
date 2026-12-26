using DashSpec.Execution.Runtime;

namespace DashSpec.Execution.Runtime;

public sealed class FilterState
{
    private readonly Dictionary<string, DateRangeValue> _dates = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, FieldFilterValue> _fields = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _topLimits = new(StringComparer.OrdinalIgnoreCase);
    private FilterDeriveRules? _deriveRules;

    public void SetDate(string name, DateOnly from, DateOnly to) =>
        _dates[name] = new DateRangeValue(from, to);

    public void SetField(string name, IReadOnlyList<string> values) =>
        _fields[name] = new FieldFilterValue(values);

    /// <summary>presentation/filter/filters-as-flow-nodes inert selection: revalidate a stored selection against the
    /// current option domain. Active values outside the domain move to inert (kept
    /// grey with <paramref name="reason"/>, excluded from the compiled query);
    /// inert values back inside the domain return to active. Nothing is silently
    /// dropped and nothing silently applies.</summary>
    public void ApplyDomain(string name, IReadOnlyList<string> domain, string reason)
    {
        if (!_fields.TryGetValue(name, out var current))
        {
            return;
        }

        var domainSet = new HashSet<string>(domain, StringComparer.OrdinalIgnoreCase);

        var active = current.Values.Where(v => domainSet.Contains(v)).ToList();
        var inert = current.Values.Where(v => !domainSet.Contains(v)).ToList();

        if (current.InertValues is { Count: > 0 })
        {
            inert.AddRange(current.InertValues.Where(v => !domainSet.Contains(v)));
            active.AddRange(current.InertValues.Where(v => domainSet.Contains(v)));
        }

        // order-stable dedup (a value may appear in both stores after a compose)
        active = active.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        inert = inert.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        _fields[name] = new FieldFilterValue(
            active,
            inert.Count > 0 ? inert : null,
            inert.Count > 0 ? reason : null);
    }

    /// <summary>One click: drop the inert residue entirely.</summary>
    public void ClearInert(string name)
    {
        if (!_fields.TryGetValue(name, out var current) || !current.HasInert)
        {
            return;
        }

        _fields[name] = new FieldFilterValue(current.Values);
    }

    /// <summary>Inert residue for the widget (grey entries + tooltip reason).</summary>
    public FieldFilterValue? GetFieldWithInert(string name) =>
        _fields.TryGetValue(name, out var value) ? value : null;

    public void SetTop(string name, int limit) =>
        _topLimits[name] = limit;

    /// <summary>presentation/filter/derive-from-source-grain: the derive rules of the document, scoped —
    /// a page rule applies to its page only, a report rule to every page. Set once, when the state is built
    /// from the document (DashboardBootstrap.CreateInitialFilters).</summary>
    public void SetDerives(FilterDeriveRules? derives) =>
        _deriveRules = derives;

    /// <summary>The date range of a filter, read without a page — a page-scoped derive does not apply.</summary>
    public DateRangeValue? GetDate(string name) => GetDate(name, pageId: null);

    /// <summary>The date range of a filter. A derived date filter resolves for the rule of <paramref name="pageId"/>
    /// (a page-scoped rule — only on its declaring page, a report-scoped rule — on any page); without the page
    /// the rule of another page never applies, so the stored value is read. The derived value is the period bounds
    /// of the source filter for the grain (presentation/filter/derive-from-source-grain), and a stored value counts
    /// only while the source has none — a card follows a change of the period or the grain at once.</summary>
    public DateRangeValue? GetDate(string name, string? pageId) =>
        TryResolveDerived(name, pageId, out var derived)
            ? derived
            : _dates.TryGetValue(name, out var value) ? value : null;

    private bool TryResolveDerived(string name, string? pageId, out DateRangeValue derived)
    {
        derived = default;
        if (_deriveRules is null ||
            !_deriveRules.TryResolve(name, pageId, out var derive) ||
            string.IsNullOrWhiteSpace(derive.SourceFilter) ||
            !_dates.TryGetValue(derive.SourceFilter, out var source))
        {
            return false;
        }

        var grain = PeriodAnchorResolver.TryReadGrain(this, derive.GrainFilterName?.Value);
        var from = PeriodAnchorResolver.ResolveAnchor(source.From, grain);
        var to = PeriodAnchorResolver.ResolvePeriodEnd(from, grain);
        derived = new DateRangeValue(from, to);
        return true;
    }

    public FieldFilterValue? GetField(string name) =>
        _fields.TryGetValue(name, out var value) ? value : null;

    public int? GetTop(string name) =>
        _topLimits.TryGetValue(name, out var value) ? value : null;

    public IReadOnlyDictionary<string, DateRangeValue> Dates => _dates;
    public IReadOnlyDictionary<string, FieldFilterValue> Fields => _fields;
    public IReadOnlyDictionary<string, int> TopLimits => _topLimits;

    public FilterState Clone()
    {
        var copy = new FilterState();
        copy._deriveRules = _deriveRules;
        foreach (var (name, range) in _dates)
        {
            copy.SetDate(name, range.From, range.To);
        }

        foreach (var (name, field) in _fields)
        {
            // full record: the inert residue survives cloning (stored-but-not-applied)
            copy._fields[name] = field;
        }

        foreach (var (name, limit) in _topLimits)
        {
            copy.SetTop(name, limit);
        }

        return copy;
    }
}

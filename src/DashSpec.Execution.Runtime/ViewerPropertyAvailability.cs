namespace DashSpec.Execution.Runtime;

/// <summary>
/// Per-report state of viewer settings: which settings change nothing for the report's cards of a target kind
/// (they are hidden from the My View form), and what value each setting has in effect right now for the
/// previewed card. Both are published by the report preview and shared with the form scope.
/// </summary>
public sealed class ViewerPropertyAvailability
{
    private readonly Dictionary<string, HashSet<string>> _hidden = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IReadOnlyDictionary<string, string>> _current = new(StringComparer.OrdinalIgnoreCase);

    public event Action? Changed;

    public bool IsAvailable(string target, string property) =>
        !_hidden.TryGetValue(target, out var hidden) || !hidden.Contains(property);

    public bool IsAvailable(IReadOnlyList<string> targets, string property) =>
        targets.Count == 0 || targets.Any(target => IsAvailable(target, property));

    public string? CurrentValue(string target, string property) =>
        _current.TryGetValue(target, out var values) && values.TryGetValue(property, out var value)
            ? value
            : null;

    public string? CurrentValue(IReadOnlyList<string> targets, string property) =>
        targets.Select(target => CurrentValue(target, property)).FirstOrDefault(value => value is not null);

    public void Set(string target, IReadOnlyList<string> hidden, IReadOnlyDictionary<string, string> current)
    {
        var hiddenChanged = ApplyHidden(target, hidden);
        var currentChanged = ApplyCurrent(target, current);
        if (hiddenChanged || currentChanged)
        {
            Changed?.Invoke();
        }
    }

    public void SetCurrent(string target, IReadOnlyDictionary<string, string> current)
    {
        if (ApplyCurrent(target, current))
        {
            Changed?.Invoke();
        }
    }

    private bool ApplyHidden(string target, IReadOnlyList<string> properties)
    {
        var next = new HashSet<string>(properties, StringComparer.OrdinalIgnoreCase);
        var current = _hidden.TryGetValue(target, out var existing) ? existing : null;
        if (next.Count == 0)
        {
            return current is not null && _hidden.Remove(target);
        }

        if (current is not null && current.SetEquals(next))
        {
            return false;
        }

        _hidden[target] = next;
        return true;
    }

    private bool ApplyCurrent(string target, IReadOnlyDictionary<string, string> values)
    {
        if (values.Count == 0)
        {
            return _current.Remove(target);
        }

        if (_current.TryGetValue(target, out var existing) &&
            existing.Count == values.Count &&
            values.All(pair => existing.TryGetValue(pair.Key, out var value) &&
                string.Equals(value, pair.Value, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        _current[target] = new Dictionary<string, string>(values, StringComparer.OrdinalIgnoreCase);
        return true;
    }
}

/// <summary>Lets the isolated preview scope publish availability and current values to the My View form scope it sits in.</summary>
public sealed class ViewerPropertyAvailabilityShare
{
    public ViewerPropertyAvailability? Shared { get; set; }
}

using DashSpec.Abstractions.Plugins;

namespace DashSpec.Surface.Blazor.Services.Presentation;

public sealed class CardVizDisplayStateService : ICardVizDisplayState
{
    public event Action<string>? Changed;

    private readonly Dictionary<string, bool?> _valueLabels =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, bool?> _axisLabelsX =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, bool?> _axisLabelsY =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, bool?> _legend =
        new(StringComparer.OrdinalIgnoreCase);

    public bool? GetValueLabelsOverride(string cardId) =>
        TryGet(_valueLabels, cardId);

    public bool? GetAxisLabelsXOverride(string cardId) =>
        TryGet(_axisLabelsX, cardId);

    public bool? GetAxisLabelsYOverride(string cardId) =>
        TryGet(_axisLabelsY, cardId);

    public bool? GetLegendOverride(string cardId) =>
        TryGet(_legend, cardId);

    public void SetValueLabelsOverride(string cardId, bool? visible) =>
        Set(_valueLabels, cardId, visible);

    public void SetAxisLabelsXOverride(string cardId, bool? visible) =>
        Set(_axisLabelsX, cardId, visible);

    public void SetAxisLabelsYOverride(string cardId, bool? visible) =>
        Set(_axisLabelsY, cardId, visible);

    public void SetLegendOverride(string cardId, bool? visible) =>
        Set(_legend, cardId, visible);

    public void ToggleValueLabels(string cardId, bool currentlyVisible) =>
        SetValueLabelsOverride(cardId, !currentlyVisible);

    public void ToggleAxisLabelsX(string cardId, bool currentlyVisible) =>
        SetAxisLabelsXOverride(cardId, !currentlyVisible);

    public void ToggleAxisLabelsY(string cardId, bool currentlyVisible) =>
        SetAxisLabelsYOverride(cardId, !currentlyVisible);

    public void ToggleLegend(string cardId, bool currentlyVisible) =>
        SetLegendOverride(cardId, !currentlyVisible);

    private readonly Dictionary<string, HashSet<string>> _hiddenLegendItems =
        new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlySet<string> GetHiddenLegendItems(string cardId) =>
        _hiddenLegendItems.TryGetValue(cardId, out var items)
            ? items
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public void ToggleLegendItem(string cardId, string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        if (!_hiddenLegendItems.TryGetValue(cardId, out var items))
        {
            items = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _hiddenLegendItems[cardId] = items;
        }

        if (!items.Remove(key))
        {
            items.Add(key);
        }

        if (items.Count == 0)
        {
            _hiddenLegendItems.Remove(cardId);
        }

        Changed?.Invoke(cardId);
    }

    private readonly Dictionary<string, string?> _groupByColumn =
        new(StringComparer.OrdinalIgnoreCase);

    public string? GetGroupByOverride(string cardId) =>
        _groupByColumn.TryGetValue(cardId, out var column) ? column : null;

    public void SetGroupByOverride(string cardId, string? column)
    {
        if (column is null)
        {
            _groupByColumn.Remove(cardId);
        }
        else
        {
            _groupByColumn[cardId] = column;
        }

        Changed?.Invoke(cardId);
    }

    public void ClearAll()
    {
        _valueLabels.Clear();
        _axisLabelsX.Clear();
        _axisLabelsY.Clear();
        _legend.Clear();
        _hiddenLegendItems.Clear();
    }

    private static bool? TryGet(Dictionary<string, bool?> store, string cardId) =>
        store.TryGetValue(cardId, out var value) ? value : null;

    private void Set(Dictionary<string, bool?> store, string cardId, bool? visible)
    {
        if (visible is null)
        {
            store.Remove(cardId);
        }
        else
        {
            store[cardId] = visible;
        }

        Changed?.Invoke(cardId);
    }
}

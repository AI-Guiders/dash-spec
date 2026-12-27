namespace DashSpec.Abstractions.Plugins;

/// <summary>Per-card viz display overrides (axis/value labels); diagram-agnostic session state (presentation/viz-axis/axis-presentation).</summary>
public interface ICardVizDisplayState
{
    event Action<string>? Changed;

    bool? GetValueLabelsOverride(string cardId);

    bool? GetAxisLabelsXOverride(string cardId);

    bool? GetAxisLabelsYOverride(string cardId);

    bool? GetLegendOverride(string cardId);

    void SetValueLabelsOverride(string cardId, bool? visible);

    void SetAxisLabelsXOverride(string cardId, bool? visible);

    void SetAxisLabelsYOverride(string cardId, bool? visible);

    void SetLegendOverride(string cardId, bool? visible);

    void ToggleValueLabels(string cardId, bool currentlyVisible);

    void ToggleAxisLabelsX(string cardId, bool currentlyVisible);

    void ToggleAxisLabelsY(string cardId, bool currentlyVisible);

    void ToggleLegend(string cardId, bool currentlyVisible);

    /// <summary>Series or radial category keys hidden by clicks on the card's legend slot (presentation/card-interior/legend-slot).</summary>
    IReadOnlySet<string> GetHiddenLegendItems(string cardId);

    /// <summary>Hides the legend element's series/category, or returns it on a repeated click.</summary>
    void ToggleLegendItem(string cardId, string key);

    /// <summary>Interactive grouping (server-side, like WHERE): the column the table card is
    /// currently grouped by — the re-render compiles it into the slot's SQL (GROUP BY),
    /// the way bound filters ride the same request. Null = ungrouped.</summary>
    string? GetGroupByOverride(string cardId);

    void SetGroupByOverride(string cardId, string? column);

    void ClearAll();
}

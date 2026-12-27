using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Core;

namespace DashSpec.Viz;

public sealed record CardRenderResult(
    string Id,
    string Title,
    string DiagramKind,
    string DataFamily,
    string RenderPluginId,
    DashSpec.Compiler.Contract.DashSpecError? Error = null,
    bool Loading = false,
    IReadOnlyList<string>? BoundFilters = null,
    IReadOnlyList<string>? LocalFilters = null,
    PlacementDefinition? Placement = null,
    ReportFormatDefaults? FormatDefaults = null,
    DashSpec.Modeling.Parse.Card.CardClickBehaviour? ClickBehaviour = null,
    IReadOnlyList<ExtensionBlockNode> ExtensionBlocks = null!,
    bool LocalFiltersManualApply = false,
    int? LocalFiltersApplySplitIndex = null,
    bool IsVisibilityPlaceholder = false,
    string? VisibilityMessage = null,
    MatrixRenderLimitsDefinition? MatrixLimits = null,
    string? OversizeMessage = null,
    string? EmptyMessage = null,
    string? FilterLinkHint = null,
    string? FilterLinkCssClass = null,
    string? TopFilterScopeHint = null,
    bool ShowChromeTitle = true,
    /// <summary>The card's chrome — the domain definition passed through (fold,
    /// slot_expand, bound_filters, hide_title), not splatted into loose fields.
    /// ShowChromeTitle stays separate: it is the resolved title bit (catalog-prod
    /// suppression, ResolvedCardChrome) — not expressible from the definition alone.</summary>
    CardChromeDefinition? Chrome = null,
    IReadOnlyDictionary<string, CardSlotRenderResult>? InteriorSlotRenders = null,
    IReadOnlyList<DashSpec.Modeling.Parse.Card.CardClickHandler>? ClickHandlers = null,
    /// <summary>Граф (G), которым получены данные карточки: клик-значения конвертируются его инверсией.</summary>
    DataFlowExecutionPath? FlowPath = null,
    /// <summary>presentation/filter/options-data-domain, presentation/filter/filters-as-flow-nodes: card-scoped field option domains resolved from the card's own stream/period.</summary>
    FieldOptionsCatalog? LocalFieldOptions = null,
    /// <summary>The family's own payload (language/diagram/data-families-by-plugins); read it with <see cref="PayloadOf{T}"/>.</summary>
    object? Payload = null,
    /// <summary>How many rows the card read. Zero means nothing came back and the card shows its empty state.</summary>
    int RowsRead = 0,
    /// <summary>The slot ref of the card's primary diagram (named, or <c>__diagram__</c>). The viz of the primary diagram
    /// stands in that slot: a click on it reports the slot as where it came from (presentation/card-click).</summary>
    string? PrimarySlotRef = null,
    /// <summary>The ready legend render plan (presentation/card-interior/legend-slot): role cells and elements, built after data read.</summary>
    CardLegendRender? LegendRender = null)
{
    /// <summary>The payload as the family's declared type; null when the card belongs to another family or has none.</summary>
    public T? PayloadOf<T>(FamilyKey<T> key)
        where T : class =>
        string.Equals(DataFamily, key.Id, StringComparison.OrdinalIgnoreCase) ? Payload as T : null;

    public IReadOnlyList<string> ResolveFieldOptions(
        string filterName,
        Func<string, IReadOnlyList<string>> fallbackGlobalOptions)
    {
        if (LocalFieldOptions is not null &&
            LocalFieldOptions.TryGetValue(filterName, out var localValues) &&
            localValues.Count > 0)
        {
            return localValues;
        }

        return fallbackGlobalOptions(filterName);
    }

    public bool HasExpandedPayload => (Payload as IDetailViewPayload)?.HasDetail == true;

    public CardRenderResult ForView(bool detailView) =>
        !detailView || !HasExpandedPayload
            ? this
            : this with { Payload = ((IDetailViewPayload)Payload!).ForView(true) };
}

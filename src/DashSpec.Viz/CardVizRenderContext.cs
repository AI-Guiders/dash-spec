using DashSpec.Core.Interaction;
using DashSpec.Execution.Runtime;
using Microsoft.AspNetCore.Components;

namespace DashSpec.Viz;

public sealed class CardVizRenderContext
{
    public required CardRenderResult Card { get; init; }

    /// <summary>Session overrides (legend, axes) are keyed by host card id, not interior slot synthetic ids.</summary>
    public string? VizStateCardId { get; init; }

    public required bool DetailView { get; init; }

    /// <summary>The role of the slot this viz stands in (drill, detail); null for the primary slot.</summary>
    public string? SlotRole { get; init; }

    public double MatrixMin { get; init; }

    public double MatrixMax { get; init; }

    public EventCallback<HeatmapCellContext> OnHeatmapCellSelected { get; init; }

    /// <summary>Category-item (axis label) clicks — presentation/card-click/sourced-clicks; the context carries ClickSource.</summary>
    public EventCallback<HeatmapCellContext> OnHeatmapCategoryItemSelected { get; init; }

    /// <summary>Card-level actions from inside the viz (presentation/viz-axis/axis-presentation, viz display actions): interactive
    /// grouping (table.group_by) and other per-card requests ride the same pipeline as the
    /// toolbar toggles.</summary>
    public EventCallback<CardActionRequest> OnCardAction { get; init; }

    /// <summary>Граф (G) получения данных: клик-значения фильтров конвертируются через G⁻¹.</summary>
    public DataFlowExecutionPath? FlowPath { get; init; }

    public CardRenderResult EffectiveCard => Card.ForView(DetailView);

    public string ResolveVizStateCardId() =>
        string.IsNullOrWhiteSpace(VizStateCardId) ? Card.Id : VizStateCardId;
}

public sealed class CardVizHostRequest
{
    public required CardRenderResult Card { get; init; }

    /// <summary>Inner-layout payload. A card has its own grid, so a slot is just another card to draw.</summary>
    public CardSlotRenderResult? Slot { get; init; }

    public required bool DetailView { get; init; }

    public double MatrixMin { get; init; }

    public double MatrixMax { get; init; }

    public EventCallback<HeatmapCellContext> OnHeatmapCellSelected { get; init; }

    public EventCallback<HeatmapCellContext> OnHeatmapCategoryItemSelected { get; init; }

    public EventCallback<CardActionRequest> OnCardAction { get; init; }
}

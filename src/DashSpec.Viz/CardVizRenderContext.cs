using DashSpec.Core.Interaction;
using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Core;
using DashSpec.Modeling.Parse.Card;
using Microsoft.AspNetCore.Components;

namespace DashSpec.Viz;

public sealed class CardVizRenderContext
{
    public required CardRenderResult Card { get; init; }
    /// <summary>presentation/card-click: where this viz stands — the card and the slot whose diagram it draws. A click
    /// on the diagram reports it as where it came from (<see cref="At"/>).</summary>
    public ClickOrigin? Place { get; init; }

    /// <summary>The origin of a click on the given surface of this viz; null when the viz does not know where it stands.</summary>
    public ClickOrigin? At(ClickSurface surface) =>
        Place is { } place ? ClickOriginModule.withSurface(place, surface) : null;

    /// <summary>Whether a reaction of the card answers a click on the given surface here — the same lookup the executor
    /// makes (CardClickResolution: this slot's reaction, then the card's).</summary>
    public bool Answers(ClickSurface surface) =>
        At(surface) is { } origin
        && (CardClickResolution.tryFindOnSlot(EffectiveCard.ClickHandlers ?? [], origin) is not null
            || CardClickResolution.tryFindOnCard(EffectiveCard.ClickHandlers ?? [], origin) is not null);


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

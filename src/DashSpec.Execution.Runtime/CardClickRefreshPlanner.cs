namespace DashSpec.Execution.Runtime;

/// <summary>
/// SSOT: what re-queries after <c>on click</c>, derived from parsed spec effects (presentation/card-click/bounded-interactions).
/// Authors declare effects in .dashspec only; Host reads this planner.
/// </summary>
public enum CardInteractionRefresh
{
    /// <summary>No server re-query (e.g. show below only).</summary>
    None,

    /// <summary>Dashboard filter state changed — refresh cards bound to those filters.</summary>
    Report,

    /// <summary>A card-local filter changed — refresh that card and its dependents.</summary>
    CardLocal,

    /// <summary>Cell binds scoped to this card's non-primary <c>data for …</c> slots only.</summary>
    CardInteriorSlots,
}

public static class CardClickRefreshPlanner
{
    public static CardInteractionRefresh Plan(
        IReadOnlyList<CardClickEffect> effects,
        CardDefinition? sourceCard = null)
    {
        if (effects.Any(static effect => effect.RequiresInteriorSlotRefresh))
        {
            return CardInteractionRefresh.CardInteriorSlots;
        }

        var setEffects = effects
            .Where(static effect => effect.TryGetFilterBind?.Value is not null)
            .ToList();
        var changesSessionFilters = setEffects.Any(effect =>
            CardClickFilterScopeResolver.Resolve(sourceCard, effect.TryGetFilterBind!.Value.Item1) is
                CardClickFilterScope.Session);
        var hasOtherNavigation = effects.Any(static effect =>
            effect.TryGetFilterBind?.Value is null && effect.IsNavigationEffect);

        if (changesSessionFilters || hasOtherNavigation)
        {
            return CardInteractionRefresh.Report;
        }

        return setEffects.Count > 0
            ? CardInteractionRefresh.CardLocal
            : CardInteractionRefresh.None;
    }
}

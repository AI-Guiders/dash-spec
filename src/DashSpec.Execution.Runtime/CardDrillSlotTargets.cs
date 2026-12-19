using DashSpec.Modeling.Parse.Card;

namespace DashSpec.Execution.Runtime;

/// <summary>Drill-target slots of a card, with the click source(s) that fill each (presentation/card-click/sourced-clicks / presentation/card-interior/switch-slot-payloads).</summary>
public sealed record CardDrillTargets(
    IReadOnlyDictionary<string, IReadOnlyList<string>> BySlot)
{
    public bool IsTarget(string slotRef) => BySlot.ContainsKey(slotRef);

    /// <summary>First click source that fills the slot — the common single-source case.</summary>
    public string? SourceOf(string slotRef) =>
        BySlot.TryGetValue(slotRef, out var sources) && sources.Count > 0
            ? sources[0]
            : null;

    /// <summary>All click sources filling the slot — a switch slot is served by several (presentation/card-interior/switch-slot-payloads).</summary>
    public IReadOnlyList<string> SourcesOf(string slotRef) =>
        BySlot.TryGetValue(slotRef, out var sources) && sources.Count > 0
            ? sources
            : Array.Empty<string>();
}

/// <summary>
/// Resolves which interior slots are drill targets: the slots named by <c>drill table &lt;slot&gt;</c>
/// effects across the card's click handlers and click behaviour. presentation/card-interior/switch-slot-payloads: a payload target
/// (<see cref="DrillTarget.PayloadId"/>) maps to its owning <see cref="DrillTarget.SlotId"/>.
/// </summary>
public static class CardDrillSlotTargets
{
    public static CardDrillTargets Resolve(CardDefinition card)
    {
        var bySlot = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        var sourceSets = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        void AddSource(string slotRef, string source)
        {
            if (!sourceSets.TryGetValue(slotRef, out var list))
            {
                list = new List<string>();
                sourceSets[slotRef] = list;
            }

            if (!list.Contains(source, StringComparer.OrdinalIgnoreCase))
            {
                list.Add(source);
            }

            bySlot[slotRef] = list;
        }

        foreach (var handler in card.ClickHandlers)
        {
            foreach (var effect in handler.Effects)
            {
                if (effect.TryGetDrillTarget?.Value is { } target)
                {
                    AddSource(target.SlotId, handler.Source);
                }
            }
        }

        if (card.ClickBehaviour?.Value is { } behaviour)
        {
            foreach (var effect in behaviour.Effects)
            {
                if (effect.TryGetDrillTarget?.Value is { } target)
                {
                    AddSource(target.SlotId, "cell");
                }
            }
        }

        return new CardDrillTargets(bySlot);
    }
}

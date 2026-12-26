using DashSpec.Modeling.Core;
using DashSpec.Modeling.Parse.Card;

namespace DashSpec.Execution.Runtime;

/// <summary>
/// Drill-target slots of a card, with the surfaces a click comes from that fill each
/// (presentation/card-click / presentation/card-interior/switch-slot-payloads). A null surface — the generic
/// <c>on click</c>, which answers any surface.
/// </summary>
public sealed record CardDrillTargets(
    IReadOnlyDictionary<string, IReadOnlyList<ClickSurface?>> BySlot)
{
    public bool IsTarget(string slotRef) => BySlot.ContainsKey(slotRef);

    /// <summary>All surfaces a click that fills the slot comes from — a switch slot is served by several
    /// (presentation/card-interior/switch-slot-payloads).</summary>
    public IReadOnlyList<ClickSurface?> SurfacesOf(string slotRef) =>
        BySlot.TryGetValue(slotRef, out var surfaces) && surfaces.Count > 0
            ? surfaces
            : Array.Empty<ClickSurface?>();
}

/// <summary>
/// Resolves which interior slots are drill targets: the slots named by <c>drill table &lt;slot&gt;</c>
/// effects across the card's click reactions and click behaviour. presentation/card-interior/switch-slot-payloads: a payload target
/// (<see cref="DrillTarget.PayloadId"/>) maps to its owning <see cref="DrillTarget.SlotId"/>.
/// </summary>
public static class CardDrillSlotTargets
{
    /// <summary>The card's own clicks: the slots of the card they fill.</summary>
    public static CardDrillTargets Resolve(CardDefinition card)
    {
        var surfaces = new Dictionary<string, List<ClickSurface?>>(StringComparer.OrdinalIgnoreCase);
        Collect(card, card.Id, surfaces);
        return ToTargets(surfaces);
    }

    /// <summary>
    /// The card's slots as drill targets together with the slots that clicks of other cards fill
    /// (<c>drill table card.&lt;card&gt;.&lt;slot&gt;</c>, a drill into another card). Before the first such click the
    /// slot shows the awaiting hint; knowing no target, it would run its head payload at once.
    /// </summary>
    public static CardDrillTargets Resolve(DashboardDocument document, CardDefinition card)
    {
        var surfaces = new Dictionary<string, List<ClickSurface?>>(StringComparer.OrdinalIgnoreCase);
        foreach (var clicked in document.Cards)
        {
            Collect(clicked, card.Id, surfaces);
        }

        return ToTargets(surfaces);
    }

    /// <summary>One card's clicks: the drill targets that name a slot of <paramref name="ownerCardId"/> — the clicked card's own, or another card's by <c>card.&lt;card&gt;.&lt;slot&gt;</c>.</summary>
    private static void Collect(CardDefinition clicked, string ownerCardId, Dictionary<string, List<ClickSurface?>> surfaces)
    {
        var drills = clicked.ClickHandlers
            .SelectMany(handler => handler.Effects.Select(effect => (effect, Surface: (ClickSurface?)handler.Surface)))
            .ToList();
        if (clicked.ClickBehaviour?.Value is { } behaviour)
        {
            // The generic `on click` answers any surface.
            drills.AddRange(behaviour.Effects.Select(effect => (effect, Surface: (ClickSurface?)null)));
        }

        foreach (var (effect, surface) in drills)
        {
            if (effect.TryGetDrillTarget?.Value is not { } target)
            {
                continue;
            }

            var owner = Microsoft.FSharp.Core.OptionModule.ToObj(target.CardId) ?? clicked.Id;
            if (string.Equals(owner, ownerCardId, StringComparison.OrdinalIgnoreCase))
            {
                AddSurface(surfaces, target.SlotId, surface);
            }
        }
    }

    private static void AddSurface(Dictionary<string, List<ClickSurface?>> surfaces, string slotRef, ClickSurface? surface)
    {
        if (!surfaces.TryGetValue(slotRef, out var list))
        {
            list = new List<ClickSurface?>();
            surfaces[slotRef] = list;
        }

        if (!list.Contains(surface))
        {
            list.Add(surface);
        }
    }

    private static CardDrillTargets ToTargets(Dictionary<string, List<ClickSurface?>> surfaces) =>
        new(surfaces.ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<ClickSurface?>)pair.Value,
            StringComparer.OrdinalIgnoreCase));
}

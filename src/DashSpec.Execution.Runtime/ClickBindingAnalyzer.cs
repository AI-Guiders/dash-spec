using DashSpec.Core.Interaction;
using DashSpec.Modeling.Parse.Card;

namespace DashSpec.Execution.Runtime;

/// <summary>
/// Click wiring SSOT (presentation/filter/click-wiring-ssot): every `set filter=x|y|value` bind (sourced handlers
/// and the legacy generic behaviour) must reference a declared filter. An unknown
/// bind used to fail silently — the overlay skipped it and the drill rendered
/// unfiltered and titleless.
/// A drill into another card (<c>drill table card.&lt;card&gt;.&lt;slot&gt;[.&lt;payload&gt;]</c>,
/// presentation/card-interior/switch-slot-payloads) names a card of the dashboard and a slot it declares.
/// </summary>
internal static class ClickBindingAnalyzer
{
    public static void Validate(DashboardDocument document)
    {
        var known = new HashSet<string>(
            document.Filters.Select(f => f.Name),
            StringComparer.OrdinalIgnoreCase);
        foreach (var card in document.Cards)
        {
            IEnumerable<CardClickEffect> effects = [];
            if (card.ClickBehaviour?.Value is { } behaviour)
            {
                effects = effects.Concat(behaviour.Effects);
            }
            foreach (var handler in card.ClickHandlers)
            {
                effects = effects.Concat(handler.Effects);
            }

            var all = effects.ToList();

            foreach (var name in BindNames(all))
            {
                if (!known.Contains(name))
                {
                    throw new DashSpecParseException(
                        $"Card '{card.Id}': click binds unknown filter '{name}' — declare the filter or fix the bind.");
                }
            }

            foreach (var effect in all)
            {
                if (effect.TryGetDrillTarget?.Value is { } target)
                {
                    ValidateDrillCard(document, card.Id, target);
                }
            }
        }
    }

    private static IEnumerable<string> BindNames(IEnumerable<CardClickEffect> effects)
    {
        foreach (var effect in effects)
        {
            if (effect.TryGetFilterBind?.Value is { } bind)
            {
                yield return bind.Item1;
            }
            if (effect.TryGetDrillBinds?.Value is { } drillBinds)
            {
                foreach (var drillBind in drillBinds)
                {
                    yield return drillBind.Item1;
                }
            }
        }
    }

    /// <summary>
    /// The slot of another card: the card must be on the dashboard and must declare the slot; a payload is
    /// named the way it is on the clicked card (a switch slot takes a payload, a classic slot takes none).
    /// A slot of the clicked card is checked where the card is parsed (CardParser).
    /// </summary>
    private static void ValidateDrillCard(DashboardDocument document, string cardId, DrillTarget target)
    {
        var owner = Microsoft.FSharp.Core.OptionModule.ToObj(target.CardId);
        if (owner is null)
        {
            return;
        }

        var targetCard = document.Cards.FirstOrDefault(card =>
            string.Equals(card.Id, owner, StringComparison.OrdinalIgnoreCase));
        if (targetCard is null)
        {
            throw new DashSpecParseException(
                DashSpec.Modeling.Core.DashSpecRules.formatMessage("rule.UnresolvedImportOrReference.drill_card", cardId, target.Text, owner));
        }

        if (!targetCard.DiagramSlots.TryGetValue(target.SlotId, out var slot))
        {
            throw new DashSpecParseException(
                DashSpec.Modeling.Core.DashSpecRules.formatMessage(
                    "rule.UnresolvedImportOrReference.drill_card_slot", cardId, target.Text, owner, target.SlotId));
        }

        var payload = Microsoft.FSharp.Core.OptionModule.ToObj(target.PayloadId);
        if (payload is null)
        {
            if (slot.Payloads.Count > 0)
            {
                throw new DashSpecParseException(
                    DashSpec.Modeling.Core.DashSpecRules.formatMessage("rule.ScopeMismatch.drill_switch_slot", cardId, target.Text));
            }

            return;
        }

        if (slot.Payloads.Count == 0)
        {
            throw new DashSpecParseException(
                DashSpec.Modeling.Core.DashSpecRules.formatMessage("rule.ScopeMismatch.drill_slot_no_payloads", cardId, target.Text, payload, target.SlotId));
        }

        if (!slot.Payloads.Any(p => string.Equals(p.Name, payload, StringComparison.OrdinalIgnoreCase)))
        {
            var declared = string.Join(", ", slot.Payloads.Select(p => p.Name));
            throw new DashSpecParseException(
                DashSpec.Modeling.Core.DashSpecRules.formatMessage(
                    "rule.UnresolvedImportOrReference.drill_card_payload", cardId, target.Text, target.SlotId, owner, payload, declared));
        }
    }
}

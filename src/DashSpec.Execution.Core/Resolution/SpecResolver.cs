using DashSpec.Execution.Runtime;

namespace DashSpec.Execution.Resolution;

public sealed record ResolvedDashboard(
    DashboardDocument Parsed,
    SpecLibrary? Library,
    IReadOnlyList<ResolvedCardView> Cards);

public static class SpecResolver
{
    public static ResolvedDashboard Resolve(DashboardDocument parsed, SpecLibrary? library)
    {
        ArgumentNullException.ThrowIfNull(parsed);

        var cards = parsed.Cards
            .Select(card => CardResolver.Resolve(card, library, parsed.DashboardFilters))
            .ToList();

        CardSemanticValidator.Validate(parsed, cards);
        return new ResolvedDashboard(parsed, library, cards);
    }

    public static ResolvedCardView ResolveCard(
        DashboardDocument parsed,
        SpecLibrary? library,
        string cardId)
    {
        var card = parsed.Cards.Single(c => string.Equals(c.Id, cardId, StringComparison.OrdinalIgnoreCase));
        return CardResolver.Resolve(card, library, parsed.DashboardFilters);
    }
}

internal static class CardSemanticValidator
{
    private static bool HasFlowBackedPrimarySwitchTarget(DashboardDocument document, CardDefinition card)
    {
        var primarySlotRef = CardDiagramSlotCatalog.ResolvePrimarySlotRef(card);
        var slots = CardDiagramSlotCatalog.ResolveSlots(card);
        return slots.TryGetValue(primarySlotRef, out var slot)
            && slot.Payloads.Count > 0
            && CardDrillSlotTargets.Resolve(document, card).IsTarget(primarySlotRef)
            && slot.Payloads.All(payload => payload.FlowInput is not null || slot.FlowInput is not null);
    }

    public static void Validate(DashboardDocument document, IReadOnlyList<ResolvedCardView> resolvedCards)
    {
        for (var i = 0; i < document.Cards.Count; i++)
        {
            var card = document.Cards[i];
            var effective = resolvedCards[i].Card;

            foreach (var filterName in card.LocalFilters)
            {
                var filter = document.Filters.Single(f =>
                    string.Equals(f.Name, filterName, StringComparison.OrdinalIgnoreCase));
                if (filter.Kind is FilterKind.Top)
                {
                    var violation = TopFilterPlacementRules.GetViolation(
                        filterName,
                        card.Id,
                        effective.Diagram.Kind,
                        hasUnresolvedPreset: false);
                    if (violation is not null)
                    {
                        throw new InvalidOperationException(violation);
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(effective.DataSource.Value) && !HasFlowBackedPrimarySwitchTarget(document, card))
            {
                throw new InvalidOperationException($"Card '{card.Id}' has no datasource after resolving presets.");
            }

            if (effective.ClickBehaviour?.Value.HasTooltipSelection == true && effective.Tooltip is null)
            {
                throw new InvalidOperationException(
                    $"Card '{card.Id}': show from tooltip requires a tooltip entity (inspect use tooltip <id> or include @tooltip).");
            }
        }
    }
}

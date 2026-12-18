
using DashSpec.Modeling.Parse.Card;

namespace DashSpec.Execution.Runtime;

public static class CardDiagramSlotCatalog
{
    public static IReadOnlyDictionary<string, CardDiagramSlotDefinition> ResolveSlots(CardDefinition card)
    {
        ArgumentNullException.ThrowIfNull(card);

        if (card.DiagramSlots is { Count: > 0 })
        {
            return card.DiagramSlots;
        }

        return new Dictionary<string, CardDiagramSlotDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            [ResolvePrimarySlotRef(card)] = new CardDiagramSlotDefinition(
                ResolvePrimarySlotRef(card),
                card.Diagram,
                card.DataSource,
                card.BoundFilters,
                card.Legend,
                card.Presentation,
                card.SeriesTransform,
                card.FlowInput,
                Array.Empty<CardSlotPayload>(),
                null),
        };
    }

    public static string ResolvePrimarySlotRef(CardDefinition card)
    {
        var slotRef = card.DiagramSlotRef?.Value;
        return string.IsNullOrWhiteSpace(slotRef) ? CardInteriorSlots.Diagram : slotRef;
    }

    public static bool IsDiagramSlotToken(CardDefinition card, string token)
    {
        var slots = ResolveSlots(card);
        return slots.ContainsKey(token) ||
               (string.Equals(token, "diagram", StringComparison.OrdinalIgnoreCase) &&
                slots.ContainsKey(CardInteriorSlots.Diagram));
    }
}

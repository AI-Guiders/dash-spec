namespace DashSpec.Execution.Runtime;

/// <summary>
/// plugins/input/input-module (input.preview-shows-the-kind-view): the card as a preview of diagram kinds shows it —
/// the same card in its simplified form, with the diagram of one of the previewed kinds: the one the card's
/// <c>views</c> switch picks for that kind, else the card's own primary diagram. Built the way the view switch builds
/// a card (<see cref="CardViewSwitchApplier"/>): the diagram is swapped, then the card is
/// <see cref="CardDefinition.Simplified"/>. Null when the primary diagram is of none of the kinds: such a card is
/// shown as it is.
/// </summary>
public static class CardPreviewApplier
{
    public static CardDefinition? TryApply(
        CardDefinition card,
        IReadOnlyList<string> kinds,
        string? activeViewId,
        SpecLibrary? library,
        IReadOnlyList<string> dashboardFilters)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(kinds);
        ArgumentNullException.ThrowIfNull(dashboardFilters);
        if (kinds.Count == 0)
        {
            return null;
        }

        var viewOfKind = FindViewOfKind(card, kinds, library);
        var shown = CardViewSwitchApplier.Apply(card, viewOfKind ?? activeViewId);
        if (viewOfKind is null &&
            !ContainsKind(kinds, CardResolver.ResolveKind(shown, library, dashboardFilters)))
        {
            return null;
        }

        return shown.Simplified;
    }

    private static string? FindViewOfKind(CardDefinition card, IReadOnlyList<string> kinds, SpecLibrary? library)
    {
        if (library is null)
        {
            return null;
        }

        var viewsBlock = card.ExtensionBlocks?.FirstOrDefault(block =>
            string.Equals(block.Keyword, CardViewSwitchApplier.ViewsBlockKeyword, StringComparison.OrdinalIgnoreCase));
        if (viewsBlock is null)
        {
            return null;
        }

        foreach (var view in viewsBlock.Nested)
        {
            if (view.Properties.TryGetValue("diagram", out var diagramId) &&
                !string.IsNullOrWhiteSpace(diagramId) &&
                library.TryGetDiagram(diagramId) is { } diagram &&
                ContainsKind(kinds, diagram.Kind))
            {
                return view.Keyword;
            }
        }

        return null;
    }

    private static bool ContainsKind(IReadOnlyList<string> kinds, string kind) =>
        !string.IsNullOrWhiteSpace(kind) &&
        kinds.Contains(kind, StringComparer.OrdinalIgnoreCase);
}

using DashSpec.Abstractions.Viewer;
using Microsoft.FSharp.Core;

namespace DashSpec.Execution.Runtime;

/// <summary>
/// Applies the viewer layer to one card (dash/presentation/viewer-local-overrides). Accepted viewer
/// values are written over the card's own presentation block, which already outranks the diagram's
/// legacy keys and the preset in the existing cascade; the card's data (source, filters, diagram)
/// is never touched and the original card is returned unchanged when nothing applies.
/// </summary>
public static class ViewerCardOverlay
{
    public static CardDefinition Apply(
        CardDefinition card,
        IReadOnlyDictionary<string, string> viewerLayer,
        IReadOnlyList<ViewerPropertyDeclaration> declarations)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(viewerLayer);
        ArgumentNullException.ThrowIfNull(declarations);

        var accepted = viewerLayer
            .Where(pair => declarations.Any(d =>
                d.Name.Equals(pair.Key, StringComparison.OrdinalIgnoreCase) && d.Accepts(pair.Value)))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
        if (accepted.Count == 0)
        {
            return card;
        }

        var block = card.Presentation?.Value;
        var authoredOwn = block?.Properties ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var merged = ViewerOverlay.Apply(authoredOwn, accepted, declarations);
        var overlaid = new PresentationBlock(block?.UsePreset, merged);
        return card.WithPresentation(FSharpOption<PresentationBlock>.Some(overlaid));
    }
}

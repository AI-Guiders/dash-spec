using AIGuiders.Platform.Combinations;
using AIGuiders.Platform.Combinations.Overlay;
using DashSpec.Abstractions.Viewer;

namespace DashSpec.Execution.Runtime;

/// <summary>
/// The viewer layer over the authored presentation. Viewer values replace authored ones
/// field by field (FieldOverlay semantics); a value the provider does not accept, or a
/// property nobody declared, is dropped and the authored value stays.
/// </summary>
public static class ViewerOverlay
{
    public sealed class Layer
    {
        public Dictionary<string, string> Values { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public static OverlayPolicy<Layer> Policy { get; } = OverlayProfile
        .For<Layer>("viewer-presentation", CombinationSemantics.OverlayWins)
        .Rule((baseline, overlay) =>
        {
            var merged = new Dictionary<string, string>(baseline.Values, StringComparer.OrdinalIgnoreCase);
            foreach (var (key, value) in overlay.Values)
            {
                merged[key] = value;
            }

            return new Layer { Values = merged };
        })
        .Build();

    public static IReadOnlyDictionary<string, string> Apply(
        IReadOnlyDictionary<string, string> authored,
        IReadOnlyDictionary<string, string> viewer,
        IReadOnlyList<ViewerPropertyDeclaration> declarations)
    {
        ArgumentNullException.ThrowIfNull(authored);
        ArgumentNullException.ThrowIfNull(viewer);
        ArgumentNullException.ThrowIfNull(declarations);

        var accepted = new Layer();
        foreach (var (key, value) in viewer)
        {
            var declaration = declarations.FirstOrDefault(d => d.Name.Equals(key, StringComparison.OrdinalIgnoreCase));
            if (declaration is not null && declaration.Accepts(value))
            {
                accepted.Values[declaration.Name] = value;
            }
        }

        var baseline = new Layer { Values = new Dictionary<string, string>(authored, StringComparer.OrdinalIgnoreCase) };
        return Policy.Combinator(baseline, accepted).Values;
    }
}

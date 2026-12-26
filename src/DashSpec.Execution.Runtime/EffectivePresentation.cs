namespace DashSpec.Execution.Runtime;

/// <summary>Which layer supplied an effective presentation property.</summary>
public enum PresentationSource
{
    Author,
    ViewerFamily,
    ViewerKind,
}

public sealed record EffectivePresentationValue(string Value, PresentationSource Source);

/// <summary>
/// The resolved presentation of a card: one value per property plus the layer it came from.
/// Renderers and viewers consume this result instead of rebuilding the property bag.
/// </summary>
public sealed class EffectivePresentation
{
    private readonly IReadOnlyDictionary<string, EffectivePresentationValue> _values;
    private readonly IReadOnlyDictionary<string, string> _properties;

    public EffectivePresentation(IReadOnlyDictionary<string, EffectivePresentationValue> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        _values = values;
        _properties = values.ToDictionary(pair => pair.Key, pair => pair.Value.Value, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyDictionary<string, EffectivePresentationValue> Values => _values;

    public IReadOnlyDictionary<string, string> Properties => _properties;

    public bool TryGetValue(string property, out EffectivePresentationValue value) =>
        _values.TryGetValue(property, out value!);

    public EffectivePresentationValue? Get(string property) =>
        _values.TryGetValue(property, out var value) ? value : null;
}

public static class PresentationResolver
{
    /// <summary>
    /// Merges the diagram author presentation and optional viewer layers in order:
    /// author preset/inline diagram presentation → viewer family → viewer kind. Each property
    /// keeps the layer that supplied it.
    /// </summary>
    public static EffectivePresentation Resolve(
        CardDefinition card,
        SpecLibrary? library,
        IReadOnlyDictionary<string, string>? viewerFamily = null,
        IReadOnlyDictionary<string, string>? viewerKind = null)
    {
        ArgumentNullException.ThrowIfNull(card);

        var values = new Dictionary<string, EffectivePresentationValue>(StringComparer.OrdinalIgnoreCase);
        var block = card.Presentation?.Value;
        if (block is not null)
        {
            if (!string.IsNullOrWhiteSpace(block.UsePreset?.Value) &&
                library?.TryGetPresentation(block.UsePreset.Value) is { } preset)
            {
                foreach (var (key, value) in preset)
                {
                    values[key] = new EffectivePresentationValue(value, PresentationSource.Author);
                }
            }

            foreach (var (key, value) in block.Properties)
            {
                if (!string.Equals(key, "use", StringComparison.OrdinalIgnoreCase))
                {
                    values[key] = new EffectivePresentationValue(value, PresentationSource.Author);
                }
            }
        }

        Absorb(values, viewerFamily, PresentationSource.ViewerFamily);
        Absorb(values, viewerKind, PresentationSource.ViewerKind);
        return new EffectivePresentation(values);
    }

    private static void Absorb(
        Dictionary<string, EffectivePresentationValue> values,
        IReadOnlyDictionary<string, string>? layer,
        PresentationSource source)
    {
        if (layer is null)
        {
            return;
        }

        foreach (var (key, value) in layer)
        {
            values[key] = new EffectivePresentationValue(value, source);
        }
    }
}

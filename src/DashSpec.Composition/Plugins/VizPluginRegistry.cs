using DashSpec.Abstractions.Viz;

namespace DashSpec.Composition.Plugins;

/// <summary>
/// Renderer resolution (presentation/render-stack/stack-choice-and-theme-token, presentation/render-stack/renderer-resolution): the author never picks
/// a renderer. Each renderer declares the families it draws; one family has one renderer. A family
/// declared twice fails at construction — at host start, not when a card renders.
/// </summary>
public sealed class VizPluginRegistry
{
    private readonly IReadOnlyDictionary<string, string> _owners;

    public VizPluginRegistry(IEnumerable<IVizPlugin> plugins)
    {
        var owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var plugin in plugins)
        {
            foreach (var family in plugin.Families)
            {
                if (!owners.TryAdd(family, plugin.Id))
                {
                    throw new InvalidOperationException(
                        $"Data family '{family}' is declared by two renderers: '{owners[family]}' and '{plugin.Id}'.");
                }
            }
        }

        _owners = owners;
    }

    public string Resolve(string family) =>
        _owners.TryGetValue(family, out var id)
            ? id
            : throw new InvalidOperationException(
                $"No renderer draws data family '{family}'. Declared families: {string.Join(", ", _owners.Keys.Order())}.");
}
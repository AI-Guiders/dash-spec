using DashSpec.Abstractions.Viewer;

namespace DashSpec.Execution.Runtime;

/// <summary>Writes one viewer-preference cookie in the browser; null or empty value removes it.</summary>
public interface IViewerCookieWriter
{
    Task WriteAsync(string name, string? value);
}

public enum ViewerSetOutcome
{
    Saved,
    Rejected,
    TooLarge,
}

/// <summary>One target's (diagram kind or family) saved overrides, as listed in the viewer's settings.</summary>
public sealed record ViewerSavedLayer(string Target, IReadOnlyDictionary<string, string> Values);

/// <summary>
/// The viewer's saved layer for the session (presentation/viewer/local-overrides). A layer belongs to a
/// diagram kind (<c>heatmap</c>) or family (<c>matrix</c>), never to one card, so every card of a kind in the
/// viewer's session looks the same. For a card the family layer applies first and the kind layer over it.
/// </summary>
public sealed class ViewerPreferences(
    IReadOnlyList<ViewerPropertyDeclaration> declarations,
    IViewerCookieWriter writer)
{
    private readonly Dictionary<string, Dictionary<string, string>> _layers = new(StringComparer.OrdinalIgnoreCase);

    public event Action? Changed;

    /// <summary>Raised with the target whose layer changed.</summary>
    public event Action<string>? TargetChanged;

    public IReadOnlyList<ViewerPropertyDeclaration> Declarations => declarations;

    public void Seed(IEnumerable<KeyValuePair<string, string>> requestCookies)
    {
        var cookies = requestCookies as IReadOnlyCollection<KeyValuePair<string, string>> ?? requestCookies.ToList();
        _layers.Clear();
        foreach (var (target, layer) in ViewerPreferenceCookies.Collect(cookies))
        {
            var accepted = layer
                .Where(p => declarations.Any(d => d.Name.Equals(p.Key, StringComparison.OrdinalIgnoreCase) && d.Accepts(p.Value)))
                .ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
            if (accepted.Count > 0)
            {
                _layers[target] = accepted;
            }
        }

        // Surface-wide viewer settings used to live in their own cookies before they became app-target viewer
        // properties (presentation/render-stack/effective-theme): carry those choices over.
        CarryLegacyCookie(cookies, DashSpec.Abstractions.Viz.IRenderStackSettings.ViewerCookieName, "theme");
        CarryLegacyCookie(cookies, "dashspec_tile_density", "tile_density");
    }

    private void CarryLegacyCookie(
        IReadOnlyCollection<KeyValuePair<string, string>> cookies,
        string cookieName,
        string property)
    {
        foreach (var (name, value) in cookies)
        {
            if (!string.Equals(name, cookieName, StringComparison.Ordinal) || string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            var declaration = declarations.FirstOrDefault(d => d.Name.Equals(property, StringComparison.OrdinalIgnoreCase));
            if (declaration is null || !declaration.Accepts(value.Trim()))
            {
                continue;
            }

            if (!_layers.TryGetValue(ViewerAppTargets.Target, out var appLayer))
            {
                appLayer = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                _layers[ViewerAppTargets.Target] = appLayer;
            }

            appLayer.TryAdd(property, value.Trim());
        }
    }

    public IReadOnlyDictionary<string, string> LayerFor(string target) =>
        _layers.TryGetValue(target, out var layer)
            ? layer
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>The side the viewer chose for slots carrying <paramref name="role"/>, or null when none was chosen.</summary>
    public SlotSide? SideOf(string role) =>
        LayerFor(SlotRoleTargets.For(role)).TryGetValue("position", out var word) ? SlotPosition.ParseSide(word) : null;

    public IReadOnlyList<ViewerSavedLayer> All() =>
        [.. _layers.Select(p => new ViewerSavedLayer(p.Key, p.Value))];

    /// <summary>The effective presentation with the family layer applied, then the kind layer over it.</summary>
    public EffectivePresentation Resolve(CardDefinition card, SpecLibrary? library, string kind, string family) =>
        PresentationResolver.Resolve(card, library, LayerFor(family), LayerFor(kind));

    /// <summary>Saves <paramref name="value"/> for the property, or clears it when null.</summary>
    public async Task<ViewerSetOutcome> SetAsync(string target, string property, string? value)
    {
        var declaration = declarations.FirstOrDefault(d => d.Name.Equals(property, StringComparison.OrdinalIgnoreCase));
        if (declaration is null || (value is not null && !declaration.Accepts(value)))
        {
            return ViewerSetOutcome.Rejected;
        }

        var next = new Dictionary<string, string>(LayerFor(target), StringComparer.OrdinalIgnoreCase);
        if (value is null)
        {
            next.Remove(declaration.Name);
        }
        else
        {
            next[declaration.Name] = value;
        }

        if (!ViewerPreferenceCookies.Fits(next))
        {
            return ViewerSetOutcome.TooLarge;
        }

        await PersistAsync(target, next).ConfigureAwait(false);
        return ViewerSetOutcome.Saved;
    }

    public Task ResetTargetAsync(string target) =>
        PersistAsync(target, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

    public async Task ResetAllAsync()
    {
        foreach (var target in _layers.Keys.ToList())
        {
            await ResetTargetAsync(target).ConfigureAwait(false);
        }
    }

    private async Task PersistAsync(string target, Dictionary<string, string> layer)
    {
        if (layer.Count == 0)
        {
            _layers.Remove(target);
        }
        else
        {
            _layers[target] = layer;
        }

        await writer.WriteAsync(ViewerPreferenceCookies.Name(target), ViewerPreferenceCookies.Encode(layer))
            .ConfigureAwait(false);
        Changed?.Invoke();
        TargetChanged?.Invoke(target);
    }
}

using DashSpec.Abstractions.Viewer;

namespace DashSpec.Execution.Runtime;

/// <summary>Writes one viewer-preference cookie in the browser; null or empty value removes it.</summary>
public interface IViewerCookieWriter
{
    Task WriteAsync(string name, string? value);
}

/// <summary>One card's saved overrides, as listed in the viewer's settings.</summary>
public sealed record ViewerSavedLayer(string EntryId, string CardId, IReadOnlyDictionary<string, string> Values);

public enum ViewerSetOutcome
{
    Saved,
    Rejected,
    TooLarge,
}

/// <summary>
/// The viewer's saved layer for the session (dash/presentation/viewer-local-overrides): seeded from
/// the request cookies, changed through <see cref="SetAsync"/> / reset, persisted by the cookie
/// writer, applied to cards by <see cref="Apply"/>. Never touches report data.
/// </summary>
public sealed class ViewerPreferences(
    IReadOnlyList<ViewerPropertyDeclaration> declarations,
    IViewerCookieWriter writer)
{
    private readonly Dictionary<(string EntryId, string CardId), Dictionary<string, string>> _layers = [];

    public event Action? Changed;

    /// <summary>Raised with the entry and card whose layer changed, so only that card refreshes.</summary>
    public event Action<string, string>? CardChanged;

    public IReadOnlyList<ViewerPropertyDeclaration> Declarations => declarations;

    public void Seed(IEnumerable<KeyValuePair<string, string>> requestCookies)
    {
        _layers.Clear();
        foreach (var (key, layer) in ViewerPreferenceCookies.Collect(requestCookies))
        {
            var accepted = layer
                .Where(p => declarations.Any(d => d.Name.Equals(p.Key, StringComparison.OrdinalIgnoreCase) && d.Accepts(p.Value)))
                .ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
            if (accepted.Count > 0)
            {
                _layers[key] = accepted;
            }
        }
    }

    public IReadOnlyDictionary<string, string> LayerFor(string entryId, string cardId) =>
        _layers.TryGetValue((entryId, cardId), out var layer)
            ? layer
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<ViewerSavedLayer> All() =>
        [.. _layers.Select(p => new ViewerSavedLayer(p.Key.EntryId, p.Key.CardId, p.Value))];

    public CardDefinition Apply(string entryId, CardDefinition card) =>
        _layers.TryGetValue((entryId, card.Id), out var layer)
            ? ViewerCardOverlay.Apply(card, layer, declarations)
            : card;

    /// <summary>Saves <paramref name="value"/> for the property, or clears it when null.</summary>
    public async Task<ViewerSetOutcome> SetAsync(string entryId, string cardId, string property, string? value)
    {
        var declaration = declarations.FirstOrDefault(d => d.Name.Equals(property, StringComparison.OrdinalIgnoreCase));
        if (declaration is null || (value is not null && !declaration.Accepts(value)))
        {
            return ViewerSetOutcome.Rejected;
        }

        var next = new Dictionary<string, string>(LayerFor(entryId, cardId), StringComparer.OrdinalIgnoreCase);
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

        await PersistAsync(entryId, cardId, next).ConfigureAwait(false);
        return ViewerSetOutcome.Saved;
    }

    public Task ResetCardAsync(string entryId, string cardId) =>
        PersistAsync(entryId, cardId, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

    public async Task ResetAllAsync()
    {
        foreach (var key in _layers.Keys.ToList())
        {
            await PersistAsync(key.EntryId, key.CardId, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase))
                .ConfigureAwait(false);
        }
    }

    public async Task ResetEntryAsync(string entryId)
    {
        foreach (var key in _layers.Keys.Where(k => k.EntryId == entryId).ToList())
        {
            await PersistAsync(key.EntryId, key.CardId, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase))
                .ConfigureAwait(false);
        }
    }

    private async Task PersistAsync(string entryId, string cardId, Dictionary<string, string> layer)
    {
        if (layer.Count == 0)
        {
            _layers.Remove((entryId, cardId));
        }
        else
        {
            _layers[(entryId, cardId)] = layer;
        }

        await writer.WriteAsync(ViewerPreferenceCookies.Name(entryId, cardId), ViewerPreferenceCookies.Encode(layer))
            .ConfigureAwait(false);
        Changed?.Invoke();
        CardChanged?.Invoke(entryId, cardId);
    }
}

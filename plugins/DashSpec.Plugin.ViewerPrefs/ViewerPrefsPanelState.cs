namespace DashSpec.Plugin.ViewerPrefs;

/// <summary>Which cards have their "My view" panel open. Kept per session because a card's chrome is
/// recreated whenever the card re-renders (for example right after a preference changes).</summary>
public sealed class ViewerPrefsPanelState
{
    private readonly HashSet<string> _open = new(StringComparer.OrdinalIgnoreCase);

    public bool IsOpen(string cardId) => _open.Contains(cardId);

    public void Toggle(string cardId)
    {
        if (!_open.Remove(cardId))
        {
            _open.Add(cardId);
        }
    }
}

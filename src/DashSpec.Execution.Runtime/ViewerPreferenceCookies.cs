using System.Text;

namespace DashSpec.Execution.Runtime;

/// <summary>
/// Cookie storage of the viewer layer (dash/presentation/viewer-local-overrides): one cookie per
/// card with overrides. The name carries the catalog entry and card id (hex, so any id is a
/// valid cookie name), the value is a versioned compact document <c>v1|key=value|key=value</c>
/// with every part percent-encoded.
/// </summary>
public static class ViewerPreferenceCookies
{
    public const string Prefix = "dsvp.";

    public const int MaxValueLength = 3800;

    private const string Version = "v1";

    public static string Name(string entryId, string cardId) =>
        $"{Prefix}{ToHex(entryId)}.{ToHex(cardId)}";

    public static bool TryParseName(string name, out string entryId, out string cardId)
    {
        entryId = cardId = string.Empty;
        if (!name.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var parts = name[Prefix.Length..].Split('.');
        if (parts.Length != 2 || !TryFromHex(parts[0], out var entry) || !TryFromHex(parts[1], out var card))
        {
            return false;
        }

        entryId = entry;
        cardId = card;
        return true;
    }

    public static string Encode(IReadOnlyDictionary<string, string> values)
    {
        if (values.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder(Version);
        foreach (var (key, value) in values.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            sb.Append('|').Append(Escape(key)).Append('=').Append(Escape(value));
        }

        return sb.ToString();
    }

    public static bool Fits(IReadOnlyDictionary<string, string> values) =>
        Encode(values).Length <= MaxValueLength;

    public static bool TryDecode(string? raw, out Dictionary<string, string> values)
    {
        values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(raw))
        {
            return false;
        }

        var parts = raw.Split('|');
        if (parts[0] != Version || parts.Length < 2)
        {
            return false;
        }

        var parsed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in parts.Skip(1))
        {
            var eq = part.IndexOf('=');
            if (eq <= 0)
            {
                return false;
            }

            parsed[Unescape(part[..eq])] = Unescape(part[(eq + 1)..]);
        }

        values = parsed;
        return true;
    }

    public static IReadOnlyDictionary<(string EntryId, string CardId), Dictionary<string, string>> Collect(
        IEnumerable<KeyValuePair<string, string>> cookies)
    {
        var result = new Dictionary<(string, string), Dictionary<string, string>>();
        foreach (var (name, value) in cookies)
        {
            if (TryParseName(name, out var entry, out var card) && TryDecode(value, out var layer))
            {
                result[(entry, card)] = layer;
            }
        }

        return result;
    }

    private static string ToHex(string text) =>
        Convert.ToHexString(Encoding.UTF8.GetBytes(text)).ToLowerInvariant();

    private static bool TryFromHex(string text, out string value)
    {
        value = string.Empty;
        if (text.Length == 0 || text.Length % 2 != 0 || !text.All(Uri.IsHexDigit))
        {
            return false;
        }

        value = Encoding.UTF8.GetString(Convert.FromHexString(text));
        return true;
    }

    private static string Escape(string text)
    {
        var sb = new StringBuilder();
        foreach (var b in Encoding.UTF8.GetBytes(text))
        {
            var c = (char)b;
            if (b < 0x80 && (char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.'))
            {
                sb.Append(c);
            }
            else
            {
                sb.Append('%').Append(b.ToString("X2"));
            }
        }

        return sb.ToString();
    }

    private static string Unescape(string text)
    {
        var bytes = new List<byte>();
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '%' && i + 2 < text.Length && Uri.IsHexDigit(text[i + 1]) && Uri.IsHexDigit(text[i + 2]))
            {
                bytes.Add(Convert.ToByte(text.Substring(i + 1, 2), 16));
                i += 2;
            }
            else
            {
                bytes.AddRange(Encoding.UTF8.GetBytes(text[i].ToString()));
            }
        }

        return Encoding.UTF8.GetString([.. bytes]);
    }
}

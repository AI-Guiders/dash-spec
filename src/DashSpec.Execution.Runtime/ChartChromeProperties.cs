

namespace DashSpec.Execution.Runtime;

public static class ChartChromeProperties
{
    public static Dictionary<string, string> Merge(CardDefinition card, SpecLibrary? library) =>
        new(PresentationResolver.Resolve(card, library).Properties, StringComparer.OrdinalIgnoreCase);

    public static bool TryGetPercentCap(
        CardDefinition card,
        SpecLibrary? library,
        out double cap)
    {
        cap = 0;
        var merged = Merge(card, library);
        return TryReadAxisMax(merged, "y_max", out cap) ||
               TryReadAxisMax(merged, "value_axis_max", out cap);
    }

    private static bool TryReadAxisMax(
        IReadOnlyDictionary<string, string> properties,
        string key,
        out double value)
    {
        value = 0;
        return properties.TryGetValue(key, out var raw) &&
               double.TryParse(
                   raw,
                   System.Globalization.NumberStyles.Float,
                   System.Globalization.CultureInfo.InvariantCulture,
                   out value) &&
               value > 0;
    }
}

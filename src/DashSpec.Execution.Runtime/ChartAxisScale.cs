

namespace DashSpec.Execution.Runtime;

/// <summary>
/// Linear axis scale for line/bar measure.
/// Written as <c>scale_value</c> in the card's presentation.
/// </summary>
public enum ChartAxisScale
{
    Decimal,
    Integer,
    Percent,
}

public static class ChartAxisScaleParser
{
    public static ChartAxisScale ParseScale(string? raw) =>
        raw?.Trim().ToLowerInvariant() switch
        {
            "integer" or "int" or "count" => ChartAxisScale.Integer,
            "percent" or "pct" or "percentage" or "%" => ChartAxisScale.Percent,
            "decimal" or "number" or "float" or "auto" => ChartAxisScale.Decimal,
            null or "" => ChartAxisScale.Decimal,
            _ => throw new DashSpecParseException(
                $"Unknown axis scale '{raw}'. Use integer, decimal, or percent."),
        };

    /// <summary>Scale for the numeric measure binding (<c>value</c> / <c>y</c>).</summary>
    public static ChartAxisScale ResolveValueAxis(IReadOnlyDictionary<string, string> properties) =>
        properties.TryGetValue("scale_value", out var scaleValue)
            ? ParseScale(scaleValue)
            : ChartAxisScale.Decimal;
}

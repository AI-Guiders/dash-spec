using AngleSharp.Css.Parser;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>Parses an inline style into its CSS declarations, through the CSSOM parser (not string search).</summary>
internal static class CssStyle
{
    public static IReadOnlyDictionary<string, string> Parse(string style)
    {
        var declaration = new CssParser().ParseDeclaration(style)
            ?? throw new InvalidOperationException($"CSS is not a declaration block: {style}");
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < declaration.Length; i++)
        {
            var name = declaration[i];
            values[name] = declaration.GetPropertyValue(name).Trim();
        }

        return values;
    }

    public static void AssertEquals(IReadOnlyDictionary<string, string> expected, string style)
    {
        var actual = Parse(style);
        Assert.Equal(
            expected.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase).ToArray(),
            actual.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase).ToArray());
    }
}

using System.Globalization;

namespace DashSpec.Abstractions.Viewer;

/// <summary>
/// A presentation property a provider (core or viz plugin) lets the viewer override
/// (dash/presentation/viewer-local-overrides). The provider owns the name, the value
/// type and the accepted values; the authored cascade owns the default.
/// </summary>
public sealed record ViewerPropertyDeclaration(string Name, Func<string, bool> Accepts)
{
    public static ViewerPropertyDeclaration Integer(string name, int min, int max) =>
        new(name, value => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)
            && n >= min && n <= max);

    public static ViewerPropertyDeclaration Choice(string name, params string[] values) =>
        new(name, value => values.Contains(value, StringComparer.OrdinalIgnoreCase));

    public static ViewerPropertyDeclaration Flag(string name) =>
        new(name, value => value.Equals("true", StringComparison.OrdinalIgnoreCase)
            || value.Equals("false", StringComparison.OrdinalIgnoreCase));
}

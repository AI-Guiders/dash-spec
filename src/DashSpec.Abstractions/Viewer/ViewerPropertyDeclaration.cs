using System.Globalization;

namespace DashSpec.Abstractions.Viewer;

/// <summary>
/// A presentation property a provider (core or viz plugin) lets the viewer override
/// (dash/presentation/viewer-local-overrides). The provider owns the name, the value
/// type, the accepted values and the diagrams it applies to; the authored cascade owns the
/// default and module texts own the label (key = <c>&lt;diagram&gt;.&lt;property&gt;</c>).
/// </summary>
/// <summary>The kind of input the viewer is offered for a property.</summary>
public enum ViewerInputKind
{
    Text,
    Number,
    Choice,
    Flag,
}

public sealed record ViewerPropertyDeclaration(
    string Name,
    Func<string, bool> Accepts,
    IReadOnlyList<string> AppliesTo)
{
    public ViewerPropertyDeclaration(string name, Func<string, bool> accepts)
        : this(name, accepts, [])
    {
    }

    public ViewerInputKind Input { get; init; } = ViewerInputKind.Text;

    public int? Min { get; init; }

    public int? Max { get; init; }

    public IReadOnlyList<string> Options { get; init; } = [];

    public static ViewerPropertyDeclaration Integer(string name, int min, int max) =>
        new(name, value => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)
            && n >= min && n <= max)
        {
            Input = ViewerInputKind.Number,
            Min = min,
            Max = max,
        };

    public static ViewerPropertyDeclaration Choice(string name, params string[] values) =>
        new(name, value => values.Contains(value, StringComparer.OrdinalIgnoreCase))
        {
            Input = ViewerInputKind.Choice,
            Options = values,
        };

    public static ViewerPropertyDeclaration Flag(string name) =>
        new(name, value => value.Equals("true", StringComparison.OrdinalIgnoreCase)
            || value.Equals("false", StringComparison.OrdinalIgnoreCase))
        {
            Input = ViewerInputKind.Flag,
            Options = ["true", "false"],
        };

    /// <summary>Diagram kinds (<c>heatmap</c>, <c>table</c>…) or data families (<c>chart</c>, <c>matrix</c>…).</summary>
    public ViewerPropertyDeclaration WithAppliesTo(params string[] targets) => this with { AppliesTo = targets };

    public bool AppliesToDiagram(string kind, string family) =>
        AppliesTo.Any(t => t.Equals(kind, StringComparison.OrdinalIgnoreCase)
            || t.Equals(family, StringComparison.OrdinalIgnoreCase));
}

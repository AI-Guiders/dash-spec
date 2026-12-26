using DashSpec.Abstractions.Viewer;
using DashSpec.Modeling.Parse.Texts;

namespace DashSpec.Execution.Runtime;

/// <summary>
/// Human labels of viewer-overridable properties. A label is a module-texts entry whose key is the
/// property as the author writes it under its diagram: <c>heatmap.visible_rows</c> (kind) or
/// <c>chart.stacked</c> (family). No second vocabulary exists for the viewer.
/// </summary>
public static class ViewerPropertyLabels
{
    public static string? TryLabel(string diagramOrFamily, string property, string language)
    {
        var key = $"{diagramOrFamily}.{property}";
        var label = SurfaceTextCatalog.ForLanguage(language).Get(key);
        return string.Equals(label, key, StringComparison.Ordinal) ? null : label;
    }

    /// <summary>The label for a card: its own diagram kind first, then its data family; the raw name when none is written.</summary>
    public static string LabelFor(string kind, string family, string property, string language) =>
        TryLabel(kind, property, language) ?? TryLabel(family, property, language) ?? property;

    /// <summary>The unit the value is counted in (<c>chart.width.unit</c>): kind first, then family; null when none is written.</summary>
    public static string? TryUnit(string kind, string family, string property, string language) =>
        TryLabel(kind, $"{property}.unit", language) ?? TryLabel(family, $"{property}.unit", language);

    /// <summary>What a setting means when the card carries no explicit value (<c>chart.width.auto</c>): kind first, then family.</summary>
    public static string? TryPlaceholder(string kind, string family, string property, string language) =>
        TryLabel(kind, $"{property}.auto", language) ?? TryLabel(family, $"{property}.auto", language);

    /// <summary>The name of one value of a choice (<c>chart.legend.top</c>): kind first, then family.</summary>
    public static string? TryOptionLabel(string kind, string family, string property, string value, string language) =>
        TryLabel(kind, $"{property}.{value}", language) ?? TryLabel(family, $"{property}.{value}", language);

    public static string Label(string diagram, string property, string language) =>
        TryLabel(diagram, property, language) ?? property;

    public static IReadOnlyList<ViewerPropertyDeclaration> ForDiagram(
        IEnumerable<ViewerPropertyDeclaration> declarations,
        string kind,
        string family) =>
        [.. declarations.Where(d => d.AppliesToDiagram(kind, family))];
}

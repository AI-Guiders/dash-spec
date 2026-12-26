

namespace DashSpec.Execution.Runtime;

/// <summary>Diagram / chart composition merge entry point (compiler/resolution/registry, Registry v1 — composition &amp; chrome; presentation/card/chart-chrome-merge).</summary>
public static class CompositionResolution
{
    public static EffectivePresentation ResolvePresentation(
        CardDefinition card,
        SpecLibrary? library,
        IReadOnlyDictionary<string, string>? viewerFamily = null,
        IReadOnlyDictionary<string, string>? viewerKind = null) =>
        PresentationResolver.Resolve(card, library, viewerFamily, viewerKind);

    public static IReadOnlyDictionary<string, string> ResolveChartChromeProperties(
        CardDefinition card,
        SpecLibrary? library) =>
        ChartChromeProperties.Merge(card, library);

    public static ChartPresentation ResolveChartPresentation(
        CardDefinition card,
        SpecLibrary? library) =>
        CardChromeResolver.ResolveChartPresentation(card, library);

    public static SeriesTransformSettings? ResolveSeriesTransform(
        CardDefinition card,
        SpecLibrary? library) =>
        CardChromeResolver.ResolveSeriesTransform(card, library);

    public static int ResolveMatrixHeightPx(CardDefinition card, SpecLibrary? library) =>
        CardChromeResolver.ResolveMatrixHeightPx(card, library);

    public static int? ResolveVisibleRows(CardDefinition card, SpecLibrary? library) =>
        CardChromeResolver.ResolveVisibleRows(card, library);

    public static TablePresentation ResolveTablePresentation(CardDefinition card, SpecLibrary? library) =>
        CardChromeResolver.ResolveTablePresentation(card, library);
}

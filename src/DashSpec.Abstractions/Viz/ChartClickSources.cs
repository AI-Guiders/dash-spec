namespace DashSpec.Abstractions.Viz;

/// <summary>
/// Chart click sources (presentation/card-click/sourced-clicks): the word for a click on a series point of a
/// category chart (bar, line, pie). The parse-time registry (KnownClickSources) is fed from these words.
/// </summary>
public static class ChartClickSources
{
    /// <summary>A series point click (the point's category label rides XLabel and YLabel).</summary>
    public const string Point = "point";
}
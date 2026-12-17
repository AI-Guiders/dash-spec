using DashSpec.Execution.Runtime;

namespace DashSpec.Viz.Platform;

/// <summary>Blazor viewer session; extends <see cref="IReportSession"/> (ADR-0099 B3.1).</summary>
public interface IDashboardSession : IReportSession
{
    /// <summary>The card with the viewer's saved presentation layer applied (dash/presentation/viewer-local-overrides).</summary>
    CardDefinition ApplyViewerPreferences(CardDefinition card);
}

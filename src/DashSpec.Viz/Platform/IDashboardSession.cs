using DashSpec.Execution.Runtime;

namespace DashSpec.Viz.Platform;

/// <summary>Blazor viewer session; extends <see cref="IReportSession"/> (viewer-migration-checklist, step B3.1).</summary>
public interface IDashboardSession : IReportSession
{
    /// <summary>The card with the viewer's saved presentation layer applied (presentation/viewer/local-overrides).</summary>
    CardDefinition ApplyViewerPreferences(CardDefinition card);

    /// <summary>The card's interior planned with the sides the viewer chose for slot roles; null when none applies.</summary>
    IReadOnlyList<DashSpec.Modeling.Parse.Layout.Slot>? ViewerInteriorFor(string cardId);

    /// <summary>The diagram kind and data family the viewer's saved settings are keyed by for this card.</summary>
    (string Kind, string Family) ViewerTargets(CardDefinition card);
}

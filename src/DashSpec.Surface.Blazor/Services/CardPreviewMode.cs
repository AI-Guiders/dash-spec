namespace DashSpec.Surface.Blazor.Services;

/// <summary>
/// plugins/input/input-module (input.preview-shows-the-kind-view): the diagram kinds a session previews. An embedded
/// report that previews a kind sets them for its own scope; the session then shows every card whose primary diagram
/// is of a kind in its simplified form (<see cref="DashSpec.Execution.Runtime.CardPreviewApplier"/>). Empty — an
/// ordinary report session: cards are shown as they are.
/// </summary>
public sealed class CardPreviewMode
{
    public IReadOnlyList<string> Kinds { get; set; } = [];
}

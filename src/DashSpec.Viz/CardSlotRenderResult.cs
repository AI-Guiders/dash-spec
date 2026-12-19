using DashSpec.Execution.Runtime;

namespace DashSpec.Viz;

public sealed record CardSlotRenderResult(
    string SlotRef,
    string DiagramKind,
    string DataFamily,
    string RenderPluginId,
    string? SlotTitle = null,
    bool AwaitingClick = false,
    string? AwaitingSource = null,
    string? Error = null,
    ReportFormatDefaults? FormatDefaults = null,
    DataFlowExecutionPath? FlowPath = null,
    string? EmptyMessage = null,
    DashSpec.Modeling.Parse.Card.CardClickBehaviour? ClickBehaviour = null,
    IReadOnlyList<DashSpec.Modeling.Parse.Card.CardClickHandler>? ClickHandlers = null,
    object? Payload = null,
    /// <summary>The role the slot has in the card (drill, detail), or null.</summary>
    string? Role = null)
{
    public T? PayloadOf<T>(FamilyKey<T> key)
        where T : class =>
        string.Equals(DataFamily, key.Id, StringComparison.OrdinalIgnoreCase) ? Payload as T : null;
}

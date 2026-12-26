using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Core;

namespace DashSpec.Viz;

public sealed record CardSlotRenderResult(
    string SlotRef,
    string DiagramKind,
    string DataFamily,
    string RenderPluginId,
    string? SlotTitle = null,
    bool AwaitingClick = false,
    /// <summary>The surfaces a click that fills this slot comes from (null — any surface, the generic <c>on click</c>);
    /// several — a switch slot served by several reactions. The awaiting hint names them.</summary>
    IReadOnlyList<ClickSurface?>? AwaitingSurfaces = null,
    DashSpec.Compiler.Contract.DashSpecError? Error = null,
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

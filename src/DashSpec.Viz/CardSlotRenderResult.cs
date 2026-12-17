using DashSpec.Execution.Runtime;

namespace DashSpec.Viz;

public sealed record CardSlotRenderResult(
    string SlotRef,
    string DiagramKind,
    string DataFamily,
    string RenderPluginId,
    ChartPayload? Chart = null,
    TablePayload? Table = null,
    MatrixPayload? Matrix = null,
    GanttPayload? Gantt = null,
    MatrixPresentation? MatrixPresentation = null,
    TablePresentation? TablePresentation = null,
    string? SlotTitle = null,
    bool AwaitingClick = false,
    string? AwaitingSource = null,
    string? Error = null,
    ReportFormatDefaults? FormatDefaults = null,
    DataFlowExecutionPath? FlowPath = null,
    ChartPresentation? ChartPresentation = null,
    ChartPayload? DetailChart = null,
    MatrixPayload? DetailMatrix = null,
    string? EmptyMessage = null,
    DashSpec.Modeling.Parse.Card.CardClickBehaviour? ClickBehaviour = null,
    IReadOnlyList<DashSpec.Modeling.Parse.Card.CardClickHandler>? ClickHandlers = null,
    object? Payload = null)
{
    public T? PayloadOf<T>(FamilyKey<T> key)
        where T : class =>
        string.Equals(DataFamily, key.Id, StringComparison.OrdinalIgnoreCase) ? Payload as T : null;
}

// Runtime interaction DTO for heatmap-cell click drill (presentation/card-click/bounded-interactions / presentation/card/cell-drill-tabular-payload).
// Not spec model: it moved out of the retired DashSpec.Core.Model namespace (compiler/modeling-execution/split-fsharp).
namespace DashSpec.Core.Interaction;

using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Core;

public sealed record HeatmapCellContext(
    int Yi,
    int Xi,
    string XLabel,
    string YLabel,
    double? Value,
    string? TooltipRaw,
    DateTime? XBucketUtc = null,
    DateTime? XBucketEndUtc = null,
    // presentation/card-click: where the click came from — the slot of the card and what was clicked in it (the
    // diagram as a whole or one of its elements). Which reaction answers it is CardClickResolution.
    ClickOrigin? Origin = null,
    // Граф (G), которым были получены данные этой ячейки: клик-значения — в его
    // display-кадре, поэтому для фильтров по storage-колонкам применяется G⁻¹.
    DataFlowExecutionPath? FlowPath = null,
    // <C-LMB> (Ctrl / Cmd + Left Mouse Button): accumulate/toggle filter values across
    // sequential clicks instead of clearing sibling field filters.
    bool AccumulateFilters = false);

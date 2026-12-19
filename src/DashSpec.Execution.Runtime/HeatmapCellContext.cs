// Runtime interaction DTO for heatmap-cell click drill (presentation/card-click/bounded-interactions / presentation/card/cell-drill-tabular-payload).
// Not spec model: it moved out of the retired DashSpec.Core.Model namespace (compiler/modeling-execution/split-fsharp).
namespace DashSpec.Core.Interaction;

using DashSpec.Execution.Runtime;

public sealed record HeatmapCellContext(
    int Yi,
    int Xi,
    string XLabel,
    string YLabel,
    double? Value,
    string? TooltipRaw,
    DateTime? XBucketUtc = null,
    DateTime? XBucketEndUtc = null,
    // presentation/card-click/sourced-clicks: click source — the plugin-declared surface that was clicked
    // (e.g. matrix "category item"); null = the generic click (cells, chart categories).
    string? ClickSource = null,
    // Граф (G), которым были получены данные этой ячейки: клик-значения — в его
    // display-кадре, поэтому для фильтров по storage-колонкам применяется G⁻¹.
    DataFlowExecutionPath? FlowPath = null,
    // <C-LMB> (Ctrl / Cmd + Left Mouse Button): accumulate/toggle filter values across
    // sequential clicks instead of clearing sibling field filters.
    bool AccumulateFilters = false);

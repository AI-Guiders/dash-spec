---
type: ADR
schema_version: 2
title: "Viz axis presentation (diagram-agnostic)"
description: >-
  Spec defaults + session toggles for value/axis labels and category axis order, shared by diagram kinds: the
  core owns the logic, the renderer only draws.
status: accepted
implementation: >-
  Implemented. Parsing lives in `VizAxisPresentationParser` and `VizLabelDisplayResolver`
  (`src/DashSpec.Execution.Runtime/VizAxisPresentation.cs`), ordering in `CategoryAxisOrderParser` /
  `CategoryAxisOrdering` (`src/DashSpec.Execution.Runtime/CategoryAxisOrder.cs`); the session
  service is `CardVizDisplayStateService`. Tests (`tests/DashSpec.Core.Tests`):
  `VizAxisPresentationTests`, `VizCardDisplayActionsTests`, `CategoryAxisOrderTests`. Wider than
  the text of the decision: a fourth action `toggle_viz_legend` (`VizCardDisplayActions.ToggleLegend`);
  a `value_labels_threshold` property (6..96 px, default 14) and the `value_labels` mode `auto`
  (default) — parsed (`VizAxisPresentationParser.ParseValueLabelsThreshold`), read by no renderer;
  `x_sort` / `x_order` / `x_format` are parsed by the same `CategoryAxisOrderParser` for
  `CategoryAxis.X`; `CardVizDisplayToggle.TryApply` also toggles chart cards through
  `ChartPresentation` (markers, grid lines, legend), so `VizToolbarCards`
  (`DashboardPageController.BuildVizToolbarCards`) lists every visible card where
  `CardVizDisplayToggle.CanToggle` is true — heatmap and chart cards. Changed by the code — the
  paragraph below the frontmatter. The matrix renderer that reads the display state is
  `plugins/viz/DashSpec.Plugin.Viz.ECharts/Components/MatrixEChartsCardViz.razor`; the toolbar
  component is `plugins/viz/DashSpec.Plugin.Viz.Builtins/Components/Matrix/MatrixLabelToolbar.razor`.
  Today the label parsers are called from `MatrixPresentation.FromCard`, and `CategoryAxisOrdering.Sort`
  from `MatrixPayloadBuilder` — the heatmap only. A Chart.js bar renderer is not present in the tree
  (parity comments only).
language: en-US
tags: [dashspec, adr, presentation]

dod:
  domain: presentation
  object: viz-axis
  decision: axis-presentation

boundaries:
  why: >-
    Heatmap had matrix-specific names (`ICardMatrixDisplayState`, `toggle_matrix_*`, `MatrixYOrderParser`).
    Bar/line/table share the same ideas (category axis order, axis/value label visibility) but no shared
    contract. Operators expect one mental model: spec defaults + session toggles, renderer implements drawing.
  when: >-
    Applies to diagram kinds that expose a category axis or axis/value labels; a kind opts in by implementing
    the presentation spec and registering toolbar toggles. Non-goals: unified grammar block `axis { … }`
    replacing heatmap properties (aliases only); Chart.js tick toggles for non-matrix charts (hook is
    `IVizAxisPresentationSpec`).
  where:
    include:
      - src/DashSpec.Execution.Runtime/VizAxisPresentation.cs
      - src/DashSpec.Execution.Runtime/CategoryAxisOrder.cs
      - src/DashSpec.Execution.Runtime/MatrixPresentation.cs
      - src/DashSpec.Execution.Runtime/ChartPresentation.cs
      - src/DashSpec.Abstractions/Plugins/ICardVizDisplayState.cs
      - src/DashSpec.Viz/VizCardDisplayActions.cs
      - src/DashSpec.Viz/CardVizDisplayToggle.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/CardVizDisplayStateService.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardCardView.razor
      - plugins/viz/DashSpec.Plugin.Viz.ECharts/Components/MatrixEChartsCardViz.razor
      - plugins/viz/DashSpec.Plugin.Viz.Builtins/Components/Matrix/MatrixLabelToolbar.razor
      - plugins/DashSpec.Plugin.Commands/Commands/DashboardFilterContext.cs
      - tests/DashSpec.Core.Tests/VizAxisPresentationTests.cs
      - tests/DashSpec.Core.Tests/VizCardDisplayActionsTests.cs
      - tests/DashSpec.Core.Tests/CategoryAxisOrderTests.cs
    exclude: []

decision:
  what: >-
    Core: spec parsing of diagram properties for any kind — `value_labels`, `axis_labels_x` / `axis_labels_y`,
    `toolbar_*`, `y_sort` / `y_order` / `y_format` and the same `x_sort` / `x_order` / `x_format` for the X
    axis (`CategoryAxisOrderParser`). `CategoryAxisOrdering`
    sorts a category label list by label or by aggregate value; the default mode is inferred from the axis
    `*_format` (`raw` → label asc; `user.*` / `date.*` → value desc) unless `*_sort` overrides.
    `VizLabelDisplayResolver` merges spec + session override for value/cell labels and axis labels. The
    diagram kind does not own this logic; payload builders call `CategoryAxisOrdering` when they expose a
    category axis. Session: `ICardVizDisplayState` — per-card overrides for value labels and axis X/Y
    (nullable = follow spec); replaces `ICardMatrixDisplayState`; Host registers one scoped service.
    Actions: `VizCardDisplayActions` canonical ids `toggle_viz_value_labels`, `toggle_viz_axis_labels_x`,
    `toggle_viz_axis_labels_y`, `toggle_viz_legend`; legacy `toggle_matrix_*` ids normalize to the same
    handler. Host: `CardVizDisplayToggle.TryApply` in `DashSpec.Viz` applies toggles to a card whose
    payload carries a presentation the toggle understands — `MatrixPresentation` (exposes
    `IVizAxisPresentationSpec`) or `ChartPresentation`; command context `VizToolbarCards` (was
    `MatrixCards`) — every visible card where `CardVizDisplayToggle.CanToggle` is true (heatmap and
    chart cards); `DashboardCardView.ShouldRender` includes the viz display override snapshot. Viz
    plugins: toolbar components dispatch `VizCardDisplayActions` (today `MatrixLabelToolbar.razor`);
    renderers read `ICardVizDisplayState` + spec (today `MatrixEChartsCardViz.razor`). Chart.js bar:
    category order via existing `order_by` / transforms until a future slice
    maps `CategoryAxisOrder` to chart payloads.
  trade_off: >-
    Сортировка и переключатели осей сейчас работают только у тепловой карты; у остальных видов их нет, пока рендерер не применит.

alternatives: []

invariants:
  - id: viz-axis.spec-properties-parsed-for-any-kind
    rule: >-
      `value_labels`, `axis_labels_x` / `axis_labels_y`, `toolbar_*`, `y_sort` / `y_order` / `y_format`
      (and `x_sort` / `x_order` / `x_format`) are parsed as diagram properties for any kind.
    enforcement: test
  - id: viz-axis.default-sort-mode-inferred-from-format
    rule: >-
      Default category sort mode is inferred from the axis `*_format` (`raw` → label asc; `user.*` /
      `date.*` → value desc) unless `*_sort` overrides.
    enforcement: test
  - id: viz-axis.session-override-nullable-follows-spec
    rule: >-
      `ICardVizDisplayState` overrides are nullable; null = follow spec. `VizLabelDisplayResolver` merges
      spec + session override.
    enforcement: test
  - id: viz-axis.legacy-matrix-ids-normalize
    rule: >-
      Legacy `toggle_matrix_*` action ids normalize to the same handler as the canonical `toggle_viz_*` ids.
    enforcement: test
  - id: viz-axis.toggle-applies-with-presentation-spec
    rule: >-
      `CardVizDisplayToggle.TryApply` applies toggles only to a card whose payload carries a
      presentation the toggle understands: `MatrixPresentation` (exposes `IVizAxisPresentationSpec`)
      or `ChartPresentation`.
    enforcement: manual
  - id: viz-axis.kind-does-not-own-axis-logic
    rule: >-
      The diagram kind does not own axis presentation logic; payload builders call `CategoryAxisOrdering`
      when they expose a category axis.
    enforcement: manual
  - id: viz-axis.new-renderers-opt-in
    rule: >-
      A new renderer opts in by implementing the presentation spec and registering toolbar toggles; it
      calls the shared ordering when building categories.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: plugins/viz/vertical-viz-plugins
    kind: complements
  - target: presentation/charts/declared-presentation-properties
    kind: complements
  - target: language/diagram/kinds-registry
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/VizAxisPresentation.cs
        member: VizAxisPresentationParser.ParseValueLabels
      role: enforces
      invariants: [viz-axis.spec-properties-parsed-for-any-kind]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/VizAxisPresentation.cs
        member: VizAxisPresentationParser.ParseAxisLabels
      role: enforces
      invariants: [viz-axis.spec-properties-parsed-for-any-kind]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/VizAxisPresentation.cs
        member: VizLabelDisplayResolver.ResolveValueLabelsWire
      role: enforces
      invariants: [viz-axis.session-override-nullable-follows-spec]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/VizAxisPresentation.cs
        member: IVizAxisPresentationSpec
      role: subject
      invariants:
        - viz-axis.toggle-applies-with-presentation-spec
        - viz-axis.new-renderers-opt-in
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CategoryAxisOrder.cs
        member: CategoryAxisOrdering
      role: enforces
      invariants: [viz-axis.kind-does-not-own-axis-logic]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CategoryAxisOrder.cs
        member: CategoryAxisOrderParser.InferSortModeFromFormat
      role: enforces
      invariants: [viz-axis.default-sort-mode-inferred-from-format]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/MatrixPresentation.cs
        member: MatrixPresentation
      role: subject
      invariants: [viz-axis.new-renderers-opt-in]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartPresentation.cs
        member: ChartPresentation
      role: subject
      invariants: [viz-axis.toggle-applies-with-presentation-spec]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/ICardVizDisplayState.cs
        member: ICardVizDisplayState
      role: enforces
      invariants: [viz-axis.session-override-nullable-follows-spec]
    - anchor:
        family: code
        file: src/DashSpec.Viz/VizCardDisplayActions.cs
        member: VizCardDisplayActions.TryMap
      role: enforces
      invariants: [viz-axis.legacy-matrix-ids-normalize]
    - anchor:
        family: code
        file: src/DashSpec.Viz/CardVizDisplayToggle.cs
        member: CardVizDisplayToggle.TryApply
      role: enforces
      invariants: [viz-axis.toggle-applies-with-presentation-spec]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardCardView.razor
        member: ShouldRender
      role: enforces
      invariants: [viz-axis.session-override-nullable-follows-spec]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/DashboardFilterContext.cs
        member: VizToolbarCards
      role: subject
      invariants: [viz-axis.new-renderers-opt-in]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/VizAxisPresentationTests.cs
        member: ParseValueLabels_reads_spec_property
      role: enforces
      invariants: [viz-axis.spec-properties-parsed-for-any-kind]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/VizAxisPresentationTests.cs
        member: ResolveValueLabelsWire_prefers_user_override
      role: enforces
      invariants: [viz-axis.session-override-nullable-follows-spec]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/VizCardDisplayActionsTests.cs
        member: TryMap_accepts_legacy_and_canonical_ids
      role: enforces
      invariants: [viz-axis.legacy-matrix-ids-normalize]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CategoryAxisOrderTests.cs
        member: ResolveSortMode_raw_is_label
      role: enforces
      invariants: [viz-axis.default-sort-mode-inferred-from-format]
---

**Устарело:** шаги про Chart.js (порядок категорий и переключатели осей у столбчатых) — Chart.js удалён (`presentation/render-stack/renderer-resolution`). Действует: свойства осей и сортировки разбираются для любого вида, применяет их пока только тепловая карта.

## Toggles beyond the matrix

**Changed by the code (no separate decision).** Was: `CardVizDisplayToggle.TryApply` applied display
toggles only when `CardRenderResult` exposed `IVizAxisPresentationSpec` — in practice the heatmap —
and the viz command context listed heatmap cards only. Now: `CardVizDisplayToggle.TryApply`
(`src/DashSpec.Viz/CardVizDisplayToggle.cs`) also applies the value-labels, axis-labels and legend
toggles to chart cards through `ChartPresentation` (`src/DashSpec.Execution.Runtime/ChartPresentation.cs`:
markers, grid lines X/Y, legend), and `DashboardPageController.BuildVizToolbarCards`
(`src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs`) lists every visible
card where `CardVizDisplayToggle.CanToggle` is true. `VizCardDisplayActions` has a fourth canonical
id, `toggle_viz_legend`.

---
type: ADR
schema_version: 2
title: "Matrix heatmap — sticky axis scroll"
description: >-
  Heatmap axes stay visible while the cell grid scrolls: `axis_scroll = sticky` is the default,
  `axis_scroll = none` opts out.
status: accepted
implementation: "implemented — parser, presentation model and the heatmap css of both matrix renderers"
language: en-US
tags: [dashspec, adr, matrix]

dod:
  domain: presentation
  object: matrix
  decision: axis-scroll-sticky

boundaries:
  why: >-
    `matrix-canvas` heatmaps scroll inside `.matrix-canvas-scroll` (row cap / wide X). Y labels
    had a partial `position: sticky` (left only); X labels scrolled away vertically, so users
    lost time/product context while scrolling the cell grid.
  when: >-
    Applies to `heatmap { … }` blocks on `matrix-canvas`. Presentation-only: not tied to dashflow
    or time types; other presentation chrome (`height`, `visible_rows`) is unchanged. Not covered:
    sticky axes when the page or the card-fullscreen outer container scrolls (it would need a
    split scrollport); per-axis `axis_scroll_x` / `axis_scroll_y` — a single knob is enough in v1.
  where:
    include:
      - src/DashSpec.Execution.Runtime/VizAxisPresentation.cs
      - src/DashSpec.Execution.Runtime/MatrixPresentation.cs
      - plugins/viz/DashSpec.Plugin.Viz.Builtins/wwwroot/css/heatmap.css
      - plugins/viz/DashSpec.Plugin.Viz.ECharts/wwwroot/css/echarts.css
      - tests/DashSpec.Core.Tests/DashboardParseTests.cs
    exclude: []

decision:
  what: >-
    `axis_scroll = sticky` is the default on `heatmap { … }`: the corner and X labels stick to
    the top, Y labels stick to the left inside the scrollport; only the canvas grid moves.
    Opt-out: `axis_scroll = none` (aliases `off`, `scroll`) — the entire layout scrolls together.
  trade_off: >-
    One knob for both axes: they are sticky together or not at all, and the knob does not reach
    page-level and fullscreen scrolling.

alternatives: []

invariants:
  - id: matrix-axis.scroll-vocabulary
    rule: >-
      `axis_scroll` accepts `sticky` (and `stick`); `none`, `off` and `scroll` all mean no sticky
      axes.
    enforcement: test
  - id: matrix-axis.sticky-default
    rule: >-
      A heatmap without `axis_scroll` renders with sticky axes.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/radzen/heatmap-feedback
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/VizAxisPresentation.cs
        member: VizAxisPresentationParser.ParseAxisScroll
      role: enforces
      invariants:
        - matrix-axis.scroll-vocabulary
        - matrix-axis.sticky-default
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/MatrixPresentation.cs
        member: MatrixPresentation.FromCard
      role: subject
      invariants: [matrix-axis.sticky-default]
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.Builtins/wwwroot/css/heatmap.css
      role: enforces
      invariants: [matrix-axis.sticky-default]
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.ECharts/wwwroot/css/echarts.css
      role: enforces
      invariants: [matrix-axis.sticky-default]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DashboardParseTests.cs
        member: VizAxisPresentationParser_ParseAxisScroll
      role: enforces
      invariants: [matrix-axis.scroll-vocabulary]
---

## Пример

```text
heatmap
  …
  axis_scroll = sticky
end heatmap
```

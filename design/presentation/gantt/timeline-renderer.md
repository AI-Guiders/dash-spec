---
type: ADR
schema_version: 2
title: "Gantt timeline renderer (`gantt-timeline`)"
description: >-
  Для настоящего timeline UX (grid, шкала, прокрутка) — второй рендерер Ганта `gantt-timeline`
  рядом с legacy `gantt-html`, на том же payload `GanttPayload` без смены SQL.
status: accepted
implementation: >-
  Отдельный рендерер `gantt-timeline` существовал до 2026-12-17 и удалён вместе с Chart.js и
  самодельным стеком (коммит fd8685f9). На момент переезда в дереве нет `GanttTimelineCardViz.razor`,
  `GanttTimelineScale` и `VizPluginIds`; идентификаторов рендереров `gantt-timeline` и `gantt-html`
  в коде нет. Единственный зарегистрированный kind — `gantt`; его рисует `RadzenCardViz.razor`
  компонентом `RadzenGantt` (там есть ветка `case \"gantt_timeline\"`, но kind `gantt_timeline` в
  реестре не зарегистрирован). Preset `gantt_timeline` в stdlib содержит только `height = 420`;
  `visible_rows = 8` остался лишь в README stdlib. `GanttPayload` несёт ось, `HeightPx` и
  `VisibleRows`; правила auto grain шкалы, линия «сегодня» и scroll по `visible_rows` в коде
  DashSpec не найдены — по-видимому, их задаёт сам `RadzenGantt` (не проверялось). Follow-up по
  тексту: row `group` / `parent` для иерархии, dependencies layer.
language: ru-RU
tags: [dashspec, adr, gantt]

dod:
  domain: presentation
  object: gantt
  decision: timeline-renderer

boundaries:
  why: >-
    `gantt-html` — компактный activity timeline (label + bar track). Подходит для «какие приложения
    были активны», но не похож на PM-Гант: нет grid с датами/длительностью, tiered time scale,
    today-line, split-pane scroll. Stakeholder demo (`stakeholder-user-app-gantt`) и будущие
    schedule-дашборды нуждаются в настоящем timeline UX без смены SQL/payload pipeline.
  when: >-
    Применяется к диаграммам Ганта, где нужен настоящий timeline UX (grid, шкала, прокрутка). Не
    входит в v1: иерархия parent/child, summary brackets, milestones (ромб); dependency arrows
    (FS/SS); drag-resize, assignee avatars; refetch / отдельный SQL для Gantt.
  where:
    include:
      - src/DashSpec.Execution.Runtime/GanttPayloadBuilder.cs
      - src/DashSpec.Execution.Runtime/GanttFamily.cs
      - plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/RadzenCardViz.razor
      - plugins/stack/DashSpec.Stack.Radzen/wwwroot/css/parts/gantt-timeline.css
      - src/DashSpec.Execution.Core/stdlib/presentation/gantt_timeline.ds
      - tests/DashSpec.Core.Tests/ChartDataBuilderTests.cs
    exclude: []

decision:
  what: >-
    Два рендерера, один payload: activity strip `gantt-html` — компактные полоски (legacy, без
    изменений); timeline Gantt `gantt-timeline` — split grid + ruler + scroll. Оба используют
    `GanttPayload` из `GanttPayloadBuilder` (`from`/`to`/`y`/`color`, `axis_from`/`axis_to`/`step`).
    UI (v1): grid — label, start, end, рабочая длительность (span min→max segment на строку);
    ruler — auto grain: час (≤ 24 ч), день (≤ 14 дн), неделя (иначе); scroll — `visible_rows` из
    presentation chrome (preset `gantt_timeline`, default 8); today — вертикальная линия, если
    «сейчас» внутри `[axis_start, axis_end]`. В spec: `chrome { use gantt_timeline }` и
    `gantt { render = \"gantt-timeline\" … }`. Preset `gantt_timeline`: `height = 420`,
    `visible_rows = 8`. Демо-карточка stakeholder переключается на `gantt-timeline` + chrome
    `gantt_timeline`.
  trade_off: ""

alternatives: []

invariants:
  - id: gantt-timeline.one-payload-two-renderers
    rule: >-
      Оба рендерера Ганта используют один `GanttPayload` из `GanttPayloadBuilder`; SQL/payload
      pipeline не меняется.
    enforcement: manual
  - id: gantt-timeline.payload-contract
    rule: >-
      `GanttPayload` несёт строки с сегментами (`from`/`to`/`y`/`color`) и ось
      (`axis_from`/`axis_to`/`step`); сегменты одной строки позиционируются на оси.
    enforcement: test
  - id: gantt-timeline.ruler-auto-grain
    rule: >-
      Шкала — auto grain: час (≤ 24 ч), день (≤ 14 дн), неделя (иначе).
    enforcement: manual
  - id: gantt-timeline.visible-rows-from-chrome
    rule: >-
      Scroll — `visible_rows` из presentation chrome (preset `gantt_timeline`, default 8).
    enforcement: manual
  - id: gantt-timeline.today-line-in-range
    rule: >-
      Today — вертикальная линия, если «сейчас» внутри `[axis_start, axis_end]`.
    enforcement: manual
  - id: gantt-timeline.no-separate-sql
    rule: >-
      Refetch / отдельный SQL для Gantt не делается.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: plugins/plugin-kernel/families-and-microkernel-host
    kind: complements
  - target: language/report/scale-pages-gates-and-suites
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/GanttPayloadBuilder.cs
        member: GanttPayloadBuilder.Build
      role: enforces
      invariants: [gantt-timeline.payload-contract]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/GanttPayloadBuilder.cs
        member: GanttPayloadBuilder.ResolveStep
      role: subject
      invariants: [gantt-timeline.ruler-auto-grain]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/GanttPayloadBuilder.cs
        member: GanttPayload
      role: subject
      invariants:
        - gantt-timeline.visible-rows-from-chrome
        - gantt-timeline.payload-contract
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/RadzenCardViz.razor
        member: RadzenCardViz
      role: subject
      invariants:
        - gantt-timeline.one-payload-two-renderers
        - gantt-timeline.ruler-auto-grain
        - gantt-timeline.today-line-in-range
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/stdlib/presentation/gantt_timeline.ds
        member: gantt_timeline
      role: subject
      invariants: [gantt-timeline.visible-rows-from-chrome]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ChartDataBuilderTests.cs
        member: BuildGantt_merges_segments_per_row_and_positions_on_axis
      role: enforces
      invariants: [gantt-timeline.payload-contract]
---

## UI (v1)

```text
┌─────────────────────────────────────────────────────────────┐
│ Название │ Начало      │ Конец       │ Длит. │ ▓▓▓ ruler ▓▓▓│
├──────────┴─────────────┴─────────────┴───────┼─────────────┤
│ AutoCAD  │ 09:05       │ 09:10       │ 5м    │ ████        │
│ Revit    │ 09:15       │ 09:20       │ 5м    │     ████    │
└──────────────────────────────────────────────┴─────────────┘
         ↑ sticky sidebar                    ↑ today marker (if in range)
```

- **Grid:** label, start, end, working duration (span min→max segment per row).
- **Ruler:** auto grain — час (≤24h), день (≤14d), неделя (иначе).
- **Scroll:** `visible_rows` из presentation chrome (preset `gantt_timeline`, default 8).
- **Today:** вертикальная линия, если «сейчас» внутри `[axis_start, axis_end]`.

## Spec

```text
chrome
  use gantt_timeline
end chrome

gantt
  render = "gantt-timeline"
  y = app_name as "ПО"
  from = segment_start_utc
  to = segment_end_utc
  ...
end gantt
```

Preset `gantt_timeline`: `height = 420`, `visible_rows = 8`.

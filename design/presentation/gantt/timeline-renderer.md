---
type: ADR
schema_version: 2
title: "Gantt: один вид, один payload, рисует рендерер стека"
description: >-
  Вид `gantt` — один; его рисует рендерер семейства `gantt` активного стека (на Radzen —
  `RadzenGantt`) по одному payload `GanttPayload` без смены SQL; отдельного рендерера
  `gantt-timeline` и выбора `render` на диаграмме нет.
status: accepted
implementation: >-
  Отдельный рендерер `gantt-timeline` существовал до 2026-12-17 и удалён вместе с Chart.js и
  самодельным стеком (коммит fd8685f9 «Renderer resolution …» — исполнение
  `presentation/render-stack/renderer-resolution`). Сейчас в коде: единственный вид — `gantt`
  (`DiagramBuiltinPlugin`, роли `y` / `from` / `to`, `color`); его рисует `RadzenCardViz.razor`
  компонентом `RadzenGantt` (там есть ветка `case \"gantt_timeline\"`, но kind `gantt_timeline` в
  реестре не зарегистрирован); идентификаторов `gantt-timeline` и `gantt-html` в коде нет. Payload:
  `ChartDataBuilder.BuildGantt` → `GanttPayloadBuilder.Build` → `GanttPayload(Rows, AxisStart,
  AxisEnd, YLabel, HeightPx, AxisFormat, VisibleRows)`, строки `GanttRow(Label, Segments)` с
  сегментами `GanttSegment(Start, End, Color, Tooltip, LeftPercent, WidthPercent)`; `VisibleRows`
  добавляет `GanttFamily` из `visible_rows` хрома или диаграммы (`CardChromeResolver`), рендерер
  Radzen его не читает — прокрутка по `visible_rows` не внедрена. Правил auto grain шкалы, линии
  «сегодня» и сетки в коде DashSpec нет — их рисует сам `RadzenGantt` (не проверялось); шаг
  сегмента — `GanttPayloadBuilder.ResolveStep` (`step`, иначе `poll_interval_seconds`, иначе 5
  минут). Пресет `gantt_timeline` содержит только `height = 420`; `visible_rows = 8` остался лишь в
  README stdlib. Файл `gantt-timeline.css` стека Radzen подключается (`RadzenStackHead.razor`), но
  классы `.gantt-timeline*` не использует ни один компонент. Follow-up по тексту: row `group` /
  `parent` для иерархии, dependencies layer.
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
    Один вид, один payload: `gantt` — семейство `gantt`, сборщик `ChartDataBuilder.BuildGantt` /
    `GanttPayloadBuilder.Build` → `GanttPayload` (строки `GanttRow(Label, Segments)` с сегментами
    `GanttSegment(Start, End, Color, Tooltip, LeftPercent, WidthPercent)`, ось `AxisStart` /
    `AxisEnd`, `YLabel`, `HeightPx`, `AxisFormat`, `VisibleRows`); SQL/payload pipeline один и не
    меняется. Рисует вид один рендерер семейства `gantt` — на Radzen это `RadzenGantt` в
    `RadzenCardViz.razor`; отдельного рендерера `gantt-timeline` и выбора `render` на диаграмме нет —
    одно семейство, один рендерер, `render` на диаграмме запрещён
    (`presentation/render-stack/renderer-resolution`). Ось: фиксированная из свойств `axis_from` /
    `axis_to` на дате `date_column`, иначе min/max сегментов; шаг сегмента — `step`, иначе
    `poll_interval_seconds`, иначе 5 минут. Пресет `gantt_timeline`: `height = 420`.
  trade_off: ""

alternatives: []

invariants:
  - id: gantt-timeline.one-payload-one-renderer
    rule: >-
      Вид `gantt` — один, рисует его один рендерер семейства `gantt`; payload один — `GanttPayload`
      из `GanttPayloadBuilder`; SQL/payload pipeline не меняется.
    enforcement: manual
  - id: gantt-timeline.payload-contract
    rule: >-
      `GanttPayload` несёт строки (`GanttRow`: `Label`, `Segments`) с сегментами (`Start`, `End`,
      `Color`, `Tooltip`, `LeftPercent`, `WidthPercent`), позиционированные на оси `AxisStart` /
      `AxisEnd`; входные роли диаграммы — `y`, `from`, `to`, `color`.
    enforcement: test
  - id: gantt-timeline.ruler-drawn-by-stack-component
    rule: >-
      Шкалу и сетку рисует компонент рендерера стека (`RadzenGantt`); правила auto grain (час / день
      / неделя) в коде DashSpec нет.
    enforcement: manual
  - id: gantt-timeline.visible-rows-from-chrome
    rule: >-
      `visible_rows` для Ганта приходит из presentation chrome (хром карточки или свойства
      диаграммы, `CardChromeResolver.ResolveVisibleRows`) и попадает в `GanttPayload.VisibleRows`;
      пресет `gantt_timeline` содержит только `height = 420`.
    enforcement: manual
  - id: gantt-timeline.today-line-in-range
    rule: >-
      Отметку «сегодня» рисует компонент рендерера стека; правила «если сейчас внутри
      `[axis_start, axis_end]`» в коде DashSpec нет.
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
  - target: presentation/render-stack/renderer-resolution
    kind: constrains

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
      invariants: [gantt-timeline.ruler-drawn-by-stack-component]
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
        file: src/DashSpec.Execution.Runtime/GanttFamily.cs
        member: GanttFamily
      role: enforces
      invariants: [gantt-timeline.visible-rows-from-chrome]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/Builtins/DiagramBuiltinPlugin.cs
        member: DiagramBuiltinPlugin
      role: enforces
      invariants:
        - gantt-timeline.one-payload-one-renderer
        - gantt-timeline.payload-contract
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/RadzenCardViz.razor
        member: RadzenCardViz
      role: subject
      invariants:
        - gantt-timeline.one-payload-one-renderer
        - gantt-timeline.ruler-drawn-by-stack-component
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

**Изменено по коду (отдельного решения нет).** Было: два рендерера — activity strip `gantt-html` и
timeline `gantt-timeline`; в спеке выбор рендерера свойством `render` на диаграмме; шкала — auto grain
(час ≤ 24 ч, день ≤ 14 дн, неделя); прокрутка по `visible_rows` (пресет `gantt_timeline`, default 8);
линия «сегодня», если «сейчас» внутри оси; пресет `gantt_timeline`: `height = 420`, `visible_rows =
8`. Стало: вид один — `gantt`, рисует его рендерер семейства `gantt` стека (Radzen — `RadzenGantt`,
`plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/RadzenCardViz.razor`); `render` на диаграмме
запрещён решением `presentation/render-stack/renderer-resolution` (одно семейство — один рендерер;
рендерер `gantt-timeline` и `GanttTimelineScale` удалены коммитом fd8685f9); правил auto grain и
линии «сегодня» в коде DashSpec нет — их задаёт компонент стека; `visible_rows` читается из хрома
карточки или свойств диаграммы в `GanttPayload.VisibleRows` (`CardChromeResolver.ResolveVisibleRows`,
`GanttFamily`), рендерер Radzen его не читает; пресет `gantt_timeline`
(`src/DashSpec.Execution.Core/stdlib/presentation/gantt_timeline.ds`) содержит только `height = 420`.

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

Пример ниже — в синтаксисе на момент решения; действующая форма — см.
`presentation/render-stack/renderer-resolution`. Сейчас: `render` на диаграмме запрещён (по тексту
решения; место проверки в коде не найдено — не проверено), вид один — `gantt`, роли `y` / `from` /
`to` / `color` (`src/DashSpec.Composition/Plugins/Builtins/DiagramBuiltinPlugin.cs`).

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

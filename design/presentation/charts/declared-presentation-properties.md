---
type: ADR
schema_version: 2
title: "Оформление диаграммы объявляется в spec, а не в host"
description: >-
  Легенда, лимит серий и высота диаграммы задаются свойствами `legend`, `max_series`, `height`
  внутри блока `diagram` в spec; host не подбирает их сам.
status: accepted
implementation: >-
  На момент переезда свойства `legend`, `height`, `max_series` читает
  `ChartPresentation.FromProperties`, хвост серий сворачивает в «Other»
  `CardChromeResolver.ResolveSeriesTransform`.
language: ru-RU
tags: [dashspec, adr, presentation, charts]

dod:
  domain: presentation
  object: charts
  decision: declared-presentation-properties

boundaries:
  why: >-
    Dashboard с 10+ сериями на одном line chart нечитаем: легенда «размазана», линии
    накладываются. Нужен chart presentation — как рисовать данные внутри карточки (legend, лимит
    серий, высота).
  when: >-
    Применяется к свойствам диаграмм `line` / `bar`. Не покрывает: `small_multiples` (faceting по
    `series` вместо одного chart) — названо следующим шагом, в решение не входит.
  where:
    include:
      - src/DashSpec.Execution.Runtime/ChartPresentation.cs
      - src/DashSpec.Execution.Runtime/CardChromeResolver.cs
      - src/DashSpec.Execution.Runtime/CategoryChartPayloadBuilder.cs
    exclude: []

decision:
  what: >-
    Presentation диаграммы задаётся свойствами внутри `diagram line|bar`: `legend = bottom |
    right | hidden`; `max_series` — top N-1 + Other, хвост агрегируется в серию `Other` по сумме
    Y; `height` — высота в пикселях.
  trade_off: ""

alternatives:
  - id: auto-legend-in-host-without-spec
    option: Авто-legend в host без spec.
    why: >-
      Магия в C#; разные дашборды хотят разное.

invariants:
  - id: chart-presentation.declared-in-spec
    rule: >-
      `legend`, `max_series` и `height` диаграммы объявляются в spec; host не подбирает их сам.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/layout/explicit-grid-placement
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartPresentation.cs
        member: ChartPresentation.FromProperties
      role: enforces
      invariants: [chart-presentation.declared-in-spec]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardChromeResolver.cs
        member: CardChromeResolver.ResolveSeriesTransform
      role: enforces
      invariants: [chart-presentation.declared-in-spec]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CategoryChartPayloadBuilder.cs
        member: ApplyMaxSeries
      role: enforces
      invariants: [chart-presentation.declared-in-spec]
---

## Свойства `diagram` (presentation)

Внутри `diagram line|bar`:

```text
legend = bottom | right | hidden
max_series = 6      # top N-1 + Other
height = 360        # px
```

`max_series` агрегирует хвост в серию `Other` по сумме Y.

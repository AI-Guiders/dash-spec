---
type: ADR
schema_version: 2
title: "Оформление диаграммы объявляется в spec, а не в host"
description: >-
  Легенда, лимит серий и высота диаграммы задаются свойствами `legend`, `max_series`, `height`
  внутри блока `diagram` в spec; host не подбирает их сам.
status: accepted
implementation: >-
  Проверено по коду. `legend`, `height`, `max_series` читает `ChartPresentation.FromProperties`
  (свойства сливаются из presentation — пресет и inline — и legacy-ключей diagram через
  `ChartChromeProperties.Merge`; значение `legend` не валидируется, по умолчанию `bottom`). Хвост
  серий сворачивает в «Other» `CategoryChartPayloadBuilder.ApplyMaxSeries` (несколько серий — top
  N-1 по сумме, остальные — в серию `Other`) и `ApplyMaxCategories` (одна серия по категориям —
  top N-1 меток, остальные — в метку `Other`); лимит даёт `CardChromeResolver.ResolveSeriesTransform`
  (блок `transform series` на карточке или `max_series` диаграммы). Тесты:
  `CardChromeResolver_merges_library_presets` (legend, height, transform max из пресетов),
  `BuildLineOrBar_folds_extra_donut_categories_into_other`,
  `Parse_diagram_chrome_use_registers_module_presentation_presets`.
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
      - tests/DashSpec.Core.Tests/ChartRuntimeTests.cs
      - tests/DashSpec.Core.Tests/ChartDataBuilderTests.cs
    exclude: []

decision:
  what: >-
    Presentation диаграммы задаётся свойствами — в блоке `diagram line|bar`, в пресете presentation
    (`module presentation <id>`) или в блоке `presentation` карточки: `legend = bottom | right |
    hidden`; `max_series` — top N-1 + Other, хвост агрегируется в серию `Other` по сумме Y (для
    одной серии по категориям — в метку `Other`; тот же лимит задаёт блок `transform series` с
    `max` и `other`); `height` — высота в пикселях.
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
    enforcement: test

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
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ChartRuntimeTests.cs
        member: CardChromeResolver_merges_library_presets
      role: enforces
      invariants: [chart-presentation.declared-in-spec]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ChartDataBuilderTests.cs
        member: BuildLineOrBar_folds_extra_donut_categories_into_other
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

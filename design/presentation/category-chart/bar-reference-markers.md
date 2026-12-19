---
type: ADR
schema_version: 2
title: "Bar reference markers (purchased seats / entitlement)"
description: >-
  На horizontal bar у каждой категории свой опорный маркер: свойство `reference` в diagram, опорное значение
  выравнивается по категориям и рисуется штрихом в полосе категории.
status: accepted
implementation: >-
  Реализовано в Execution: `QueryCompiler` добавляет `reference` в SELECT, `CategoryChartPayloadBuilder`
  выравнивает опорные значения по категориям. Расхождение с текстом решения на момент переезда: полоса с
  `reference` красится в спокойный цвет, красный цвет в коде — только при превышении percent cap
  (`CategoryChartPayloadBuilder.ResolveBarPointColors`). Части решения про Host в дереве не найдены: кода
  рендера на Chart.js нет (остались упоминания в комментариях), `suggestedMax` × 1.12 не найден.
language: ru-RU
tags: [dashspec, adr, presentation]

dod:
  domain: presentation
  object: category-chart
  decision: bar-reference-markers

boundaries:
  why: >-
    Заказчик сравнивает пик одновременности по ПО с закупленным пулом (`purchased_seats` на уровне
    `app_group`). На horizontal bar нужен не trend line (динамика во времени), а per-category limit marker —
    у каждого продукта свой лимит. Metabase решает это goal / reference line; DashSpec v0.3 — только bar без
    аннотаций.
  when: >-
    Маркеры — только для category bar со свойством `reference` в diagram. На вертикальном bar
    (`orientation = vertical`) маркеры не рисуются (пока нет кейса). Отчёт №4 (utilization %) — отдельный bar
    без `reference`: процент уже в значении.
  where:
    include:
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - src/DashSpec.Execution.Runtime/CategoryChartPayloadBuilder.cs
      - src/DashSpec.Execution.Runtime/DiagramBindings.cs
      - src/DashSpec.Execution.Runtime/ChartDataBuilder.cs
      - src/DashSpec.Modeling.Parse/Diagram/DiagramKindRegistry.fs
      - tests/DashSpec.Core.Tests/ChartRuntimeTests.cs
    exclude: []

decision:
  what: >-
    `bar` расширяется extension-свойством (`AllowExtensionProperties`), новый kind не вводится:
    `reference = "purchased_seats"` — колонка опорного значения, `reference_as = "Куплено"` — его метка.
    `reference` попадает в `SELECT` через `DiagramBindings`; сборщик payload выравнивает `ReferenceValues`
    по категориям; Host рисует вертикальный штрих на оси значений в полосе категории (custom plugin) с legend
    и tooltip «Куплено» / «Утилизация %»; ось значений — `suggestedMax` = max(peak, reference) × 1.12.
  trade_off: ""

alternatives:
  - id: combo-bar-line-dataset
    option: "Combo bar+line dataset"
    why: >-
      Один глобальный line не работает при разных лимитах по категориям.
  - id: new-bullet-kind
    option: "Новый kind `bullet`"
    why: >-
      Избыточно до появления второго bullet-сценария.
  - id: chartjs-annotation-plugin
    option: "chartjs-plugin-annotation"
    why: >-
      Лишняя CDN-зависимость; один lightweight plugin достаточен.

invariants:
  - id: bar-reference.reference-in-select
    rule: >-
      `reference` попадает в `SELECT` через `DiagramBindings`.
    enforcement: test
  - id: bar-reference.reference-aligned-by-category
    rule: >-
      Сборщик payload выравнивает опорные значения (`ReferenceValues`) по категориям и несёт метку
      `reference_as`.
    enforcement: test
  - id: bar-reference.bar-red-over-reference
    rule: >-
      Bar красный, если `value > reference`.
    enforcement: manual
  - id: bar-reference.marker-on-horizontal-category-bar
    rule: >-
      Маркер — вертикальный штрих на оси значений в полосе категории — рисуется только для category bar с
      `reference`; на вертикальном bar не рисуется.
    enforcement: manual
  - id: bar-reference.value-axis-suggested-max
    rule: >-
      Ось значений: `suggestedMax` = max(peak, reference) × 1.12.
    enforcement: manual
  - id: bar-reference.extension-property-not-new-kind
    rule: >-
      `reference` — extension-свойство `bar`, а не новый kind диаграммы.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/diagram/kinds-registry
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/QueryCompiler.cs
        member: QueryCompiler.TryBuildCategoryAggregateSelect
      role: enforces
      invariants: [bar-reference.reference-in-select]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DiagramBindings.cs
        member: DiagramBindings.TryGetColumn
      role: enforces
      invariants: [bar-reference.reference-in-select]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CategoryChartPayloadBuilder.cs
        member: CategoryChartPayloadBuilder.Build
      role: enforces
      invariants: [bar-reference.reference-aligned-by-category]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CategoryChartPayloadBuilder.cs
        member: CategoryChartPayloadBuilder.ResolveBarPointColors
      role: exception
      invariants: [bar-reference.bar-red-over-reference]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Diagram/DiagramKindRegistry.fs
        member: AllowExtensionProperties
      role: enforces
      invariants: [bar-reference.extension-property-not-new-kind]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ChartRuntimeTests.cs
        member: BuildLineOrBar_builds_category_bar_with_reference_bindings
      role: enforces
      invariants:
        - bar-reference.reference-in-select
        - bar-reference.reference-aligned-by-category
---

## Свойства diagram

```toml
[diagram.demo_stakeholder_peak_by_app_bar]
kind = "bar"
category = "app_name"
value = "peak_concurrent_proxy"
reference = "purchased_seats"
reference_as = "Куплено"
orientation = "horizontal"
```

## Слои

| Слой | Поведение |
|------|-----------|
| **QueryCompiler** | `reference` попадает в `SELECT` через `DiagramBindings` |
| **CategoryChartPayloadBuilder** | выравнивает `ReferenceValues` по категориям; bar **красный**, если `value > reference` |
| **Host / Chart.js** | custom plugin: **вертикальный штрих** на оси значений в полосе категории; legend + tooltip «Куплено» / «Утилизация %» |
| **Ось значений** | `suggestedMax` = max(peak, reference) × 1.12 |

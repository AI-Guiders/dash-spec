---
type: ADR
schema_version: 2
title: "Chart recipes — coords / channels / marks (narrow)"
description: >-
    Узкая модель для роста standalone-видов: kind остаётся рецептом (фиксированный набор
    coords + channels + chrome) поверх registry, с переиспользованием payload builder'ов, а не
    свободной композицией слоёв.
status: superseded
implementation: >-
  Рамка внедрялась поверх Chart.js-стека: первый polar-рецепт `windrose` / `wind_rose` рисовался
  типом `polarArea`. 2026-12-17 (коммит fd8685f9) Chart.js и его рендереры удалены вместе с
  самодельным стеком. На момент переезда kinds `windrose` / `wind_rose` в `DiagramKindRegistry` не
  зарегистрированы, и тесты закрепляют их отсутствие (`a kind no renderer draws is not in the
  language`, `A_kind_no_renderer_draws_is_not_a_kind`); компонентов `ChartJsCardViz` и `charts.js`
  в дереве нет. Диаграммы рисует
  `plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/RadzenCardViz.razor`. Кода, который проверял
  бы рамку coords / channels / marks или правило переиспользования builder'а, нет.
language: ru-RU
tags: [dashspec, adr, charts]

dod:
  domain: presentation
  object: charts
  decision: recipes-coords-channels

boundaries:
  why: >-
    Standalone-линейка kinds растёт (`box`, `treemap`, `gauge`, …). Риск: каждый «красивый вид» =
    новый builder + ветка в payload + JS, хотя данные часто те же: category + measure → bar /
    donut / wind rose; x + y (+ size) → scatter / bubble; value samples → histogram / box. Полный
    grammar of graphics (Vega: свободная композиция marks) — другой продукт: комбинаторика
    валидации, query и DSL. Нужна узкая модель: рецепты поверх registry, без «всё со всем».
  when: >-
    Применяется к новым standalone-видам, данные которых совпадают с уже существующим builder'ом.
    Не входит в v0: композиция kinds (`bar`+`sankey`), dual arbitrary overlays, пользовательский
    список marks в spec.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Diagram/DiagramKindRegistry.fs
      - src/DashSpec.Execution.Runtime/DiagramBindings.cs
      - src/DashSpec.Execution.Runtime/CategoryChartPayloadBuilder.cs
      - plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/RadzenCardViz.razor
      - tests/DashSpec.Modeling.Parse.Tests/DataFamilyTests.fs
    exclude: []

decision:
  what: >-
    Сохранить модель `kind` + `DataFamily` + bindings (`language/diagram/kinds-registry`). Добавить
    явную ментальную / implementation-рамку из трёх осей: Coords — система координат рендера
    (`cartesian`, `polar`, `radial`); Channels — кодирование поверх того же payload (`size`→bubble,
    `fill`→area, `stack`, `reference`); Marks / recipes — именованный kind = фиксированный набор
    coords+channels+chrome (`windrose`, `area`, `gauge`). Правила: (1) kind остаётся рецептом в DSL
    (`diagram windrose { … }`), не свободным графом слоёв; (2) один DataFamily / один payload shape
    на рецепт — когда данные совпадают с уже существующим builder'ом, переиспользовать его
    (category aggregate → `CategoryChartPayloadBuilder`), меняя только тип диаграммы и chrome на
    стороне рендерера; (3) channels — extension properties на chart kinds (`size`, `fill`,
    `reference`, …), не новые kinds; (4) в v0 запрещены композиция kinds, dual arbitrary overlays и
    пользовательский список marks в spec. `ChartPayload` не раздувать без новой формы данных;
    новые «похожие» kinds сначала проверять: тот же payload? → recipe + renderer. Следующие
    кандидаты в ту же рамку: явный `coord` в presentation chrome (опционально) и combo bar+line
    только как заранее заданный recipe, не как DSL-граф.
  trade_off: ""

alternatives:
  - id: free-kind-composition
    option: Свободная композиция kinds.
    why: >-
      Комбинаторный ад; не упрощает Core.
  - id: full-grammar-of-graphics-now
    option: Сразу полный GoG / Vega-lite subset.
    why: >-
      Слишком большой скачок для DashSpec DSL.
  - id: separate-wind-rose-payload
    option: Отдельный `WindRosePayload`.
    why: >-
      Дублирует category payload.
  - id: polar-coord-without-kind
    option: Только presentation `coord = polar` без kind.
    why: >-
      Хуже discoverability в chooser / stdlib.

invariants:
  - id: chart-recipes.kind-is-recipe
    rule: >-
      Kind остаётся рецептом в DSL (фиксированный набор coords + channels + chrome), не свободным
      графом слоёв.
    enforcement: manual
  - id: chart-recipes.reuse-payload-builder
    rule: >-
      Когда данные рецепта совпадают с уже существующим builder'ом, DataFamily и payload shape
      переиспользуются; меняется только renderer / chrome.
    enforcement: manual
  - id: chart-recipes.channels-are-extension-properties
    rule: >-
      Channels (`size`, `fill`, `reference`, …) — extension properties на chart kinds, не новые
      kinds.
    enforcement: manual
  - id: chart-recipes.no-kind-composition-in-v0
    rule: >-
      В v0 запрещены композиция kinds, dual arbitrary overlays и пользовательский список marks в
      spec.
    enforcement: manual

supersedes: []
superseded_by:
  - presentation/render-stack/renderer-resolution
depends_on: []
related:
  - target: language/diagram/kinds-registry
    kind: complements
  - target: presentation/card/transform-diagramlibrary
    kind: complements
  - target: presentation/category-chart/bar-reference-markers
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Diagram/DiagramKindRegistry.fs
        member: DiagramKindRegistry.register
      role: enforces
      invariants: [chart-recipes.kind-is-recipe]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Diagram/DiagramKindRegistry.fs
        member: DiagramKindRegistry.allowExtensionProperties
      role: enforces
      invariants: [chart-recipes.channels-are-extension-properties]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CategoryChartPayloadBuilder.cs
        member: CategoryChartPayloadBuilder.Build
      role: enforces
      invariants: [chart-recipes.reuse-payload-builder]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DiagramBindings.cs
        member: DiagramBindings
      role: subject
      invariants: [chart-recipes.kind-is-recipe]
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/RadzenCardViz.razor
        member: RadzenCardViz
      role: subject
      invariants: [chart-recipes.kind-is-recipe]
---

## Три оси

| Ось | Смысл | Примеры |
|-----|--------|----------|
| **Coords** | система координат рендера | `cartesian`, `polar`, `radial` (donut/gauge) |
| **Channels** | кодирование поверх того же payload | `size`→bubble, `fill`→area, `stack`, `reference` |
| **Marks / recipes** | именованный kind = фиксированный набор coords+channels+chrome | `windrose`, `area`, `gauge` |

## Первый polar-рецепт: `windrose` / `wind_rose`

```text
windrose
  x = direction as "Dir"
  y = magnitude as "Wind"
end windrose
```

| Слой | Поведение |
|------|-----------|
| **Registry** | Chart family; bindings как category chart (`x`/`category`, `y`/`value`) |
| **Query** | тот же `SUM(measure) GROUP BY category` |
| **Payload** | `CategoryChartPayloadBuilder` (labels + values) |
| **Host** | Chart.js `polarArea` |

Demo может подставить любую category+measure (напр. peak by app) — форма данных wind rose, не
обязательно метео-словарь.

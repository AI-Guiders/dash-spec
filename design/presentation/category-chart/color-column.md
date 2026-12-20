---
type: ADR
schema_version: 2
title: "Category chart color — column binding"
description: >-
  Для category-диаграмм цвет читается из колонки result set (`color = <column>`): spec только
  указывает колонку, а хранит цвет data-layer.
status: accepted
implementation: >-
  Реализовано: `color` входит в роли колонок category-видов (`DiagramBindings.SelectColumnRoles`:
  bar, pie, donut, doughnut; также gantt), попадает в SELECT
  (`QueryCompiler.TryBuildCategoryAggregateSelect`, `DiagramBindings.SelectedSqlColumns`),
  `CategoryChartPayloadBuilder.Build` читает колонку и заполняет `ChartSeries.PointColors` (тест
  `CategoryChartPayloadBuilder_uses_color_column_when_bound`). Приоритет цветов в коде иной, чем в
  решении, — см. абзац «Изменено по коду» ниже. Файла `charts.js` в исходниках нет (Chart.js удалён —
  presentation/render-stack/renderer-resolution). Свойства `color` в реестре видов нет: роли
  колонок заданы в `DiagramBindings`, chart-виды допускают extension-свойства
  (`DiagramKindRegistry.allowExtensionProperties`). Round-robin по меткам для category-оси —
  действующий fallback (`ChartColorResolver.ResolveLabelColors`, тест
  `ResolveLabelColors_uses_round_robin_for_category_labels`), а не deprecated. Шаги миграции 1–4
  оригинала и пример deployment ниже в коде не прослежены.
language: ru-RU
tags: [dashspec, adr, presentation, category-chart, color]

dod:
  domain: presentation
  object: category-chart
  decision: color-column

boundaries:
  why: >-
    Category-диаграммы (bar, pie, donut, treemap, windrose) часто имеют неизвестное на момент
    authoring число категорий: whitelist растёт, TOP меняется, переименовываются display
    labels. Цвет через `.dashpalette` / `color_palette` и hash или ordered list по имени
    серии/метки (presentation/charts/series-colors) не масштабируется (автор не должен
    дописывать N цветов при росте данных), нестабильно при rename label и дублирует catalog,
    если цвет уже хранится в data-layer. Заказчик и эксплуатация требуют: цвет задаёт тот, кто
    владеет данными (catalog / API / view); spec только указывает, откуда читать колонку.
  when: >-
    Применяется к category-диаграммам, у которых цвет сущности хранится в data-layer и
    пробрасывается в result set. Line / multi-series charts без изменений: палитра по сериям
    остаётся для time-series и named series. Не входит: color picker в настройках Host (цвет —
    data-layer), автоподбор контраста (a11y), HSL / CSS names в колонке (только `#rrggbb`),
    heatmap (`color_scale`).
  where:
    include:
      - src/DashSpec.Execution.Runtime/DiagramBindings.cs
      - src/DashSpec.Execution.Runtime/DiagramKindRegistry.cs
      - src/DashSpec.Execution.Runtime/CategoryChartPayloadBuilder.cs
      - src/DashSpec.Execution.Runtime/ChartDataBuilder.cs
      - src/DashSpec.Execution.Runtime/ChartDefaultPalette.cs
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - tests/DashSpec.Core.Tests/ChartRuntimeTests.cs
      - tests/DashSpec.Core.Tests/ChartDefaultPaletteTests.cs
    exclude: []

decision:
  what: >-
    Для category chart kinds добавляется optional binding `color = <column>` — имя колонки
    result set, как `x`, `y`, `reference`. Синтаксис симметричен decision о `as`
    (language/diagram/column-as): `color = chart_color as "…"` допустим (`color_as` для
    подписи не используется). `QueryCompiler` / `DiagramBindings.SelectedSqlColumns` включают
    колонку `color`, если binding задан. Значение в row — hex `#rrggbb`; невалидное / NULL получает
    цвет следующего шага приоритета. `CategoryChartPayloadBuilder` заполняет
    `ChartSeries.PointColors[]` по категории в порядке: 1 — колонка `color` (binding задан, в row
    `#` и 6 знаков); 2 — диаграмма с `reference`: спокойный `#60a5fa`; 3 — значение выше percent
    cap (`y_max` / `value_axis_max`): `#ef4444`; 4 — палитра: round-robin по порядку меток, в
    режиме `color_mode = single` — цвет `default`; без палитры в spec — сгенерированный пул
    `ChartDefaultPalette`. `transform series` / TOP-N **Other** сохраняет цвета по индексам
    исходных категорий; агрегат Other получает `#94a3b8` (для серий — цвет `default`).
    Ответственность слоёв: data / catalog хранит цвет сущности и admin UI; SQL view пробрасывает
    колонку в result set; spec только wire'ит `x`, `y`, `color = …` — без перечисления категорий и
    hex; Core/Host читает колонку, применяет порядок приоритета и fallback pool. Spec не правится
    при добавлении новой сущности в catalog. Для category charts с `color = column` палитра в spec
    не обязательна; line / multi-series charts продолжают использовать палитру по сериям.
  trade_off: ""

alternatives:
  - id: separate-colors-column-syntax
    option: "`colors column = …` отдельный синтаксис."
    why: >-
      Дублирует роль binding; `color =` достаточно.
  - id: colors-from-qualified-path
    option: "`colors from view.column`."
    why: >-
      View уже задан в `datasource`; лишний qualified path.
  - id: large-palette-in-spec
    option: Palette на все категории в spec.
    why: >-
      Не масштабируется; дублирует catalog.
  - id: palette-only-without-column
    option: Только palette, без column.
    why: >-
      Разделение автора и data-layer нарушено.

invariants:
  - id: category-chart.color-is-result-set-column
    rule: >-
      `color = <column>` — binding имени колонки result set для category chart kinds; колонка
      включается в SELECT только когда binding задан.
    enforcement: test
  - id: category-chart.color-column-used-when-bound
    rule: >-
      `CategoryChartPayloadBuilder` строит `ChartSeries.PointColors[]` по колонке `color`, когда
      binding задан и значение в row — valid hex.
    enforcement: test
  - id: category-chart.color-precedence
    rule: >-
      Порядок цвета категории: колонка `color` (валидный `#rrggbb`) → диаграмма с `reference`
      (спокойный `#60a5fa`) → значение выше percent cap (`#ef4444`) → палитра (round-robin по
      меткам; в `color_mode = single` — цвет `default`; без палитры — `ChartDefaultPalette`).
    enforcement: test
  - id: category-chart.invalid-or-null-falls-back
    rule: >-
      Невалидное (`#rrggbb`) или NULL значение в колонке получает цвет следующего шага приоритета.
    enforcement: manual
  - id: category-chart.spec-lists-no-categories
    rule: >-
      Spec содержит только wiring `x`, `y`, `color = …` — без перечисления категорий и hex.
    enforcement: manual
  - id: category-chart.palette-optional-with-column
    rule: >-
      Для category charts с `color = column` `.dashpalette` не обязателен; line / multi-series
      charts продолжают использовать палитру по сериям.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/charts/series-colors
    kind: extends
  - target: language/diagram/column-as
    kind: complements
  - target: host/dev-spec/resolve-and-dashboard-palette
    kind: complements
  - target: presentation/category-chart/bar-reference-markers
    kind: complements
  - target: presentation/charts/scale-and-color-properties
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DiagramBindings.cs
        member: DiagramBindings.SelectColumnRoles
      role: enforces
      invariants: [category-chart.color-is-result-set-column]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DiagramBindings.cs
        member: DiagramBindings.SelectedSqlColumns
      role: enforces
      invariants: [category-chart.color-is-result-set-column]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/QueryCompiler.cs
        member: QueryCompiler
      role: enforces
      invariants: [category-chart.color-is-result-set-column]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DiagramKindRegistry.cs
        member: DiagramKindRegistry
      role: subject
      invariants: [category-chart.color-is-result-set-column]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CategoryChartPayloadBuilder.cs
        member: CategoryChartPayloadBuilder
      role: enforces
      invariants:
        - category-chart.color-column-used-when-bound
        - category-chart.color-precedence
        - category-chart.invalid-or-null-falls-back
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartDataBuilder.cs
        member: ChartSeries
      role: subject
      invariants: [category-chart.color-column-used-when-bound]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartDefaultPalette.cs
        member: ChartDefaultPalette
      role: enforces
      invariants:
        - category-chart.invalid-or-null-falls-back
        - category-chart.palette-optional-with-column
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ChartRuntimeTests.cs
        member: CategoryChartPayloadBuilder_uses_color_column_when_bound
      role: enforces
      invariants: [category-chart.color-column-used-when-bound]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CategoryChartPayloadBuilder.cs
        member: CategoryChartPayloadBuilder.ResolveBarPointColors
      role: enforces
      invariants: [category-chart.color-precedence]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ChartRuntimeTests.cs
        member: CategoryChartPayloadBuilder_marks_bars_over_percent_cap_red
      role: enforces
      invariants: [category-chart.color-precedence]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ChartRuntimeTests.cs
        member: BuildLineOrBar_builds_category_bar_with_reference_bindings
      role: enforces
      invariants: [category-chart.color-precedence]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ChartDefaultPaletteTests.cs
        member: ChartDefaultPaletteTests
      role: subject
      invariants: [category-chart.palette-optional-with-column]
---

## Синтаксис

Пример ниже — в синтаксисе на момент решения; действующая форма — см.
`language/diagram/kinds-registry`.

```text
diagram demo_stakeholder_utilization_bar

bar
  x = app_name
  y = utilization_pct
  color = chart_color
end bar
```

## Приоритет цвета per category

| Приоритет | Источник | Когда |
|-----------|----------|------|
| 1 | Semantic bar rules | `reference` marker (presentation/category-chart/bar-reference-markers); превышение `y_max` / percent cap — фиксированный alert color |
| 2 | **`color` column** | binding задан, значение в row — valid hex |
| 3 | Host fallback | `ChartDefaultPalette` (generated pool); **не** требует `.dashpalette` в spec |

**Изменено по коду (отдельного решения нет).** Было: 1 — semantic bar rules (маркер `reference`;
превышение `y_max` / percent cap — фиксированный alert color), 2 — колонка `color`, 3 — fallback;
hash / round-robin по label — deprecated для category. Стало
(`CategoryChartPayloadBuilder.ResolveBarPointColors`): 1 — валидное значение колонки `color`;
2 — диаграмма с `reference` — спокойный `#60a5fa`; 3 — значение выше percent cap — `#ef4444`;
4 — round-robin по порядку меток из палитры spec (`ChartColorResolver.ResolveLabelColors`; в
`color_mode = single` — цвет `default`), без палитры в spec — `ChartDefaultPalette`. Round-robin
по label — действующий fallback для category-видов без колонки `color`, а не deprecated.

## Ответственность слоёв

| Слой | Ответственность |
|------|-----------------|
| **Data / catalog** (вне DashSpec Host) | Хранение цвета сущности (`chart_color`), UI admin, seed/migration |
| **SQL view** | Проброс колонки в result set (`chart_color`, join на catalog) |
| **Spec** | Wiring: `x`, `y`, `color = …` — **без** перечисления категорий и hex |
| **DashSpec Core/Host** | Чтение колонки, validation, semantic overrides, fallback pool |

## Статус механизмов палитры после решения

| Механизм | Статус |
|----------|--------|
| `color = column` | **Канон** для category charts с catalog-backed цветом |
| `color_palette` / `.dashpalette` | **Optional legacy** — demo, air-gap, deployments без catalog column |
| `series_colors` inline | Optional override по имени (редко) |
| Hash / round-robin по label | **Deprecated** для category; удалить после migration slice |
| `ChartDefaultPalette` (Host) | Fallback при NULL / без binding |

## Пример deployment (demo)

- Migration: `demo.apps.chart_color VARCHAR(7) NULL`
- Admin API: редактирование цвета сущности
- Views: `… a.chart_color` в bar/pie datasources
- Spec: `color = chart_color`; `use palette demo_apps` снимается после rollout

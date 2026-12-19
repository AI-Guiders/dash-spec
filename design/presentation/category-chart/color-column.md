---
type: ADR
schema_version: 2
title: "Category chart color — column binding"
description: >-
  Для category-диаграмм цвет читается из колонки result set (`color = <column>`): spec только
  указывает колонку, а хранит цвет data-layer.
status: accepted
implementation: >-
  Проверено при переезде. Есть: `color` в ролях колонок category-видов
  (`DiagramBindings.SelectColumnRoles`), `DiagramBindings.SelectedSqlColumns`,
  `CategoryChartPayloadBuilder`, `ChartSeries.PointColors`, `ChartDefaultPalette`, тест
  `CategoryChartPayloadBuilder_uses_color_column_when_bound`. Расхождения: файла `charts.js` в
  исходниках нет (остался только в publish-выходе сборки); свойства `color` в
  `DiagramKindRegistry.cs` не найдено — роли колонок заданы в
  round-robin по метке для category-меток всё ещё покрыт тестом
  (`ChartDefaultPaletteTests.ResolveLabelColors_uses_round_robin_for_category_labels`), хотя
  решение помечает hash / round-robin как deprecated. Шаги миграции 1–4 оригинала при переезде
  не прослежены.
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
    колонку `color`, если binding задан. Значение в row — hex `#rrggbb` (6 hex digits);
    Core/Host валидирует, невалидное / NULL даёт fallback. `CategoryChartPayloadBuilder` строит
    `ChartSeries.PointColors[]` по категории с приоритетом: 1 — semantic bar rules (маркер
    `reference`; превышение `y_max` / percent cap — фиксированный alert color); 2 — колонка
    `color` (binding задан, значение в row — valid hex); 3 — Host fallback `ChartDefaultPalette`
    (generated pool), который не требует `.dashpalette` в spec. `transform series` / TOP-N
    **Other** сохраняет цвета по индексам исходных категорий; для агрегата Other — `default`
    fallback color. Ответственность слоёв: data / catalog хранит цвет сущности и admin UI;
    SQL view пробрасывает колонку в result set; spec только wire'ит `x`, `y`, `color = …` — без
    перечисления категорий и hex; Core/Host читает колонку, валидирует, применяет semantic
    overrides и fallback pool. Spec не правится при добавлении новой сущности в catalog.
    Для category charts с `color = column` `.dashpalette` не обязателен; hash / round-robin по
    label — deprecated для category, удалить после migration slice.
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
  - id: category-chart.precedence-semantic-over-column
    rule: >-
      Semantic bar rules (маркер `reference`, превышение `y_max` / percent cap) сильнее колонки
      `color`; колонка сильнее fallback `ChartDefaultPalette`.
    enforcement: manual
  - id: category-chart.invalid-or-null-falls-back
    rule: >-
      Невалидное или NULL значение в колонке даёт fallback `ChartDefaultPalette`.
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
        - category-chart.precedence-semantic-over-column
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
        file: tests/DashSpec.Core.Tests/ChartDefaultPaletteTests.cs
        member: ChartDefaultPaletteTests
      role: subject
      invariants: [category-chart.palette-optional-with-column]
---

## Синтаксис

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

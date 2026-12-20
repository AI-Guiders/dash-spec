---
type: ADR
schema_version: 2
title: "Цвета серий диаграмм в спеке"
description: >-
  Цвета серий задаются в dashspec: палитра `[palette.<id>]` в библиотеке диаграмм и свойства
  `color_palette`, `colors`, `series_colors` у diagram и presentation; хост править не нужно.
status: accepted
implementation: >-
  Реализовано в `ChartColorResolver` (`ApplySeriesColors` — серии, стабильный хеш по имени —
  `ChartColorScheme.StablePaletteIndex`; `ResolveLabelColors` — ось категорий, round-robin по
  порядку меток, «избегает коллизий хеша») и `ChartSeriesPayloadBuilder`. Тесты:
  `ChartColorResolver_maps_palette_and_series_overrides`, `ChartColorResolver_prefix_matches_palette_keys`,
  `ChartColorResolver_applies_dashboard_palette_when_diagram_has_none` (SpecModulesTests),
  `ResolveLabelColors_uses_round_robin_for_category_labels` (ChartDefaultPaletteTests). Файла
  `charts.js` в дереве нет (Chart.js удалён — presentation/render-stack/renderer-resolution).
  Палитра теперь — модуль `module palette <id>`, привязка — `connect { use palette <id> }`.
  Палитра уровня дашборда (`dashboardColorPalette`) — самый слабый слой слияния, добавлена решением
  host/dev-spec/resolve-and-dashboard-palette.
language: ru-RU
tags: [dashspec, adr, charts]

dod:
  domain: presentation
  object: charts
  decision: series-colors

boundaries:
  why: >-
    Heatmap уже умеет `color_scale` из diagram (language/diagram/column-as). Line и bar брали
    фиксированную палитру из скрипта хоста — продуктовые цвета (например, по имени приложения)
    нельзя было задать в dashspec.
  when: >-
    Применяется к diagram и presentation серийных диаграмм (line, bar); bar и line обрабатываются
    одинаково. Для category charts (bar/pie/…) канон цвета — `color = column` из SQL
    (presentation/category-chart/color-column), палитра — необязательный legacy fallback; matrix
    по-прежнему `color_scale`. Не входит в решение: градиенты по точкам, автоподбор контраста
    (доступность) — позже, отдельная палитра уровня дашборда — все диаграммы делят `[palette.*]` из
    library, fallback идёт по имени серии, а не по порядку в ответе SQL.
  where:
    include:
      - src/DashSpec.Execution.Runtime/ChartColorResolver.cs
      - src/DashSpec.Execution.Runtime/ChartSeriesPayloadBuilder.cs
      - src/DashSpec.Execution.Runtime/ChartDataBuilder.cs
      - src/DashSpec.Execution.Core/Resolution/SpecResolveExporter.cs
      - src/DashSpec.Modeling.Parse/Document/UnitProjector.fs
      - tests/DashSpec.Core.Tests/SpecModulesTests.cs
      - tests/DashSpec.Core.Tests/ChartDefaultPaletteTests.cs
    exclude: []

decision:
  what: >-
    Палитра серий — именованный набор: сейчас модуль `module palette <id>` (на момент решения —
    секция `[palette.<id>]` в библиотеке диаграмм): `colors` — упорядоченный fallback через запятую
    (стабильный хеш по имени серии, не по порядку в данных), `default` — цвет неизвестных серий и
    `Other`, остальные ключи — значение серии → hex (ключ — имя серии, совпадение по префиксу:
    `Cursor` → `Cursor IDE`). Diagram и presentation получают свойства `color_palette` (ссылка на
    палитру), `colors` (inline-список по порядку) и `series_colors` (`Name:#hex, Name2:#hex`).
    Порядок слияния от слабого к сильному: палитра дашборда (`use palette <id>` в `connect` —
    host/dev-spec/resolve-and-dashboard-palette) → diagram → presentation preset → presentation
    inline. В рантайме `ChartColorResolver` заполняет `ChartSeries.Color` (для оси категорий —
    `PointColors` round-robin по порядку меток); хост использует `series[].color`, иначе
    fallback-палитру. Новый продукт — строка в модуле палитры, без правки хоста.
  trade_off: ""

alternatives: []

invariants:
  - id: series-colors.palette-keys
    rule: >-
      В палитре (`module palette <id>`) ключи `colors`, `default` и `series_colors` зарезервированы,
      остальные ключи — имя серии → hex, с совпадением по префиксу.
    enforcement: test
  - id: series-colors.fallback-by-series-name
    rule: >-
      Цвет fallback для серии выбирается стабильным хешем по имени серии, а не по порядку серий в
      данных; для оси категорий (одна серия по меткам) — round-robin по порядку меток.
    enforcement: test
  - id: series-colors.merge-order
    rule: >-
      Эффективные цвета серий собираются в порядке diagram → presentation preset → presentation
      inline: более сильная запись перекрывает более слабую.
    enforcement: manual
  - id: series-colors.runtime-color-field
    rule: >-
      `ChartColorResolver` заполняет `ChartSeries.Color`; bar и line раскрашиваются одним
      механизмом, matrix остаётся на `color_scale`.
    enforcement: manual
  - id: series-colors.new-product-without-host-change
    rule: Новый продукт — строка в palette TOML, без правки хоста.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/diagram/column-as
    kind: complements
  - target: language/diagram/kinds-registry
    kind: complements
  - target: presentation/card/transform-diagramlibrary
    kind: complements
  - target: plugins/viz/render-plugins
    kind: complements
  - target: presentation/category-chart/color-column
    kind: complements
  - target: host/dev-spec/resolve-and-dashboard-palette
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartColorResolver.cs
        member: ChartColorResolver.ApplySeriesColors
      role: enforces
      invariants:
        - series-colors.merge-order
        - series-colors.runtime-color-field
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartColorResolver.cs
        member: ChartColorResolver.StablePaletteIndex
      role: enforces
      invariants: [series-colors.fallback-by-series-name]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SpecModulesTests.cs
        member: ChartColorResolver_maps_palette_and_series_overrides
      role: enforces
      invariants:
        - series-colors.palette-keys
        - series-colors.fallback-by-series-name
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/Resolution/SpecResolveExporter.cs
        member: SpecResolveExporter.ResolveEffectiveColorPalette
      role: enforces
      invariants: [series-colors.merge-order]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartSeriesPayloadBuilder.cs
        member: ChartSeriesPayloadBuilder.Build
      role: enforces
      invariants: [series-colors.runtime-color-field]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/UnitProjector.fs
        member: PaletteDocument
      role: subject
      invariants: [series-colors.new-product-without-host-change]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SpecModulesTests.cs
        member: ChartColorResolver_prefix_matches_palette_keys
      role: enforces
      invariants: [series-colors.palette-keys]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SpecModulesTests.cs
        member: ChartColorResolver_maps_palette_and_series_overrides
      role: enforces
      invariants: [series-colors.palette-keys]
---

## Палитра в `@diagramlibrary`

Примеры ниже — в синтаксисе на момент решения; действующая форма — см.
`host/dev-spec/resolve-and-dashboard-palette` (палитра) и `language/diagram/kinds-registry`
(блок диаграммы).

```toml
[palette.demo_apps]
colors = "#3b82f6,#22c55e,#eab308"
default = "#94a3b8"
Tekla = "#e11d48"
Other = "#94a3b8"
```

| Ключ | Смысл |
|------|--------|
| `colors` | упорядоченный fallback через запятую (стабильный хеш по имени серии, не по порядку в данных) |
| `default` | цвет для неизвестных серий и `Other` |
| остальные | значение серии → hex (ключ = имя серии; совпадение по префиксу: `Cursor` → `Cursor IDE`) |

## Свойства diagram и presentation

```toml
[diagram.demo_activity_5min_line]
color_palette = "demo_apps"
series_colors = "LegacyApp:#64748b"
```

| Свойство | Где | Смысл |
|----------|-----|--------|
| `color_palette` | diagram, presentation | ссылка на `[palette.*]` |
| `colors` | diagram, presentation | inline-список по порядку |
| `series_colors` | diagram, presentation | `Name:#hex, Name2:#hex` |

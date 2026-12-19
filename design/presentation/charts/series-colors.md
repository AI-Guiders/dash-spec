---
type: ADR
schema_version: 2
title: "Цвета серий диаграмм в спеке"
description: >-
  Цвета серий задаются в dashspec: палитра `[palette.<id>]` в библиотеке диаграмм и свойства
  `color_palette`, `colors`, `series_colors` у diagram и presentation; хост править не нужно.
status: accepted
implementation: >-
  Реализовано в `ChartColorResolver` (в том числе стабильный индекс по имени серии —
  `StablePaletteIndex`) и `ChartSeriesPayloadBuilder`. Расхождения с текстом решения: файла
  `charts.js` в дереве больше нет; в коде есть палитра уровня дашборда (`dashboardColorPalette` в
  `ChartDataBuilder` и `ChartColorResolver.ApplySeriesColors`, на неё есть тест), хотя в оригинале
  она перечислена в non-goals; для категориальной оси код сознательно берёт round-robin по
  стабильному порядку серий («избегает коллизий хеша»), а не хеш по имени.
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
    В `@diagramlibrary` появляется секция `[palette.<id>]`: `colors` — упорядоченный fallback через
    запятую (стабильный хеш по имени серии, не по порядку в данных), `default` — цвет неизвестных
    серий и `Other`, остальные ключи — значение серии → hex (ключ — имя серии, совпадение по
    префиксу: `Cursor` → `Cursor IDE`). Diagram и presentation получают свойства `color_palette`
    (ссылка на `[palette.*]`), `colors` (inline-список по порядку) и `series_colors`
    (`Name:#hex, Name2:#hex`). Порядок слияния от слабого к сильному: diagram → presentation preset →
    presentation inline. В рантайме `ChartColorResolver` заполняет `ChartSeries.Color`; хост
    использует `series[].color`, иначе fallback-палитру. Новый продукт — строка в palette TOML, без
    правки хоста.
  trade_off: ""

alternatives: []

invariants:
  - id: series-colors.palette-keys
    rule: >-
      В `[palette.<id>]` ключи `colors` и `default` зарезервированы под fallback, остальные ключи —
      имя серии → hex, с совпадением по префиксу.
    enforcement: test
  - id: series-colors.fallback-by-series-name
    rule: >-
      Цвет fallback выбирается стабильным хешем по имени серии, а не по порядку серий в данных.
    enforcement: manual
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

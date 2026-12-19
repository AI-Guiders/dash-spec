---
type: ADR
schema_version: 2
title: "Презентационные умолчания — декларативные пресеты stdlib"
description: >-
  Умолчания оформления таблиц и диаграмм описаны декларативно в пресетах stdlib на самом языке
  DashSpec; ключи презентаций читаются из AST встроенных модулей, прикладные презентации наследуют
  стандартные через `use`.
status: accepted
implementation: >-
  Внедрено: `DashSpecContributorRegistry` (`src/DashSpec.Composition/Plugins/`) собирает встроенные
  ресурсы `stdlib/**/*.ds` из сборок зарегистрированных плагинов; `DashSpecParseOptionsProvider`
  извлекает ключи презентаций из AST встроенных модулей. Табличные пресеты `table_compact` и
  `table_detail` лежат в `src/DashSpec.Execution.Core/stdlib/presentation/` и повторены в
  `plugins/DashSpec.Plugin.Viz.Radzen/stdlib/presentation/`; рядом 13 пресетов диаграмм того же
  `namespace DashSpec.Std` (`bar_vertical_360`, `kpi_compact`, …), решением не описанных. Тестов на
  пресеты, каскад свойств и извлечение ключей из AST нет; словарь ключей (неизвестное свойство —
  ошибка разбора, объявленное плагином — разбирается) проверяют
  `tests/DashSpec.Core.Tests/PresentationVocabularyTests.cs`. Отступление от буквы правила о строковых
  списках — плагин `EChartsVizDashSpecPlugin` объявляет свои ключи списком в C# через контракт
  `IDashSpecPlugin.PresentationProperties` (см. «Изменено по коду» в теле).
language: ru-RU
tags: [dashspec, adr, compiler, stdlib]

dod:
  domain: compiler
  object: stdlib
  decision: presentation-presets

boundaries:
  why: >-
    Скрытые дефолты и строковые списки свойств в C#-коде: значения по умолчанию для таблиц и
    диаграмм (`visible_rows`, `size`, `column_size`, `align`, `grid_lines`, `markers`) частично
    задавались в C#-компонентах (`TypedTableGrid`, `RadzenCardViz`), а допустимые ключи презентаций
    дублировались строковым массивом `PresentationProperties` в `DashSpecParseOptionsProvider`.
  when: >-
    Применяется к stdlib-пресетам презентаций и к извлечению допустимых ключей презентаций.
  where:
    include:
      - src/DashSpec.Composition/Plugins/DashSpecContributorRegistry.cs
      - src/DashSpec.Composition/Plugins/DashSpecParseOptionsProvider.cs
      - src/DashSpec.Execution.Core/stdlib/presentation/**
    exclude: []

decision:
  what: >-
    `DashSpecContributorRegistry` автоматически обнаруживает встроенные ресурсы `stdlib/**/*.ds` во
    всех зарегистрированных сборках плагинов. `DashSpecParseOptionsProvider` извлекает допустимые
    ключи свойств презентации напрямую из AST (`DashSpecAstNode.PropertyAssignment`) встроенных
    модулей stdlib (сейчас — всех `stdlib/**/*.ds` из сборок плагинов, не только
    `stdlib/presentation/*.ds`) через `DashSpecSurfaceSyntax.parse` — без зашитых в C# строковых
    списков; исключение — ключи, которые плагин объявляет сам через контракт
    `IDashSpecPlugin.PresentationProperties`. В `stdlib/presentation/` (`namespace DashSpec.Std`)
    добавлены стандартные табличные пресеты `table_compact` и `table_detail` (сейчас там же 13
    стандартных пресетов диаграмм — `bar_vertical_360`, `kpi_compact` и другие); прикладные
    презентации наследуют их через `use table_compact` / `use table_detail` и переопределяют только
    отличия; каскад разрешения свойств строго детерминирован: пресет stdlib → презентация проекта
    (`.ds`) → `columns { … }` diagram.
  trade_off: >-
    Отказ от нетипизированных дефолтов означает, что каждое презентационное умолчание описывается
    декларативно на самом языке DashSpec в `stdlib/presentation/*.ds`.

alternatives: []

invariants:
  - id: language-plugin.stdlib-discovered-from-plugins
    rule: >-
      `DashSpecContributorRegistry` автоматически обнаруживает встроенные `stdlib/**/*.ds` во
      всех зарегистрированных сборках плагинов.
    enforcement: manual
  - id: language-plugin.presentation-keys-from-ast
    rule: >-
      Допустимые ключи презентаций извлекаются из AST встроенных модулей stdlib (сейчас — всех
      `stdlib/**/*.ds`, не только `stdlib/presentation/*.ds`); отдельного строкового списка ключей
      в C# нет. Исключение (изменено по коду): список, который плагин объявляет сам через контракт
      `IDashSpecPlugin.PresentationProperties`.
    enforcement: manual
  - id: language-plugin.defaults-declared-in-stdlib-ds
    rule: >-
      Презентационные умолчания описаны декларативно в `stdlib/presentation/*.ds` и видны
      авторам; прикладные презентации наследуют `table_compact` / `table_detail` через `use` и
      переопределяют только отличия.
    enforcement: manual
  - id: language-plugin.deterministic-preset-cascade
    rule: >-
      Каскад разрешения свойств: пресет stdlib → презентация проекта (`.ds`) → `columns { … }`
      diagram.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: compiler/compiler/report-compiler-port
    kind: complements
  - target: language/syntax/typed-clause-and-block-keywords
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/DashSpecContributorRegistry.cs
        member: DashSpecContributorRegistry
      role: enforces
      invariants: [language-plugin.stdlib-discovered-from-plugins]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/DashSpecParseOptionsProvider.cs
        member: DashSpecParseOptionsProvider
      role: enforces
      invariants: [language-plugin.presentation-keys-from-ast]
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.ECharts/Plugins/EChartsVizDashSpecPlugin.cs
        member: PresentationProperties
      role: exception
      invariants: [language-plugin.presentation-keys-from-ast]
---

## Стандартные табличные пресеты

Значения в коде (`src/DashSpec.Execution.Core/stdlib/presentation/`); при решении свойств
`density` и `column_filters` не было, а `page_size` у `table_compact` был `0`:

- **`table_compact.ds`**: `size = content`, `column_size = content`, `align = left`,
  `density = compact`, `column_filters = true`, `visible_rows = 8`, `page_size = 15`,
  `frozen_columns = 0`, `grouping = off`.
- **`table_detail.ds`**: `size = content`, `column_size = content`, `align = left`,
  `density = comfortable`, `column_filters = true`, `visible_rows = 15`, `page_size = 15`,
  `frozen_columns = 0`, `grouping = off`.

В той же папке 13 стандартных пресетов диаграмм (`area_bottom_320`, `bar_bottom_320`,
`bar_horizontal_360`, `bar_stacked_360`, `bar_vertical_360`, `donut_right_360`,
`gantt_timeline`, `heatmap_tall`, `histogram_320`, `kpi_compact`, `pie_right_360`,
`scatter_360`, `sparkline_64`). Оба табличных пресета повторены в
`plugins/DashSpec.Plugin.Viz.Radzen/stdlib/presentation/`.

Каскад разрешения свойств строго детерминирован:

```text
stdlib preset (DashSpec.Std)  →  project presentation (.ds)  →  diagram columns { ... }
```

**Изменено по коду (отдельного решения нет).** Было: в C# нет зашитого строкового списка ключей.
Стало: плагин `EChartsVizDashSpecPlugin`
(`plugins/viz/DashSpec.Plugin.Viz.ECharts/Plugins/EChartsVizDashSpecPlugin.cs`) объявляет свои
ключи строковым списком в C# (`PresentationProperties` → `x_axis_placement`, `y_axis_placement`,
`align`) через контракт `IDashSpecPlugin.PresentationProperties`, и `DashSpecParseOptionsProvider`
добавляет их к ключам, извлечённым из AST.

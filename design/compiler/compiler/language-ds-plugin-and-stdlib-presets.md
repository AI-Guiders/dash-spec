---
type: ADR
schema_version: 2
title: "Плагин компилятора языка (language_ds / IReportCompiler), стандартные презентационные пресеты в stdlib и отказ от нетипизированных дефолтов"
description: >-
  Хост работает с текстом `.ds` только через единый порт `IReportCompiler`, реализованный
  встроенным плагином `language_ds`; презентационные умолчания описаны декларативно в
  stdlib-пресетах `.ds`, а `use <preset>` и блочные ключевые слова — явные кейсы DU, не строки.
status: accepted
implementation: >-
  Внедрено: `IReportCompiler` в `src/DashSpec.Compiler.Contract`; встроенный плагин
  `DashSpecLanguageBuiltinPlugin` (id `language_ds`, сам реализует `IReportCompiler`) в
  `src/DashSpec.Composition/Plugins/Builtins/`; `DashSpecContributorRegistry` собирает встроенные
  ресурсы `stdlib/**/*.ds` из сборок зарегистрированных плагинов; `DashSpecParseOptionsProvider`
  извлекает ключи презентаций из AST встроенных модулей; `ClauseKind.UsePresetClause` объявлен в
  `src/DashSpec.Modeling.Parse/Syntax/SurfaceValueSyntax.fs`; DU `DashSpecBlockKeyword`,
  `DashSpecKeyword`, `TableColumnSize`, `TableColumnAlign`, `TableSortDirection` — в файлах
  `Syntax/DashSpecBlockKeyword.fs` и `Syntax/TableSyntaxTypes.fs`. Правило для хоста проверяет
  `LayerDependencyTests.Host_must_not_parse_or_compile_dashspec`. Состав `IReportCompiler` в коде:
  `Compile` (две перегрузки), `ReadRuntimePath`, `ParseHost`, `ParseHostFile`, `ParseCatalog`,
  `ParseCatalogFile`, `ParseRuntime`, `ParseLayout`, `TryDiscoverHostSpecPath`, `ReadEmbeddedUnit`;
  планировавшихся `Parse`, `Validate`, `ReadCatalog`, `TryLoadHostConfiguration`,
  `ParseRuntimeFile`, `ResolveRuntimeConfigPath` в контракте нет. Табличные пресеты
  `table_compact` и `table_detail` лежат в `src/DashSpec.Execution.Core/stdlib/presentation/` и
  повторены в `plugins/DashSpec.Plugin.Viz.Radzen/stdlib/presentation/`; рядом 13 пресетов
  диаграмм того же `namespace DashSpec.Std` (`bar_vertical_360`, `kpi_compact`, …), решением не
  описанных. Тестов на пресеты, каскад свойств и извлечение ключей из AST нет. Расхождение с
  инвариантом `language-plugin.presentation-keys-from-ast`: плагин `EChartsVizDashSpecPlugin`
  объявляет свои ключи строковым списком в C# (`PresentationProperties` → `x_axis_placement`,
  `y_axis_placement`, `align`) через контракт `IDashSpecPlugin.PresentationProperties`, и
  `DashSpecParseOptionsProvider` добавляет их к ключам из AST; решения корпуса об этом нет.
language: ru-RU
tags: [dashspec, adr, compiler]

dod:
  domain: compiler
  object: compiler
  decision: language-ds-plugin-and-stdlib-presets

boundaries:
  why: >-
    Прямые вызовы парсера `.ds` из `DashSpec.Host` и `DashSpec.Execution.Compilation`:
    `DashSpec.Host`, `ReportSpecBootstrap` и `DashSpecDefaultShell` напрямую вызывали статические
    фасады `DashSpecParser.Compile`, `CatalogReader`, `HostModuleParser` и `RuntimeModuleParser` —
    это связывало хост с конкретным текстовым представлением `.ds` и мешало как подмене
    фронтенда компиляции (например, на загрузчик предкомпилированных пакетов), так и чистому
    разделению микроядра и языковых плагинов
    (`language/construct/pluggable-compiler-microkernel-and-value-types`). Скрытые дефолты и
    строковые списки свойств в C#-коде: значения по умолчанию для таблиц и диаграмм
    (`visible_rows`, `size`, `column_size`, `align`, `grid_lines`, `markers`) частично задавались
    в C#-компонентах (`TypedTableGrid`, `RadzenCardViz`), а допустимые ключи презентаций
    дублировались строковым массивом `PresentationProperties` в
    `DashSpecParseOptionsProvider`. Строковая типизация в AST: директива наследования пресетов
    `use <preset>` и блочные ключевые слова (`when`, `table`, `columns`, `entry`, `import`)
    обрабатывались строковыми сравнениями (`DirectiveClause("use", …)`,
    `DashSpecBlockKeyword.Other`) вместо явных кейсов F# Discriminated Unions.
  when: >-
    Применяется к порту компиляции и чтения модулей спецификации, к stdlib-пресетам
    презентаций и к типизации AST и свойств таблиц.
  where:
    include:
      - src/DashSpec.Compiler.Contract/**
      - src/DashSpec.Composition/Plugins/**
      - src/DashSpec.Modeling.Parse/Syntax/**
      - src/DashSpec.Execution.Core/stdlib/presentation/**
      - tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
    exclude: []

decision:
  what: >-
    В `DashSpec.Compiler.Contract` вводится единый порт компиляции и чтения модулей спецификации
    `IReportCompiler`; его реализация вынесена во встроенный плагин `DashSpecLanguageBuiltinPlugin`
    (`id = "language_ds"`), регистрирующий `IReportCompiler` в DI-контейнере. Архитектурный тест
    `LayerDependencyTests.Host_must_not_parse_or_compile_dashspec` запрещает из `DashSpec.Host`
    прямое обращение к фасадам `DashSpec.Execution.Parsing.DashSpecParser`,
    `DashSpec.Execution.Parsing.CatalogReader` и к точкам разбора `DashSpec.Modeling.Parse`
    (`UnitProjector`, `Lexing`, `Syntax`, `Document.DashSpecCompiler`, `Document.DashboardComposer`,
    `Document.DashboardParser`, `Document.DocumentProjector`, `Document.TabParser`,
    `Catalog.CatalogParser`; при решении список назывался `DashSpecParser`, `CatalogReader`,
    `HostModuleParser`, `RuntimeModuleParser` — двух последних в коде нет).
    `DashSpecContributorRegistry` автоматически обнаруживает встроенные ресурсы
    `stdlib/**/*.ds` во всех зарегистрированных сборках плагинов. `DashSpecParseOptionsProvider`
    извлекает допустимые ключи свойств презентации напрямую из AST
    (`DashSpecAstNode.PropertyAssignment`) встроенных модулей stdlib (сейчас — всех
    `stdlib/**/*.ds` из сборок плагинов, не только `stdlib/presentation/*.ds`) через
    `DashSpecSurfaceSyntax.parse` — без зашитых в C# строковых списков. В
    `stdlib/presentation/` (`namespace DashSpec.Std`) добавлены стандартные табличные пресеты
    `table_compact` и `table_detail` (сейчас там же 13 стандартных пресетов диаграмм —
    `bar_vertical_360`, `kpi_compact` и другие); прикладные презентации наследуют их через
    `use table_compact` / `use table_detail` и переопределяют только отличия; каскад разрешения
    свойств строго детерминирован: пресет stdlib → презентация проекта (`.ds`) →
    `columns { … }` diagram. В AST строковые фолбэки заменены явными кейсами DU:
    `ClauseKind.UsePresetClause of target: string`, `DashSpecBlockKeyword.When | Table |
    Columns | Entry | ImportBlock`, `DashSpecKeyword.Use`; для таблиц введены доменные DU
    `TableColumnSize = Content | Header | Cells | Fill`,
    `TableColumnAlign = Left | Center | Right | Justify`, `TableSortDirection = Asc | Desc`.
  trade_off: >-
    Хост работает с текстом `.ds` исключительно через `IReportCompiler` (выигрыш — прямая дорога
    для загрузки предкомпилированных пакетов отчётов,
    `compiler/compiler/precompiled-report-bundles`); отказ от нетипизированных дефолтов
    означает, что каждое презентационное умолчание описывается декларативно на самом языке
    DashSpec в `stdlib/presentation/*.ds`.

alternatives: []

invariants:
  - id: language-plugin.host-only-through-ireportcompiler
    rule: >-
      `DashSpec.Host` не обращается напрямую к фасадам `DashSpec.Execution.Parsing.DashSpecParser`,
      `DashSpec.Execution.Parsing.CatalogReader` и к точкам разбора `DashSpec.Modeling.Parse` из
      списка теста `Host_must_not_parse_or_compile_dashspec` (при решении — `DashSpecParser`,
      `CatalogReader`, `HostModuleParser`, `RuntimeModuleParser`) — только через `IReportCompiler`.
    enforcement: test
  - id: language-plugin.stdlib-discovered-from-plugins
    rule: >-
      `DashSpecContributorRegistry` автоматически обнаруживает встроенные `stdlib/**/*.ds` во
      всех зарегистрированных сборках плагинов.
    enforcement: manual
  - id: language-plugin.presentation-keys-from-ast
    rule: >-
      Допустимые ключи презентаций извлекаются из AST встроенных модулей stdlib (сейчас — всех
      `stdlib/**/*.ds`, не только `stdlib/presentation/*.ds`); в C# нет зашитого строкового
      списка ключей.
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
  - id: language-plugin.typed-ast-no-string-fallback
    rule: >-
      `use <preset>` и блочные ключевые слова `when`, `table`, `columns`, `entry`, `import` —
      явные кейсы DU; сопоставление идёт по DU без сравнения сырых строк.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: quality/architecture-tests/build-guards
    kind: complements
  - target: quality/architecture-tests/surfaces-read-ir-must-not-parse
    kind: complements
  - target: language/syntax/unified-graph-pipeline-and-typed-ast
    kind: complements
  - target: language/construct/pluggable-compiler-microkernel-and-value-types
    kind: complements
  - target: language/construct/hierarchy-three-tiers
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Compiler.Contract/IReportCompiler.cs
        member: IReportCompiler
      role: subject
      invariants: [language-plugin.host-only-through-ireportcompiler]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/Builtins/DashSpecLanguageBuiltinPlugin.cs
        member: DashSpecLanguageBuiltinPlugin
      role: enforces
      invariants: [language-plugin.host-only-through-ireportcompiler]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
        member: Host_must_not_parse_or_compile_dashspec
      role: enforces
      invariants: [language-plugin.host-only-through-ireportcompiler]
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
        file: src/DashSpec.Modeling.Parse/Syntax/SurfaceValueSyntax.fs
        member: UsePresetClause
      role: enforces
      invariants: [language-plugin.typed-ast-no-string-fallback]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/DashSpecBlockKeyword.fs
        member: DashSpecBlockKeyword
      role: enforces
      invariants: [language-plugin.typed-ast-no-string-fallback]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/TableSyntaxTypes.fs
        member: TableColumnSize
      role: enforces
      invariants: [language-plugin.typed-ast-no-string-fallback]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/TableSyntaxTypes.fs
        member: TableColumnAlign
      role: enforces
      invariants: [language-plugin.typed-ast-no-string-fallback]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/TableSyntaxTypes.fs
        member: TableSortDirection
      role: enforces
      invariants: [language-plugin.typed-ast-no-string-fallback]
---

## Контракт `IReportCompiler`

Состав в коде (`src/DashSpec.Compiler.Contract/IReportCompiler.cs`):

- `Compile(string text, string? specDirectory, DashSpecParseOptions parseOptions)` /
  `Compile(string text, string? specDirectory)`
- `ReadRuntimePath(string text)`
- `ParseHost(string text, string? specDirectory = null)` / `ParseHostFile(string path)`
- `ParseCatalog(string text)` / `ParseCatalogFile(string path)`
- `ParseRuntime(string text)`
- `ParseLayout(string text)`
- `TryDiscoverHostSpecPath(string directory, bool skipLocalConfig = false)`
- `ReadEmbeddedUnit(string logicalPath)`

Не внедрены (входили в планировавшийся контракт): `Parse`, `Validate`, `ReadCatalog`,
`TryLoadHostConfiguration`, `ParseRuntimeFile`, `ResolveRuntimeConfigPath`.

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

## Строгая типизация AST и доменных свойств таблиц

Строковые фолбэки заменены на явные кейсы DU (сейчас `ClauseKind` объявлен в
`Syntax/SurfaceValueSyntax.fs`, `DashSpecBlockKeyword` и `DashSpecKeyword` — в
`Syntax/DashSpecBlockKeyword.fs`):

- `ClauseKind.UsePresetClause of target: string`
- `DashSpecBlockKeyword.When | Table | Columns | Entry | ImportBlock`
- `DashSpecKeyword.Use`

Доменные DU для размера и выравнивания таблиц и столбцов (`Syntax/TableSyntaxTypes.fs`):

- `TableColumnSize = Content | Header | Cells | Fill`
- `TableColumnAlign = Left | Center | Right | Justify`
- `TableSortDirection = Asc | Desc`

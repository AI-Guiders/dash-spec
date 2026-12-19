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
  Реализован в `DashSpec.Compiler.Contract` (`IReportCompiler`), `DashSpecLanguageBuiltinPlugin`
  (id `language_ds`; сам реализует `IReportCompiler`), `DashSpecContributorRegistry`
  (авто-обнаружение встроенных `stdlib/**/*.ds` из плагинов), `DashSpecParseOptionsProvider`
  (ключи презентаций из AST), `stdlib/presentation/table_compact.ds` и `table_detail.ds`
  (namespace DashSpec.Std), `ClauseKind.UsePresetClause` и типизированных DU `TableColumnSize`
  / `TableColumnAlign` / `TableSortDirection` / `DashSpecBlockKeyword`; защищено архитектурным
  тестом `LayerDependencyTests.Host_must_not_parse_or_compile_dashspec`. Состав `IReportCompiler`
  в коде отличается от списка в решении: есть `Compile` (две перегрузки), `ReadRuntimePath`,
  `ParseHost`, `ParseHostFile`, `ParseCatalog`, `ParseCatalogFile`, `ParseRuntime`, `ParseLayout`,
  `TryDiscoverHostSpecPath`, `ReadEmbeddedUnit`; методов `Parse`, `Validate`,
  `TryLoadHostConfiguration`, `ParseRuntimeFile`, `ResolveRuntimeConfigPath` в контракте нет.
  `ClauseKind.UsePresetClause` объявлен в `Syntax/SurfaceValueSyntax.fs`, а не в
  `DashSpecAstNodes.fs`. Файлы `table_compact.ds` и `table_detail.ds` лежат в двух местах —
  `src/DashSpec.Execution.Core/stdlib/presentation/` и
  `plugins/DashSpec.Plugin.Viz.Radzen/stdlib/presentation/`.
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
    `LayerDependencyTests.Host_must_not_parse_or_compile_dashspec` запрещает любое прямое
    обращение к `DashSpecParser`, `CatalogReader`, `HostModuleParser` и `RuntimeModuleParser` из
    `DashSpec.Host`. `DashSpecContributorRegistry` автоматически обнаруживает встроенные ресурсы
    `stdlib/**/*.ds` во всех зарегистрированных сборках плагинов. `DashSpecParseOptionsProvider`
    извлекает допустимые ключи свойств презентации напрямую из AST
    (`DashSpecAstNode.PropertyAssignment`) встроенных модулей `stdlib/presentation/*.ds` через
    `DashSpecSurfaceSyntax.parse` — без зашитых в C# строковых списков. В
    `stdlib/presentation/` (`namespace DashSpec.Std`) добавлены стандартные табличные пресеты
    `table_compact` и `table_detail`; прикладные презентации наследуют их через
    `use table_compact` / `use table_detail` и переопределяют только отличия; каскад разрешения
    свойств строго детерминирован: пресет stdlib → презентация проекта (`.ds`) →
    `columns { … }` diagram. В AST строковые фолбэки заменены явными кейсами DU:
    `ClauseKind.UsePresetClause of presetId: string`, `DashSpecBlockKeyword.When | Table |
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
      `DashSpec.Host` не обращается к `DashSpecParser`, `CatalogReader`, `HostModuleParser` и
      `RuntimeModuleParser` напрямую — только через `IReportCompiler`.
    enforcement: static-analysis
  - id: language-plugin.stdlib-discovered-from-plugins
    rule: >-
      `DashSpecContributorRegistry` автоматически обнаруживает встроенные `stdlib/**/*.ds` во
      всех зарегистрированных сборках плагинов.
    enforcement: manual
  - id: language-plugin.presentation-keys-from-ast
    rule: >-
      Допустимые ключи презентаций извлекаются из AST модулей `stdlib/presentation/*.ds`; в C#
      нет зашитого строкового списка ключей.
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

- `Compile(string text, string? specDirectory, DashSpecParseOptions? options)`
- `Parse(string text, DashSpecParseOptions? options)`
- `Validate(string text, string? specDirectory, DashSpecParseOptions? options)`
- `ReadCatalog(string catalogFilePath)` / `ParseCatalog(string text, string? directory)`
- `TryLoadHostConfiguration(string? specDirectory, out HostModuleConfiguration config)`
- `ReadRuntimePath(string text)` / `ParseRuntimeFile(string runtimeFilePath)` /
  `ResolveRuntimeConfigPath(...)`

## Стандартные табличные пресеты

- **`table_compact.ds`**: `size = content`, `column_size = content`, `align = left`,
  `visible_rows = 8`, `page_size = 0`, `frozen_columns = 0`, `grouping = off`.
- **`table_detail.ds`**: `size = content`, `column_size = content`, `align = left`,
  `visible_rows = 15`, `page_size = 15`, `frozen_columns = 0`, `grouping = off`.

Каскад разрешения свойств строго детерминирован:

```text
stdlib preset (DashSpec.Std)  →  project presentation (.ds)  →  diagram columns { ... }
```

## Строгая типизация AST и доменных свойств таблиц

В `DashSpecAstNodes.fs` и `DashSpecBlockKeyword.fs` строковые фолбэки заменены на явные кейсы DU:

- `ClauseKind.UsePresetClause of presetId: string`
- `DashSpecBlockKeyword.When | Table | Columns | Entry | ImportBlock`
- `DashSpecKeyword.Use`

Доменные DU для размера и выравнивания таблиц и столбцов:

- `TableColumnSize = Content | Header | Cells | Fill`
- `TableColumnAlign = Left | Center | Right | Justify`
- `TableSortDirection = Asc | Desc`

---
type: ADR
schema_version: 2
title: "Порт компилятора языка: хост читает .ds только через IReportCompiler"
description: >-
  Хост работает с текстом `.ds` только через единый порт `IReportCompiler`, который реализует
  встроенный плагин `language_ds`; прямые вызовы фасадов разбора из хоста запрещены
  архитектурным тестом.
status: accepted
implementation: >-
  Внедрено: `IReportCompiler` в `src/DashSpec.Compiler.Contract`; встроенный плагин
  `DashSpecLanguageBuiltinPlugin` (id `language_ds`, сам реализует `IReportCompiler`) в
  `src/DashSpec.Composition/Plugins/Builtins/`; правило для хоста проверяет
  `LayerDependencyTests.Host_must_not_parse_or_compile_dashspec` — он запрещает список точек
  разбора, а не сборку целиком
  (`quality/architecture-tests/surfaces-read-ir-must-not-parse`). Состав `IReportCompiler` в коде:
  `Compile` (две перегрузки), `ReadRuntimePath`, `ParseHost`, `ParseHostFile`, `ParseCatalog`,
  `ParseCatalogFile`, `ParseRuntime`, `ParseLayout`, `TryDiscoverHostSpecPath`, `ReadEmbeddedUnit`;
  планировавшихся `Parse`, `Validate`, `ReadCatalog`, `TryLoadHostConfiguration`,
  `ParseRuntimeFile`, `ResolveRuntimeConfigPath` в контракте нет.
language: ru-RU
tags: [dashspec, adr, compiler]

dod:
  domain: compiler
  object: compiler
  decision: report-compiler-port

boundaries:
  why: >-
    Прямые вызовы парсера `.ds` из `DashSpec.Host` и `DashSpec.Execution.Compilation`:
    `DashSpec.Host`, `ReportSpecBootstrap` и `DashSpecDefaultShell` напрямую вызывали статические
    фасады `DashSpecParser.Compile`, `CatalogReader`, `HostModuleParser` и `RuntimeModuleParser` —
    это связывало хост с конкретным текстовым представлением `.ds` и мешало как подмене
    фронтенда компиляции (например, на загрузчик предкомпилированных пакетов), так и чистому
    разделению микроядра и языковых плагинов
    (`language/construct/pluggable-compiler-microkernel-and-value-types`).
  when: >-
    Применяется к порту компиляции и чтения модулей спецификации.
  where:
    include:
      - src/DashSpec.Compiler.Contract/**
      - src/DashSpec.Composition/Plugins/Builtins/DashSpecLanguageBuiltinPlugin.cs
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
    `Document.DashboardParser`, `Document.DocumentProjector`, `Document.SectionParser`,
    `Catalog.CatalogParser`; при решении список назывался `DashSpecParser`, `CatalogReader`,
    `HostModuleParser`, `RuntimeModuleParser` — двух последних в коде нет).
  trade_off: >-
    Хост работает с текстом `.ds` исключительно через `IReportCompiler` (выигрыш — прямая дорога
    для загрузки предкомпилированных пакетов отчётов,
    `compiler/compiler/precompiled-report-bundles`).

alternatives: []

invariants:
  - id: language-plugin.host-only-through-ireportcompiler
    rule: >-
      `DashSpec.Host` не обращается напрямую к фасадам `DashSpec.Execution.Parsing.DashSpecParser`,
      `DashSpec.Execution.Parsing.CatalogReader` и к точкам разбора `DashSpec.Modeling.Parse` из
      списка теста `Host_must_not_parse_or_compile_dashspec` (при решении — `DashSpecParser`,
      `CatalogReader`, `HostModuleParser`, `RuntimeModuleParser`) — только через `IReportCompiler`.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: quality/architecture-tests/build-guards
    kind: complements
  - target: quality/architecture-tests/surfaces-read-ir-must-not-parse
    kind: complements
  - target: language/construct/pluggable-compiler-microkernel-and-value-types
    kind: complements
  - target: compiler/stdlib/presentation-presets
    kind: complements
  - target: compiler/compiler/precompiled-report-bundles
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

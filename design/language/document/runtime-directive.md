---
type: ADR
schema_version: 2
title: "`@runtime` — manifest вне DSL"
description: >-
  Runtime manifest (connectors, plugins) вынесен из языка отчёта: спека ссылается на TOML-файл
  блоком `runtime { manifest = … }`, а содержимое manifest — только инфраструктура, не DSL.
status: accepted
implementation: >-
  Поверхностей `@runtime "…"` и `@config "…"` в языке нет (удалены решением
  `language/document/authoring-layers`). Блок `runtime` читает `DocumentProjector.readRuntimeManifest`
  (он же `DashboardParser.readRuntimePath`): ключ `manifest` — путь к файлу манифеста; без `manifest`
  runtime берётся из `import runtime from <Namespace>` в заголовке модуля. Факт прочтения хранит
  `TokenReader.ConsumedRuntimePath`; `DashboardParser.readConfigPath` остался как устаревший алиас.
  Порт компилятора `IReportCompiler.ReadRuntimePath` отдаёт путь наружу. Манифест — TOML-файл или
  модуль `module runtime <id>` в `.ds` (`DashSpecTomlLoader.LoadFile`, data/connectors/as-plugins).
  Bootstrap Host: `dash-spec.toml` держит `[host] dashhost` — модуль хоста (или переменная
  `DASHSPEC_HOST`); ключей `[dashboard] spec_path` и `DASHSPEC_SPEC_PATH` в коде нет
  (`host/host-shell/dashhost-module`). Класса `DashSpecBootstrap` в репозитории нет. Директивы
  `@diagramlibrary` в парсере и сэмплах нет; `diagramlibrary` — ключ блока `configuration`
  (`DashboardParser.readDiagramLibraryPath`). Тесты: tests/DashSpec.Core.Tests/DirectiveParserTests.cs
  (`ReadRuntimePath_returns_relative_toml_path`), tests/DashSpec.Modeling.Parse.Tests/ModuleHeaderParserTests.fs.
language: ru-RU
tags: [dashspec, adr, document]

dod:
  domain: language
  object: document
  decision: runtime-directive

boundaries:
  why: >-
    Преамбула `.dashspec` смешивала язык отчёта (dashboard, cards, `include diagram`) и
    deployment (connection string, plugin DLL). Директива `@config` звучала как часть DSL, хотя
    это runtime manifest в TOML. Авторинг в духе PlantUML — `.dashspec` плюс файловые include,
    без TOML-пресетов; для Host остаётся один внешний файл: connectors и plugins.
  when: >-
    Применяется к ссылке на runtime manifest в исходнике спеки. Host bootstrap отдельно:
    `dash-spec.toml` у Host — только `[host] dashhost` (или `DASHSPEC_HOST`), не
    смешивать с runtime-блоком продукта. Не входит в решение (non-goals): замена TOML manifest на
    JSON/YAML/env-only (отдельный инкремент); hot reload `@runtime` / смена manifest без рестарта
    Host.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
      - src/DashSpec.Modeling.Parse/Document/DashboardParser.fs
      - src/DashSpec.Modeling.Parse/Lexing/TokenReader.fs
      - src/DashSpec.Compiler.Contract/IReportCompiler.cs
      - tests/DashSpec.Core.Tests/DirectiveParserTests.cs
      - tests/DashSpec.Modeling.Parse.Tests/ModuleHeaderParserTests.fs
    exclude: []

decision:
  what: >-
    Runtime manifest вынесен из DSL: поверхности `@runtime "…"` и `@config "…"` удалены, в спеке
    остаётся блок `runtime { manifest = "demo.toml" }`, где `manifest` — путь к файлу манифеста
    (TOML или модуль `module runtime <id>`) относительно файла спеки; без `manifest` runtime
    берётся из `import runtime from <Namespace>`. Содержимое manifest — не DashSpec DSL, а только инфраструктура:
    `[providers.*]`, `[plugins]`, `[[plugins.load]]`. Секреты — локальные файлы подмеса
    (`dash-spec.local.toml`, `<имя>.local.ds`); переменные окружения `Connectors__*` код репозитория
    не читает. Host bootstrap без изменений по смыслу: Tomlyn в Host — только
    bootstrap и runtime manifest; TOML-путь `SpecLibrary` — устаревший путь для старых спек.
    Сэмплы — без `@diagramlibrary`: папки `diagrams/`, `flows/`, `layouts/`, `palettes/`,
    `tooltips/`; данные карточки — `data flow` и `bind`.
  trade_off: >-
    Спека остаётся не самодостаточной: подключение к базе и плагины живут в одном внешнем
    TOML-файле, а не в языке. Для старых спек TOML-путь `SpecLibrary` сохранён как устаревший.

alternatives: []

invariants:
  - id: runtime-directive.manifest-required
    rule: >-
      В `runtime { }` ключ `manifest` — путь к файлу манифеста относительно файла спеки; без
      `manifest` runtime берётся из `import runtime from <Namespace>`.
    enforcement: manual
  - id: runtime-directive.manifest-is-not-dsl
    rule: >-
      Содержимое manifest — не DashSpec DSL, только инфраструктура (`[providers.*]`, `[plugins]`,
      `[[plugins.load]]`); секреты — в локальных файлах подмеса (`dash-spec.local.toml`,
      `<имя>.local.ds`).
    enforcement: manual
  - id: runtime-directive.host-bootstrap-separate
    rule: >-
      `dash-spec.toml` Host хранит только `[host] dashhost` — модуль хоста (или `DASHSPEC_HOST`) — и
      не смешивается с runtime-блоком продукта (`host/host-shell/dashhost-module`).
    enforcement: manual
  - id: runtime-directive.at-forms-removed
    rule: >-
      Поверхности `@runtime "…"` и `@config "…"` удалены из языка; остаётся блок
      `runtime { manifest = … }`.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/document/file-includes-and-stdlib
    kind: complements
  - target: language/document/authoring-layers
    kind: complements
  - target: host/host-shell/dashhost-module
    kind: complements
  - target: data/connectors/as-plugins
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
        member: readRuntimeManifest
      role: enforces
      invariants:
        - runtime-directive.manifest-required
        - runtime-directive.at-forms-removed
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DashboardParser.fs
        member: readRuntimePath
      role: enforces
      invariants: [runtime-directive.manifest-required]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DashboardParser.fs
        member: readConfigPath
      role: exception
      invariants: [runtime-directive.at-forms-removed]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Lexing/TokenReader.fs
        member: ConsumedRuntimePath
      role: enforces
      invariants: [runtime-directive.manifest-required]
    - anchor:
        family: code
        file: src/DashSpec.Compiler.Contract/IReportCompiler.cs
        member: ReadRuntimePath
      role: subject
      invariants: [runtime-directive.manifest-required]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DirectiveParserTests.cs
        member: ReadRuntimePath_returns_relative_toml_path
      role: enforces
      invariants: [runtime-directive.manifest-required]
---

## Форма

```text
runtime {
  manifest = "demo.toml"
}
```

В сэмплах runtime — юнит `module runtime demo_runtime` (samples/demo/demo-runtime.ds), подключаемый
через `runtimes` в импорте отчёта (samples/demo/demo-soak.ds).

| Ключ | Назначение |
|------|------------|
| `manifest` | в `runtime { }` — путь к файлу манифеста относительно файла спеки (TOML или модуль `module runtime <id>`): `[providers.*]`, `[plugins]`, `[[plugins.load]]`; без `manifest` — `import runtime from <Namespace>` |

Секреты: локальные файлы подмеса (`dash-spec.local.toml`; для модуля runtime в `.ds` — `<имя>.local.ds`
рядом с ним).

## Что ушло

- Поверхности `@runtime "…"` и `@config "…"` удалены — `language/document/authoring-layers`.
- В сэмпле `samples/demo/` нет `@diagramlibrary`: `diagrams/`, `flows/`, `layouts/`, `palettes/`,
  `tooltips/`, данные карточки — `data flow` и `bind` (`language/document/file-includes-and-stdlib`;
  сейчас — `data/dataflow/report-page-data-flow`). `diagramlibrary` — ключ блока `configuration`
  (`DashboardParser.readDiagramLibraryPath`).

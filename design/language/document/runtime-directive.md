---
type: ADR
schema_version: 2
title: "`@runtime` — manifest вне DSL"
description: >-
  Runtime manifest (connectors, plugins) вынесен из языка отчёта: спека ссылается на TOML-файл
  блоком `runtime { manifest = … }`, а содержимое manifest — только инфраструктура, не DSL.
status: accepted
implementation: >-
  На момент переезда поверхности `@runtime "…"` и `@config "…"` в языке нет (они удалены
  решением `language/document/authoring-layers`): блок `runtime` читают
  `DocumentProjector.readRuntimeManifest` и `DashboardParser.readRuntimePath`, факт прочтения
  хранит `TokenReader.ConsumedRuntimePath`; `DashboardParser.readConfigPath` остался как
  устаревший алиас. Порт компилятора `IReportCompiler.ReadRuntimePath` отдаёт путь наружу.
  Класса `DashSpecBootstrap` в репозитории нет. Директива `@diagramlibrary` в парсере и сэмплах
  не найдена. Тесты: `tests/DashSpec.Core.Tests/DirectiveParserTests.cs`
  (`ReadRuntimePath_returns_relative_toml_path`), `ModuleHeaderParserTests.fs`.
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
    `dash-spec.toml` у Host — только `[dashboard] spec_path` (или `DASHSPEC_SPEC_PATH`), не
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
    остаётся блок `runtime { manifest = "demo.toml" }`, где `manifest` обязателен — путь к TOML
    относительно файла спеки. Содержимое manifest — не DashSpec DSL, а только инфраструктура:
    `[providers.*]`, `[plugins]`, `[[plugins.load]]`. Секреты — `*.local.toml` и переменные
    окружения `Connectors__*`. Host bootstrap без изменений по смыслу: Tomlyn в Host — только
    bootstrap и runtime manifest; TOML-путь `SpecLibrary` — устаревший путь для старых спек.
    Сэмплы — без `@diagramlibrary`: папки `diagrams/`, `presentations/`, `palettes/` и явные
    `datasource` / `bind` на карточке.
  trade_off: >-
    Спека остаётся не самодостаточной: подключение к базе и плагины живут в одном внешнем
    TOML-файле, а не в языке. Для старых спек TOML-путь `SpecLibrary` сохранён как устаревший.

alternatives: []

invariants:
  - id: runtime-directive.manifest-required
    rule: >-
      В `runtime { }` ключ `manifest` обязателен — путь к TOML-файлу относительно файла спеки.
    enforcement: manual
  - id: runtime-directive.manifest-is-not-dsl
    rule: >-
      Содержимое manifest — не DashSpec DSL, только инфраструктура (`[providers.*]`, `[plugins]`,
      `[[plugins.load]]`); секреты — в `*.local.toml` и переменных окружения `Connectors__*`.
    enforcement: manual
  - id: runtime-directive.host-bootstrap-separate
    rule: >-
      `dash-spec.toml` Host хранит только `[dashboard] spec_path` (или `DASHSPEC_SPEC_PATH`) и не
      смешивается с runtime-блоком продукта.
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

| Ключ | Назначение |
|------|------------|
| `manifest` | **обязателен** в `runtime { }` — путь к TOML (относительно `.dashspec`): `[providers.*]`, `[plugins]`, `[[plugins.load]]` |

Секреты: `*.local.toml`, env `Connectors__*`.

## Что ушло

- Поверхности `@runtime "…"` и `@config "…"` удалены — `language/document/authoring-layers`.
- В сэмпле `samples/demo/` нет `@diagramlibrary`: `diagrams/`, `presentations/`, `palettes/`,
  явные `datasource` / `bind` на карточке — `language/document/file-includes-and-stdlib`.

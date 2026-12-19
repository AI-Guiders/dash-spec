---
type: ADR
schema_version: 2
title: "File includes and stdlib (PlantUML-style)"
description: >-
  Один DSL — несколько корней файлов: фрагменты подключаются директивой `!include`, а stdlib
  продукта — угловыми скобками, как в PlantUML.
status: superseded
implementation: >-
  Решение было реализовано, затем его механизм удалён 2026-10-15 в пользу `namespace` / `import`
  (`language/document/import-namespaces`): в дереве нет `SpecIncludeResolver`, `IncludeExpander` и
  `.dashinclude`; директива `!include` встречается только в тестах и в
  `DashSpecGraphRenderService.cs`. Stdlib теперь встроена в `DashSpec.Execution.Core` как embedded-ресурсы
  (`src/DashSpec.Execution.Core/stdlib/`, пространство имён `DashSpec.Std`) и не копируется в
  выходной каталог. Имя `DashIncludeParser` (из последствий оригинала) в дереве отсутствует. В
  истории файла (до перевода в YAML-шапку) статус был записан как «Accepted · v0.5 · superseded»
  со ссылкой на `language/document/import-namespaces` и `language/syntax/single-unit-file-type`;
  шапка исходника содержит только `Accepted`, поэтому статус перенесён как `accepted`, а вопрос о
  переводе в `superseded` вынесен в отчёт о переезде.
language: ru-RU
tags: [dashspec, adr, document]

dod:
  domain: language
  object: document
  decision: file-includes-and-stdlib

boundaries:
  why: >-
    `@diagramlibrary` TOML + `use <card-preset>` улучшает DRY, но ломает authoring: effective
    diagram/datasource не видны в `.dashspec`, ошибки «магические»
    (`host/dev-spec/resolve-and-dashboard-palette`). Образец — [PlantUML stdlib /
    preprocessing](https://plantuml.com/preprocessing): один язык, `!include file.puml`,
    `!include <stdlib/path>` — угловые скобки = встроенная библиотека.
  when: >-
    Применяется к разбиению спецификации на несколько файлов при сохранении одного DSL. Не входит
    (v0.5): `include_once` и zip `!import`. Follow-up: module envelope linking через `using` /
    `import` и замыкание по зависимостям вместо eager-glob реестра —
    `language/document/modules-using-import`.
  where:
    include:
      - src/DashSpec.Execution.Core/stdlib/**
      - src/DashSpec.Modeling.Parse/Catalog/CatalogParser.fs
      - src/DashSpec.Modeling.Parse/Document/UnitProjector.fs
      - src/DashSpec.Modeling.Parse/Layout/**
    exclude: []

decision:
  what: >-
    Один DSL — несколько корней файлов. `.dashspec` (корень `@dashboard` / `@tab`) держит `runtime`,
    `configuration`, `connect`, `report` (`language/document/authoring-layers`); остальные слои
    выносятся в файлы-фрагменты с корнем `@kind id`: `.dashinclude` (`@include` — реестр layout,
    toolbar, diagram file-level), `.dashdiagram` (`@diagram <id>`: `!include`, `<kind> { }`,
    необязательные `presentation { }` / `series { }` — без внутреннего `diagram`),
    `.dashpresentation`, `.dashtransform`, `.dashpalette` (свойства без обёртки `presentation { }`,
    `transform series { }`, `palette { }`), `.dashlayout`, `.dashcatalog`, `.dashsource`, `.dashflow`,
    `.dashtype`. Включение — директива `!include` в модуле `.dashspec`: путь к файлу-фрагменту
    (относительно каталога корневого `.dashspec`), один bundle или glob (правила —
    `language/document/authoring-layers`). Include во fragment-файлах: `"relative/path.dashdiagram"`
    — относительно каталога корневого `.dashspec`; `"<presentation/heatmap_tall>"` — stdlib
    продукта (угловые скобки как `<aws/...>` в PlantUML, не пользовательский путь). На карточке —
    `diagram <id>` (modular) или inline `diagram <kind> { … }` (monolith). Слои без изменений:
    diagram — `.dashdiagram`, на карточке `diagram <id>`; presentation / transform — `.dashdiagram`
    или stdlib через `!include`; datasource + bind — на карточке в `report { }`; palette —
    `configuration.palette` + `connect { use palette … }`. `@diagramlibrary`, `use <card-preset>`,
    card-level `include diagram` удалены. Stdlib — папка продукта с базовыми `presentation/*`, позже
    `diagram/*` рецептами; список отдаёт `GET /dev/stdlib` (follow-up) или документация. Dev watcher
    перезагружает при изменении `.dashspec`, `.dashinclude`, `.dashdiagram`, …; TOML из
    `runtime.manifest` — по необходимости.
  trade_off: ""

alternatives: []

invariants: []

supersedes: []
superseded_by:
  - language/document/import-namespaces
  - language/syntax/single-unit-file-type
depends_on: []
related:
  - target: presentation/card/transform-diagramlibrary
    kind: complements
  - target: plugins/viz/render-plugins
    kind: complements
  - target: host/dev-spec/resolve-and-dashboard-palette
    kind: complements
  - target: language/document/authoring-layers
    kind: complements
  - target: data/dataflow/data-plane
    kind: complements
  - target: data/types/dashflow-type-system
    kind: complements
  - target: language/document/modules-using-import
    kind: complements
  - target: language/document/import-namespaces
    kind: complements
  - target: language/syntax/single-unit-file-type
    kind: complements

code_correspondence:
  anchors: []
---

Механизм решения (`!include`, `.dashinclude`, stdlib в угловых скобках) в коде удалён; ниже —
справочник таким, как он записан в решении. Таблица корней файлов:

| Расширение | Корень | Содержимое |
|------------|--------|------------|
| `.dashspec` | `@dashboard` / `@tab` | `runtime`, `configuration`, `connect`, `report` — `language/document/authoring-layers` |
| `.dashinclude` | `@include` | `layout`, `toolbar`, `diagram` registry (file-level) |
| `.dashdiagram` | `@diagram <id>` | `!include`, `<kind> { }`, optional `presentation { }` / `series { }` — без inner `diagram` (`language/document/authoring-layers`) |
| `.dashpresentation` | `@presentation <id>` | properties inline — **без** `presentation { }` |
| `.dashtransform` | `@transform <id>` | properties inline — **без** `transform series { }` |
| `.dashpalette` | `@palette <id>` | `const` + mappings — **без** `palette { }` |
| `.dashlayout` | `@layout <id>` | board rows `[ Q W ]` |
| `.dashcatalog` | `@catalog <id>` | `default`, `entry …` — flat, без `catalog { }` |
| `.dashsource` | `@source <id>` | optional standalone source library entry — `data/dataflow/data-plane` |
| `.dashflow` | `@flow <id>` … `end flow` | sources, transformers, wires — `data/dataflow/data-plane` |
| `.dashtype` | `@types` / `type` roots | UDT (primitives + aggregates) — `data/types/dashflow-type-system` |

## File-level `.dashinclude`

```text
@include stakeholder_shell

layout "layouts/stakeholder-grid.dashlayout"
diagram "diagrams/stakeholder-peak-apps-heatmap.dashdiagram"
```

В `.dashspec` module:

```text
!include "imports/stakeholder.dashinclude"
!include "diagrams/stakeholder/*.dashdiagram"
```

Glob — см. `language/document/authoring-layers` Layer 2: `*` в одном каталоге, sorted expand,
explicit only (не auto-discovery).

## Include во fragment-файлах (`.dashdiagram`)

| Ссылка | Резолв |
|--------|--------|
| `"relative/path.dashdiagram"` | относительно каталога корневого `.dashspec` |
| `"<presentation/heatmap_tall>"` | `DashSpec.Core/stdlib/presentation/heatmap_tall.dashpresentation` |

## Слои (без изменений решения `presentation/card/transform-diagramlibrary`)

| Слой | Где живёт |
|------|-----------|
| **diagram** | `.dashdiagram`; на card — `diagram <id>` |
| **presentation / transform** | `.dashdiagram` / stdlib via `!include` |
| **datasource + bind** | **card** в `report { }` |
| **palette** | `configuration.palette` + `connect { use palette … }` |

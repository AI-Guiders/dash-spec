---
type: ADR
schema_version: 2
title: "`.dashcatalog` and report catalog"
description: >-
  Host загружает `.dashcatalog` — белый список отчётов для зрителя: каждая `entry` указывает свой `.dashspec`,
  а каталог — верхний уровень над табами.
status: accepted
implementation: >-
  Реализовано: парсер `CatalogParser` (`CatalogDocument`, `CatalogEntryDefinition`,
  `CatalogGroupDefinition`), Host — `HostBootstrapService.LoadCatalog`, сессия
  `DashboardSessionService.LoadCatalogEntryAsync`, пикер `DashboardCatalogPicker`; `spec_path` в коде не
  найден. Поправка о группах записана как предложенная; в коде есть `CatalogDocument.Groups`. На момент
  переезда код шире текста решения: entry принимает ячейку `dashboard` (или `dashspec`), title берётся из
  `title` / `label`, у entry есть `section`, `page` и initial tab, есть табличная форма каталога и `default`
  свойством (по `CatalogParserTests`). Watcher `.dashcatalog` в коде не найден. По записи решения в demo —
  `catalogs/demo.dashcatalog` (flat `@catalog id` + entries); здесь не проверялось.
language: ru-RU
tags: [dashspec, adr, host]

dod:
  domain: host
  object: catalog
  decision: dashcatalog

boundaries:
  why: >-
    Host загружает `.dashcatalog` — whitelist отчётов для зрителя: автор добавляет `.dashspec` и entry в git.
    Табы внутри одного отчёта — его подразделы; catalog — верхний уровень (разные entry → разные
    `.dashspec`).
  when: >-
    Применяется к Host с каталогом отчётов. Не входит в решение: TOML `[[dashboard.catalog]]` (ops override —
    follow-up), права на entry per-user, вложенные catalog.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Catalog/CatalogParser.fs
      - src/DashSpec.Execution.Core/Parsing/CatalogBootstrap.cs
      - src/DashSpec.Host/Services/HostBootstrapService.cs
      - src/DashSpec.Surface.Blazor/Services/DashboardSessionService.cs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardCatalogPicker.razor
      - tests/DashSpec.Core.Tests/CatalogParserTests.cs
    exclude: []

decision:
  what: >-
    Файл `.dashcatalog`: корень `@catalog <id>` без outer `{ }` и внутреннего `catalog { }`; опционально
    `default = <entry_id>` (иначе первая `entry`); `entry <id> as "Title"` с `dashspec "path"` относительно
    каталога catalog; target — `@dashboard` или standalone `@tab`-модуль. Путь к каталогу Host берёт только
    из `.dashhost` (`catalog "…"`); `spec_path` удалён. Catalog — whitelist: только перечисленные пути,
    upload в prod не даёт новых entry. Если catalog загружен и entries > 1 — dropdown «Отчёт» в header;
    переключение перезагружает выбранный `.dashspec` (тот же `runtime.manifest`, если совпадает). Поправка:
    в том же файле допускаются `group <id> { title = "…"; entry { … } }` — секции picker; ungrouped entries
    остаются как раньше.
  trade_off: ""

alternatives: []

invariants:
  - id: catalog.catalog-path-only-from-dashhost
    rule: >-
      Путь к каталогу Host берёт только из `.dashhost`; `spec_path` не используется.
    enforcement: manual
  - id: catalog.catalog-is-whitelist
    rule: >-
      Catalog — whitelist: загружаются только перечисленные пути; upload в prod не даёт новых entry.
    enforcement: manual
  - id: catalog.flat-root-without-braces
    rule: >-
      `@catalog <id>` — корень файла, без outer `{ }` и внутреннего `catalog { }`.
    enforcement: manual
  - id: catalog.default-entry
    rule: >-
      `default = <entry_id>` опционален; без него берётся первая `entry`.
    enforcement: test
  - id: catalog.entry-path-relative-to-catalog
    rule: >-
      `dashspec "path"` в entry — относительно каталога catalog.
    enforcement: manual
  - id: catalog.picker-only-with-multiple-entries
    rule: >-
      Dropdown «Отчёт» показывается, если catalog загружен и entries > 1; переключение перезагружает
      выбранный `.dashspec`.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/document/tab-modules
    kind: complements
  - target: language/document/file-includes-and-stdlib
    kind: complements
  - target: language/document/runtime-directive
    kind: complements
  - target: language/document/authoring-layers
    kind: complements
  - target: host/host-shell/dashhost-module
    kind: complements
  - target: language/report/scale-pages-gates-and-suites
    kind: complements
  - target: language/card/display-vocabulary-no-as
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Catalog/CatalogParser.fs
        member: CatalogParser.parse
      role: enforces
      invariants:
        - catalog.flat-root-without-braces
        - catalog.default-entry
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Catalog/CatalogParser.fs
        member: CatalogDocument
      role: subject
      invariants: [catalog.catalog-is-whitelist]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/HostBootstrapService.cs
        member: HostBootstrapService.LoadCatalog
      role: enforces
      invariants: [catalog.catalog-path-only-from-dashhost]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/DashboardSessionService.cs
        member: LoadCatalogEntryAsync
      role: enforces
      invariants: [catalog.picker-only-with-multiple-entries]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardCatalogPicker.razor
        member: DashboardCatalogPicker
      role: subject
      invariants: [catalog.picker-only-with-multiple-entries]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CatalogParserTests.cs
        member: Parse_catalog_with_default_and_entries
      role: enforces
      invariants: [catalog.default-entry]
---

## Файл `.dashcatalog`

```text
@catalog demo

default = soak

entry soak as "Demo — Dev Soak"
  dashspec "demo-soak.dashspec"

entry stakeholder as "Сводка"
  dashspec "demo-stakeholder.dashspec"
```

| Элемент | Правило |
|---------|---------|
| `@catalog <id>` | корень файла; **без** outer `{ }` и inner `catalog { }` (`language/document/authoring-layers`) |
| `default = <entry_id>` | опционально; иначе первая `entry` |
| `entry <id> as "Title"` | `dashspec "path"` — относительно каталога catalog |
| target | `@dashboard` или standalone `@tab` module |

Title entry (`title = "…"` в блоке entry) — display в catalog picker; для `@tab` target может дублировать или
заменять optional title на `report` (`language/document/authoring-layers`). Display vocabulary —
`language/card/display-vocabulary-no-as` (`title` / `label`, без `as`).

### Поправка: группы

Optional **`group <id> { title = "…"; entry { … } }`** в том же `.dashcatalog` — секции picker UI. Entry:
`entry <id> { title = "…"; dashspec = "…" }` (см. `language/report/scale-pages-gates-and-suites` и
`language/card/display-vocabulary-no-as`). Ungrouped entries — backward compat.

## Host bootstrap

```toml
[host]
dashhost = "dashspec/product.dashhost"
```

```text
# product.dashhost
catalog "catalogs/demo.dashcatalog"
```

Catalog path — только из `.dashhost` (`host/host-shell/dashhost-module`).

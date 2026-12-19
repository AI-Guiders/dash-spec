---
type: ADR
schema_version: 2
title: "`.dashcatalog` and report catalog"
description: >-
  Host загружает `.dashcatalog` — белый список отчётов для зрителя: каждая `entry` указывает свой `.dashspec`,
  а каталог — верхний уровень над табами.
status: accepted
implementation: >-
  Реализовано. Каталог — unit `module catalog <id>` (демо — `samples/demo/demo-catalog.ds`): парсер
  `CatalogParser` (`src/DashSpec.Modeling.Parse/Catalog/CatalogParser.fs`); entry записывается плоской
  строкой, блоком или строкой таблицы, группы (`group`) — секции пикера. Тесты — `CatalogParserTests` и
  `Parse_catalog_group_assigns_group_id` (`tests/DashSpec.Core.Tests/ReportPagesAndCatalogTests.cs`).
  Ссылку отчёта в entry разрешает `CatalogReader.ResolveEntrySpecPath`. Каталог Host берёт из модуля
  хоста (`HostBootstrapService.ApplyHostShell`), `[dashboard] catalog_path` в TOML отклоняется
  (`HostBootstrapTomlGuard.RejectLegacyToml`); `spec_path` в коде нет. Отдельного watcher'а файла
  каталога нет: каталог заменяет синхронизация git (`host/git-catalog/source`), в Development файлы
  смотрит `DevSpecFileWatcherService`. Примеры в теле — в синтаксисе на момент решения; действующая
  форма — `language/syntax/single-unit-file-type`.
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
      - src/DashSpec.Execution.Core/Parsing/CatalogReader.cs
      - src/DashSpec.Host/Services/HostBootstrapService.cs
      - src/DashSpec.Host/Configuration/HostBootstrapTomlGuard.cs
      - src/DashSpec.Surface.Blazor/Services/DashboardSessionService.cs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardCatalogPicker.razor
      - tests/DashSpec.Core.Tests/CatalogParserTests.cs
      - tests/DashSpec.Core.Tests/ReportPagesAndCatalogTests.cs
    exclude: []

decision:
  what: >-
    Модуль каталога — unit `module catalog <id>` в `.ds`-файле (`language/syntax/single-unit-file-type`):
    без outer `{ }` и внутреннего `catalog { }`; опционально `default = <entry_id>` (иначе первая
    `entry`); `entry <id> as "Title"` с `dashspec "…"` — ссылкой на модуль отчёта, которая разрешается
    относительно каталога и его родителя; target — модуль `dashboard` или standalone-модуль вкладки.
    Entry записывается плоской строкой, блоком или строкой таблицы: title — `title` (или `label`), путь —
    `dashboard` (или `dashspec`); необязательные `section` и `page` задают начальную вкладку и страницу.
    Путь к каталогу Host берёт только из модуля хоста (`host/host-shell/dashhost-module`);
    `[dashboard] catalog_path` и `spec_path` не используются. Catalog — whitelist: только перечисленные
    ссылки, upload в prod не даёт новых entry. Если catalog загружен и entries > 1 — dropdown «Отчёт» в
    shell (подпись — `catalog_label` модуля хоста); переключение перезагружает отчёт выбранной entry
    (тот же `runtime.manifest`, если совпадает). В том же файле допускаются
    `group <id> { title = "…"; entry { … } }` — секции picker
    (`language/report/scale-pages-gates-and-suites`); ungrouped entries остаются как раньше, вложенные
    группы отклоняются.
  trade_off: ""

alternatives: []

invariants:
  - id: catalog.catalog-path-only-from-dashhost
    rule: >-
      Путь к каталогу Host берёт только из модуля хоста; `[dashboard] catalog_path` и `spec_path` не
      используются.
    enforcement: manual
  - id: catalog.catalog-is-whitelist
    rule: >-
      Catalog — whitelist: загружаются только перечисленные ссылки; upload в prod не даёт новых entry.
    enforcement: manual
  - id: catalog.flat-root-without-braces
    rule: >-
      Каталог — unit с корнем `module catalog <id>`, без outer `{ }` и внутреннего `catalog { }`
      (`language/syntax/single-unit-file-type`).
    enforcement: manual
  - id: catalog.default-entry
    rule: >-
      `default = <entry_id>` (или плоское `default <entry_id>`) опционален и допускается только в корне
      модуля; без него берётся первая `entry`; entry с таким id должна существовать.
    enforcement: test
  - id: catalog.entry-path-relative-to-catalog
    rule: >-
      Ссылка отчёта в entry (`dashboard` / `dashspec`) разрешается относительно каталога и его родителя —
      по индексу модулей (`dashboard` или `section`), затем как путь к файлу.
    enforcement: manual
  - id: catalog.picker-only-with-multiple-entries
    rule: >-
      Dropdown «Отчёт» показывается, если catalog загружен и entries > 1 (группы — `optgroup`);
      переключение перезагружает отчёт выбранной entry.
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
  - target: language/syntax/single-unit-file-type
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
        file: src/DashSpec.Execution.Core/Parsing/CatalogReader.cs
        member: CatalogReader.ResolveEntrySpecPath
      role: enforces
      invariants: [catalog.entry-path-relative-to-catalog]
    - anchor:
        family: code
        file: src/DashSpec.Host/Configuration/HostBootstrapTomlGuard.cs
        member: HostBootstrapTomlGuard.RejectLegacyToml
      role: enforces
      invariants: [catalog.catalog-path-only-from-dashhost]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/HostBootstrapService.cs
        member: HostBootstrapService.ApplyHostShell
      role: enforces
      invariants: [catalog.catalog-path-only-from-dashhost]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/HostBootstrapService.cs
        member: HostBootstrapService.LoadCatalog
      role: subject
      invariants: [catalog.catalog-path-only-from-dashhost]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardCatalogPicker.razor
        member: DashboardCatalogPicker
      role: enforces
      invariants: [catalog.picker-only-with-multiple-entries]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/DashboardSessionService.cs
        member: LoadCatalogEntryAsync
      role: enforces
      invariants: [catalog.picker-only-with-multiple-entries]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CatalogParserTests.cs
        member: Parse_catalog_with_default_and_entries
      role: enforces
      invariants: [catalog.default-entry]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CatalogParserTests.cs
        member: Parse_inline_entry_line
      role: enforces
      invariants: [catalog.default-entry]
---

## Файл `.dashcatalog`

Примеры ниже — в синтаксисе на момент решения; действующая форма — см. `language/syntax/single-unit-file-type`.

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
| `module catalog <id>` | корень файла; **без** outer `{ }` и inner `catalog { }` (`language/document/authoring-layers`) |
| `default = <entry_id>` | опционально; иначе первая `entry` |
| `entry <id> as "Title"` | `dashspec "…"` — ссылка на модуль отчёта; разрешается относительно каталога и его родителя |
| target | модуль `dashboard` или standalone-модуль вкладки |

Title entry (`title = "…"` в блоке entry) — display в catalog picker; для target-модуля вкладки может
дублировать или заменять optional title на `report` (`language/document/authoring-layers`). Display
vocabulary — `language/card/display-vocabulary-no-as` (`title` / `label`, без `as`).

### Поправка: группы

Optional **`group <id> { title = "…"; entry { … } }`** в том же `.dashcatalog` — секции picker UI. Entry:
`entry <id> { title = "…"; dashspec = "…" }` (см. `language/report/scale-pages-gates-and-suites` и
`language/card/display-vocabulary-no-as`). Ungrouped entries — backward compat.

Внедрено: `group` разбирает `CatalogParser` (тесты `Parse_catalog_group_assigns_group_id`,
`Parse_tabular_catalog_with_groups_and_default_property`), пикер рисует группы как `optgroup`
(`DashboardCatalogPicker`); вложенная группа и повторный id группы — ошибка разбора.

## Host bootstrap

Сейчас — модуль хоста: `[host] dashhost` указывает на `module host <id>` в `.ds`, каталог в нём задаётся
свойством `catalog = <id>` (или строкой `catalog "<путь>"`); см. `host/host-shell/dashhost-module`.

```toml
[host]
dashhost = "dashspec/product.dashhost"
```

```text
# product.dashhost
catalog "catalogs/demo.dashcatalog"
```

Catalog path — только из модуля хоста (`host/host-shell/dashhost-module`).

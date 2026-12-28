---
type: ADR
schema_version: 2
title: "Document grammar — blocks, `.dashinclude`, `report`"
description: >-
  Один канонический скелет модуля из keyword-блоков в `{ }` (`runtime`, `configuration`, includes,
  `connect`, `report`) вместо смешанных в одном файле manifest, includes, wiring и report DSL.
status: accepted
implementation: >-
  Блочный скелет модуля и тело `report` реализованы: корень — `module <kind> <id>` с заголовком
  (`namespace`, `import`), секции `runtime { }`, `configuration { }`, `connect { }`, `report` (у
  вкладки — `standalone`, `filters`, `card`). Разбор ведут `UnitProjector`, `DocumentProjector` (общий
  диспетчер блоков), `DashboardParser`, `SectionParser`, `ReportBodyParser`; `DashboardComposer` занят
  merge модулей вкладок (`DashboardComposer.parse`, `mergeSectionModules`). Целевая структура из текста
  (`DocumentSectionsParser`, `BlockParsers/`, `FragmentParsers/`, `DashboardComposer` как чистый
  composer) под такими именами не возникла. Слоя include нет: `!include`, glob и `.dashinclude`
  удалены 2026-10-15 (`language/document/import-namespaces`); `@`-корни (`@dashboard`, `@tab`,
  `@diagram`, `@layout`, `@palette`) в `DashSpec.Modeling.Parse` не найдены; единичные упоминания
  легаси-расширений (`.dashspec`, `.dashdiagram`, `.dashlayout`, `.dashinclude`) остались в
  `DashSpecLexer.fs`, `TokenReader.fs`, `LayoutTypes.fs`, `DateDefaultRange.fs`, `HostPathResolver.cs`,
  `DevSpecFileWatcherService.cs`, `DashSpecHostApplicationBuilderExtensions.cs`,
  `CardClickRefreshPlanner.cs`, `Spec.razor`, `Help.razor`, `dashspec-studio.js`; `IncludeExpander` и
  `SectionModuleParser` в дереве отсутствуют.
  Открытые follow-up из текста без отдельного решения: polish drill-down у `on click`;
  `dashspec lint` / extract helper. По тексту решение breaking для 0.x, шаблоны — канон.
language: ru-RU
tags: [dashspec, adr, document]

dod:
  domain: language
  object: document
  decision: authoring-layers

boundaries:
  why: >-
    В одном `.dashspec` смешаны manifest, includes, wiring и report DSL без синтаксической границы.
    Flat `@runtime`, `include`, `connector`, голые `card` — снимаем; один канонический скелет
    блоков.
  when: >-
    Применяется к модулю (tab module, root dashboard) и его телу — named-блокам в `{ }`.
    Разбиение по файлам опционально (профили monolith / hybrid / modular); блочный DSL обязателен.
    `@start` / `@end` не вводятся. Multi-root file не появился: один файл — один юнит
    `module <kind> <id>` (`language/syntax/single-unit-file-type`).
  where:
    include:
      - src/DashSpec.Modeling.Parse/Document/**
      - src/DashSpec.Modeling.Parse/Catalog/CatalogParser.fs
      - src/DashSpec.Modeling.Parse/Card/CardParser.fs
      - src/DashSpec.Modeling.Parse/Layout/**
      - tests/DashSpec.Core.Tests/DocumentModuleParserTests.cs
    exclude: []

decision:
  what: >-
    Модульный корень — `module <kind> <id>` (в тексте решения — `@kind id { }`; замена —
    `language/syntax/single-unit-file-type`); `@start` / `@end` не вводим: содержимое модуля —
    keyword-блоки. Скелет модуля — `module <kind> <id>`, заголовок (`namespace`, `import`), затем
    `runtime { … } configuration { … } connect { … } report { … }`, порядок секций strict — иначе
    parse error. `title` — необязательная строка только на `report "Title" { }` (root
    dashboard / standalone tab entry); иначе title из `entry … as "Title"` каталога
    (`host/catalog/dashcatalog`). Layer 0 — `runtime` (manifest) и `configuration` (например,
    `sqldialect`, `palette`); секреты и connection strings — только в TOML из `manifest`
    (`language/document/runtime-directive`). Layer 2 — includes (слой удалён: `!include`, glob и
    `.dashinclude` больше не существуют — `language/document/import-namespaces`; ниже — как было в
    решении): `.dashinclude`-бандл (explicit
    bundle из layout и именованных диаграмм) и glob в `!include` (база путей — каталог корневого
    `.dashspec`; `*` — один уровень; порядок expand — lexicographic по full path; пустой glob →
    warning в lint, missing diagram на card → error при resolve; duplicate `@diagram` id после
    expand → error; glob всегда явный, auto-discovery без директивы не делается; `!include`
    повторяем, порядок строк = порядок merge registry; explicit и glob комбинируются). Layer 3 —
    `connect` (`use palette …`, `flow …`, `layout grid { … }`); `use provider` — не в `connect`,
    только на `source` в юните потока `module flow <id>` — или `provider = …` на уровне потока
    (`data/dataflow/data-plane`); ключа `datasource` на card больше нет. Layer 4 — `report { }`: у
    root `module dashboard` фильтры, toolbar и `section <id> as "…"` пишутся напрямую (без
    `standalone` / `filters`); в tab module —
    `standalone { }` (filters + toolbar модуля; при embed игнорируется), `filters { }` (добавляется
    к filter set; при embed merge в parent) и `card` (merge); inner `tab id as "…" { filter … }`
    внутри tab module удалён. На карточке — либо `diagram <id>`, либо inline `diagram <kind> { … }`,
    не оба; parse → один IR. В файле диаграммы (юнит `module diagram <id>`) корень уже задаёт тип и registry
    id, поэтому тело — без второго `diagram` (канон как у `@layout`); один `ParseKindBlock(kind)`
    вызывается после keyword `diagram` на card и напрямую как top-level statement в теле
    `@diagram`-файла; `@diagram id { diagram heatmap { } }` удалён. Уникальность `@diagram` id —
    scope один resolved dashboard: duplicate → error, last-wins запрещён; inline diagram на card без
    `@diagram` id коллизий не даёт. Authoring profiles (на момент решения; сейчас один файл — один
    юнит, сборка — `import`) — monolith (прототип, 1–3 card, один файл),
    hybrid (spec + `diagrams/<tab>/*`, `diagram <id>` + glob) и modular (+ `.dashinclude`, reuse
    диаграмм между tab) — способы упаковки по файлам одного блочного DSL, parser → один IR;
    extract monolith → hybrid = вынести inline diagram в файл, на card `diagram <id>`, в module одна
    строка glob вместо N строк registry; `runtime.toml` с секретами — всегда отдельно, в обоих
    профилях. Fragment-файлы (`.dashdiagram`, `.dashlayout`, `.dashpresentation`, `.dashpalette`,
    `.dashtransform`, `.dashcatalog`) имеют корень `@kind id` без внешних `{ }`; правило: inner
    keyword = имя файла/корня → дубль, убираем; inner keyword = слот card/diagram-module →
    оставляем. Тело `@diagram` — mini-card без datasource/bind, слоты как на card. Парсер: файл —
    контейнер одного корня, тело — набор named-блоков; парсер не различает уровень файла и уровень
    блока — один block dispatcher; новый
    слой = новый keyword-блок + handler, не новый режим файла и не flat-directive ветка; `!include` /
    glob — preprocess тем же `ParseDocument`; monolith ↔ modular — один IR; legacy упрощается
    удалением.
  trade_off: >-
    За: один визуальный скелет; слои manifest / connect / report читаются без ADR; dual
    standalone/embed tab module явно через `standalone` vs `filters`; тот же `{ }` паттерн, что у
    `runtime`, `connect`, `catalog`. Риски: больше вложенности; strict order секций; modular —
    много файлов без convention.

alternatives: []

invariants:
  - id: document.module-skeleton-strict-order
    rule: >-
      Порядок секций модуля strict (заголовок `namespace` / `import`, `runtime`, `configuration`,
      `connect`, `report`); иное — parse error.
    enforcement: manual
  - id: document.at-only-file-root
    rule: >-
      `@start` / `@end` не вводятся; корень файла — заголовок `module <kind> <id>`, `@`-корней в языке
      нет (`language/syntax/single-unit-file-type`).
    enforcement: manual
  - id: document.title-on-report-only
    rule: >-
      `title` — необязательная строка только на `report "Title" { }` (сейчас — `title = "…"` внутри
      `report`); иначе title берётся из записи каталога (`title` или `entry … as "Title"`).
    enforcement: manual
  - id: document.secrets-only-in-manifest-toml
    rule: >-
      Секреты и connection strings — только в TOML из `manifest` (`runtime { manifest = … }`), не в
      DSL.
    enforcement: manual
  - id: document.provider-on-flow-source-only
    rule: >-
      `use provider` — не в `connect`, только на `source` в юните потока `module flow <id>` (или
      `provider = …` на уровне потока).
    enforcement: manual
  - id: document.tab-report-standalone-filters-card
    rule: >-
      Tab module не содержит inner `tab … { filter … }`: его тело — `report { standalone { }
      filters { } card … }`; `standalone` при embed игнорируется, `filters` и `card` merge в parent.
    enforcement: test
  - id: document.card-diagram-id-or-inline
    rule: >-
      На карточке — либо `diagram <id>`, либо inline `diagram <kind> { … }`, не оба; оба пути дают
      один IR.
    enforcement: manual
  - id: document.diagram-id-unique-no-last-wins
    rule: >-
      Duplicate `@diagram` id в одном resolved dashboard — error; last-wins запрещён.
    enforcement: manual
  - id: document.fragment-root-no-inner-duplicate
    rule: >-
      Inner keyword = имя файла/корня → убирается; inner keyword = слот card/diagram-module →
      остаётся.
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
  - target: host/catalog/dashcatalog
    kind: complements
  - target: data/dataflow/data-plane
    kind: complements
  - target: language/document/modules-using-import
    kind: complements
  - target: presentation/layout/single-declaration-and-layout-ids
    kind: complements
  - target: presentation/tooltip/inspect-tooltip-presentation-split
    kind: complements
  - target: presentation/card-click/bounded-interactions
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
        member: DocumentProjector.parseDocument
      role: enforces
      invariants: [document.module-skeleton-strict-order]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportBodyParser.fs
        member: ReportBodyParser.tryParseStatement
      role: enforces
      invariants: [document.module-skeleton-strict-order]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
        member: DocumentProjector.parseStandaloneBlock
      role: enforces
      invariants: [document.tab-report-standalone-filters-card]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
        member: DocumentProjector.parseFiltersBlock
      role: enforces
      invariants: [document.tab-report-standalone-filters-card]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DashboardComposer.fs
        member: DashboardComposer.mergeSectionModules
      role: enforces
      invariants: [document.tab-report-standalone-filters-card]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
        member: DocumentProjector.parseConnectBlock
      role: subject
      invariants: [document.provider-on-flow-source-only]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
        member: DocumentProjector.readOptionalReportTitle
      role: enforces
      invariants: [document.title-on-report-only]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
        member: DocumentProjector.readRuntimeManifest
      role: enforces
      invariants: [document.secrets-only-in-manifest-toml]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Catalog/CatalogParser.fs
        member: CatalogEntryDefinition
      role: subject
      invariants: [document.title-on-report-only]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardParser.fs
        member: CardParser
      role: subject
      invariants: [document.card-diagram-id-or-inline]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/SectionParser.fs
        member: SectionParser.parse
      role: subject
      invariants: [document.at-only-file-root]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DocumentModuleParserTests.cs
        member: Parse_block_section_module_with_standalone_filters_and_diagram_ref
      role: enforces
      invariants: [document.tab-report-standalone-filters-card]
---

Ниже — текст на момент решения: корни `@kind id { }`, `!include`, `.dashinclude`, расширения `.dash*`.
Действующая форма: один файл — один юнит `module <kind> <id>`
(`language/syntax/single-unit-file-type`); сборка модулей — `namespace` / `import`
(`language/document/import-namespaces`); вкладки — `module section <id>`
(`language/document/tab-modules`); секции конверта — `runtime { }`, `configuration { }`,
`connect { }` (блока `wiring` больше нет); тело отчёта — `report … end report`. Проверенный образец —
`samples/demo/demo-soak.ds`.

## Модульный корень: `@kind id { }`

```text
@tab stakeholder {
  runtime { manifest = "demo-runtime.toml" }
  configuration { sqldialect = tsql palette = "palettes/demo-apps.dashpalette" }
  !include "imports/stakeholder.dashinclude"
  connect { use palette demo_apps }
  report { … }
}
```

| Конструкция | Уровень | Смысл |
|-------------|---------|--------|
| `@tab id { … }` | файл | tab module (`language/document/tab-modules`) |
| `@dashboard id { … }` | файл | root dashboard |
| `tab id as "…" dashspec "…"` | внутри `report` parent | ссылка на tab module |
| `tab id as "…" { cards { … } }` | внутри `report` parent | inline tab (card list) |

Inner `tab id as "…" { filter … }` **внутри tab module** — **удалён** → `standalone { }` + `filters { }`.

## Скелет module `{ }`

```text
@<moduleKind> <id> {
  runtime { … }
  configuration { … }
  !include "…/*.dashinclude"     # опционально, повторяемо
  connect { … }
  report ["Title"] { … }
}
```

## Layer 0: `runtime` / `configuration`

```text
runtime {
  manifest = "demo-runtime.toml"
}

configuration {
  sqldialect = tsql
  palette = "palettes/demo-apps.dashpalette"
}
```

## Layer 2: includes — `.dashinclude` и glob

Сейчас слой удалён: `!include`, glob и `.dashinclude` больше не существуют, модули собираются через
`namespace` / `import` (`language/document/import-namespaces`).

**Explicit bundle** (layout + named diagrams, порядок важен):

```text
@include stakeholder_shell

layout "layouts/stakeholder-grid.dashlayout"
diagram "diagrams/stakeholder-peak-apps-heatmap.dashdiagram"
```

**Glob в module** — без ручного registry на каждый файл:

```text
@tab stakeholder {
  ...
  !include "layouts/stakeholder-grid.dashlayout"
  !include "diagrams/stakeholder/*.dashdiagram"
  connect { ... }
  report { ... }
}
```

| `!include` аргумент | Резолв |
|---------------------|--------|
| `"imports/stakeholder.dashinclude"` | один bundle → строки `layout` / `diagram` |
| `"diagrams/stakeholder/*.dashdiagram"` | все `.dashdiagram` в каталоге |
| `"layouts/*.dashlayout"` | все layout-модули (редко; обычно один board на tab) |
| `"imports/*.dashinclude"` | несколько bundle, merge по sorted path |

Правила glob (v1):

- База путей — каталог **корневого** `.dashspec` (как у relative include в
  `language/document/file-includes-and-stdlib`).
- `*` — один уровень каталога (не recursive). `**` — follow-up при необходимости.
- Порядок expand — **lexicographic по full path** (детерминированный IR, воспроизводимые diff).
- Пустой glob → **warning** в lint; missing diagram на card → **error** при resolve.
- Duplicate `@diagram` id после expand → **error** (как без glob).
- Glob **явный** в `!include`; auto-discovery по всему репо без директивы — **не делаем**.

Можно **комбинировать**: explicit `.dashinclude` + glob diagrams; explicit layout + glob diagrams.
Hybrid profile часто: spec цельный, `!include "diagrams/<tab>/*.dashdiagram"`.

## Layer 3: `connect`

```text
connect {
  use palette demo_apps
  flow "flows/stakeholder.dashflow"
  layout grid { columns = 12 gap = 16 }
}
```

`use provider` — только на **`source`** в `.dashflow`: `<id>` или **`infer`** → `default_provider_id`
(`data/dataflow/data-plane`). Legacy card `datasource` — то же намерение: `datasource { infer … }`
(или `datasource infer view …`).

## Layer 4: `report { }`

### Root `@dashboard`

```text
@dashboard demo_soak {
  runtime { manifest = "demo-runtime.toml" }
  configuration { sqldialect = tsql palette = "palettes/demo-apps.dashpalette" }
  !include "imports/soak.dashinclude"
  connect { use palette demo_apps }

  report "Demo — Dev Soak" {
    filter date usage_date on usage_date as "Дата отчёта" default -7d..today
    toolbar chrome { layout = bar apply = auto }
    toolbar { usage_date user_name }

    tab stakeholder as "Сводка" dashspec "demo-stakeholder.dashspec"
  }
}
```

### Tab module `@tab`

```text
@tab stakeholder {
  runtime { manifest = "demo-runtime.toml" }
  configuration { sqldialect = tsql palette = "palettes/demo-apps.dashpalette" }
  !include "imports/stakeholder.dashinclude"
  connect { use palette demo_apps }

  report {
    standalone {
      filter date usage_date on usage_date as "Дата отчёта" default -7d..today
      toolbar chrome { layout = bar apply = auto }
      toolbar { usage_date user_name app_name }
    }

    filters {
      filter field period_grain on … as "Масштаб" ref G default day
      filter date period_start on period_start as "Период" ref P … grain_filter period_grain
    }

    card stakeholder_peak_apps as "№2 …" ref E {
      diagram demo_stakeholder_peak_apps_heatmap
      datasource view demo.v_daily_peak_concurrent_apps_per_user
      bind usage_date, user_name
    }
  }
}
```

| Блок в tab `report` | Standalone | Embed |
|---------------------|------------|-------|
| `standalone { }` | filters + toolbar модуля | ignore |
| `filters { }` | + к filter set | merge в parent |
| `card` | cards вкладки | merge |

Embed-minimal: `@tab id { report { filters { … } card … } }`.

### Card — diagram: inline или по id

**Modular** (product, много charts, reuse):

```text
card … {
  diagram demo_stakeholder_peak_apps_heatmap   # id из .dashdiagram, registry в .dashinclude
  datasource view …
  bind …
}
```

**Monolith** (прототип, один файл):

```text
card … {
  diagram heatmap {
    x = usage_date as "День"
    y = user_sam as "Пользователь"
    value = peak_concurrent_apps as "Разных ПО"
    tooltip = peak_apps as "Состав в пике"
    tooltip_format = list
  }
  datasource view …
  bind …
}
```

## `.dashdiagram` — тело файла без второго `diagram`

На **card** слово `diagram` — имя **слота** рядом с `datasource` / `bind`. В **файле** корень
`@diagram <id>` уже задаёт тип и registry id — повторять `diagram` странно (в отличие от
`@layout`, где тело сразу `[ Q W ]`).

**Канон** (как `@layout` — id на первой строке, тело без обёртки `{ }`):

```text
@diagram demo_stakeholder_peak_apps_heatmap

!include "<presentation/heatmap_tall>"

heatmap {
  x = usage_date as "День"
  y = user_sam as "Пользователь"
  value = peak_concurrent_apps as "Разных ПО"
  tooltip = peak_apps as "Состав в пике"
  tooltip_format = list
}
```

| Контекст | Синтаксис | Зачем `diagram` |
|----------|-----------|-----------------|
| **card** | `diagram heatmap { … }` или `diagram <id>` | слот среди bind/datasource |
| **`.dashdiagram`** | `heatmap { … }` (+ optional `!include`, `presentation`, `transform series`) | не нужен — `@diagram id` + расширение файла |
| **`.dashlayout`** | `[ Q W ]` строки | аналог: `@layout id`, без inner `layout` |

`@diagram id { diagram heatmap { } }` — **удалён** (лишняя вложенность). Extract monolith → file:
id на `@diagram`, kind-block без prefix.

Prefix convention для id: `demo_stakeholder_peak_apps_heatmap`. **Monolith:** inline diagram на card
без `@diagram` id — коллизий registry нет; при extract в файл автор задаёт id.

## Authoring profiles: monolith vs modular (+ glob)

| | **Monolith** | **Hybrid** | **Modular** |
|---|--------------|------------|-------------|
| Когда | прототип, 1–3 card | product tab, diff spec | reuse diagram между tab |
| Файлов | 1× `.dashspec` | spec + `diagrams/<tab>/*` | + `.dashinclude` при нужде |
| Diagram | inline на card | `diagram <id>` + glob | bundle или glob |
| Layout | inline board | explicit `.dashlayout` | `.dashinclude` или explicit |
| Includes | — | `!include "diagrams/stakeholder/*.dashdiagram"` | bundle и/или glob |

Monolith example: `DashSpecDemo/docs/dashspec/templates/tab-module-monolith.dashspec.template`.

**Modular / hybrid convention (demo):**

```text
docs/dashspec/
  diagrams/<tab>/*.dashdiagram     # glob в !include
  layouts/*.dashlayout
  imports/<tab>.dashinclude        # опционально: toolbar, explicit order
  demo-*.dashspec
```

## Fragment files vs module files

| Класс | Файлы | Корень | Тело |
|-------|-------|--------|------|
| **Module** | `.dashspec` | `@dashboard id { }` / `@tab id { }` | named-секции: `runtime`, `connect`, `report`, … |
| **Fragment** | `.dashdiagram`, `.dashlayout`, `.dashpresentation`, `.dashpalette`, `.dashtransform`, `.dashcatalog` | `@kind id` (без outer `{ }`) | см. таблицу ниже |
| **Registry** | `.dashinclude` | `@include id` | строки registry / `!include` |

### Fragment canon (без inner duplicate)

| Файл | Было (дубль) | Канон |
|------|--------------|-------|
| `.dashlayout` | — | `@layout id` → строки `[ Q W ]` ✓ уже ок |
| `.dashcatalog` | — | `@catalog id` → `default`, `entry … dashspec` ✓ уже ок |
| `.dashdiagram` | `diagram heatmap { }` | `heatmap { }` (+ слои ниже) |
| `.dashpresentation` | `presentation { legend = bottom }` | `@presentation id` → properties напрямую |
| `.dashpalette` | `palette { Tekla = tekla }` | `@palette id` → `const …` + mappings напрямую |
| `.dashtransform` | `transform series { max = 5 }` | `@transform id` → properties напрямую (top-level `series` block — follow-up) |

**`.dashpresentation` — канон:**

```text
@presentation bar_horizontal_320

legend = bottom
height = 320
```

**`.dashpalette` — канон:**

```text
@palette demo_apps

const tekla = "#e11d48"
default = default
Tekla = tekla
colors = [tekla, aveva, cursor]
```

**`.dashtransform` — канон:**

```text
@transform top5

max = 5
other = "Other"
```

### Слои внутри `.dashdiagram` (не дубли)

Тело `@diagram` — **mini-card** без datasource/bind. Слоты как на card:

```text
@diagram demo_peak_concurrent_line

!include "../presentations/line-bottom-300.dashpresentation"

series {
  max = 5
  other = "Other"
}

line {
  x = usage_date as "День"
  y = peak_concurrent_proxy as "Пик"
  series = app_name
}
```

| В diagram-module | На card | Комментарий |
|------------------|---------|-------------|
| `heatmap { }` / `line { }` | `diagram heatmap { }` | на card нужен slot `diagram` |
| `presentation { height = 420 }` | `presentation { … }` | inline слой; ref → `!include` |
| `series { max = 5 }` | `transform series { … }` | в файле контекст transform; `transform` prefix опционален |
| `!include "…"` | — | unified include (legacy `include presentation` → `!include`) |

### `.dashinclude` — mild duplicate

`@include id` + расширение `.dashinclude` — label bundle, терпимо. Строки `layout "…"` / `diagram "…"`
дублируют тип файла по extension → **follow-up:** только `!include "path"` (тип из расширения). С glob
на module `.dashinclude` часто не нужен.

### Legacy в live `.dashspec` (не fragment, но дубли)

| Было | Замена |
|------|--------|
| `@tab stakeholder` + `tab stakeholder { filter … }` | `@tab { report { standalone filters card } }` |
| `@runtime "…"`, `connector`, `include layout` | `runtime { }`, `connect { }`, `!include` |

## `.dashcatalog`

```text
@catalog demo

default soak

entry soak as "Demo — Dev Soak"
  dashspec "demo-soak.dashspec"
```

## Типы файлов

| Расширение | Корень | Тело (канон) |
|------------|--------|--------------|
| `.dashspec` | `@dashboard id { }` / `@tab id { }` | module-секции |
| `.dashinclude` | `@include id` | registry / `!include` paths |
| `.dashdiagram` | `@diagram id` | `!include`, `series { }`, `<kind> { }` |
| `.dashlayout` | `@layout id` | `[ Q W ]` rows |
| `.dashpresentation` | `@presentation id` | properties (без `presentation { }`) |
| `.dashpalette` | `@palette id` | `const` + mappings (без `palette { }`) |
| `.dashtransform` | `@transform id` | properties (без `transform series { }`) |
| `.dashcatalog` | `@catalog id` | `default`, `entry …` |

## Удалённый синтаксис

| Было | Замена |
|------|--------|
| `presentation { … }` в `.dashpresentation` | properties напрямую под `@presentation id` |
| `palette { … }` в `.dashpalette` | mappings напрямую под `@palette id` |
| `transform series { … }` в `.dashtransform` | properties напрямую под `@transform id` |
| `diagram kind { … }` в `.dashdiagram` | `<kind> { … }` |
| `include presentation` в diagram | `!include "path.dashpresentation"` |
| `@runtime "…"`, flat `@sqldialect` | `runtime { }`, `configuration { }` |
| `include` / card `include diagram` | inline `diagram kind { }` на card или `diagram <id>` + `.dashdiagram` (`@diagram id` + `kind { }`) |
| `connector` / `palette` | `connect { use … }` |
| `dashboard "T" { }` | `@dashboard id { report "T" { } }` |
| inner `tab id { filter }` в module | `filters { }` / `standalone { }` |
| `@tab id` без `{ }` | `@tab id { … }` |

## Модель парсера: блок = документ

```text
ParseDocument(text)
  → root = ReadRoot()                    # @dashboard | @tab | @diagram | …
  → body  = ParseBlockBody(root.Kind)    # keyword { } до закрытия корня

ParseBlockBody(kind):
  loop keyword:
    runtime      → ParseRuntimeBlock()
    configuration→ ParseConfigurationBlock()
    !include     → ExpandIncludes() → ParseDocument(each)  # рекурсия, тот же pipeline
    wiring       → ParseWiringBlock()
    report       → ParseReportBlock()
    diagram      → ParseKindBlock()         # на card — после keyword; в @diagram file — top-level kind
    …
```

| Концепт | Файл | Inline-блок | Parser |
|---------|------|-------------|--------|
| Tab module | `@tab id { … }` в `.dashspec` | — | `ParseBlockBody(SectionModule)` |
| Diagram | `@diagram id` → `heatmap { }` | `card { diagram heatmap { } }` | `ParseKindBlock()` |
| Layout | `@layout id` → `[ Q W ]` | `connect { layout board { … } }` | `ParseLayoutBoard()` |
| Presentation | `@presentation id` → props | `card` / diagram-module: `presentation { }` | `ParsePresentationProps()` |
| Palette | `@palette id` → const + map | `configuration.palette` path + `connect { use palette }` | ref, не inline body |
| Registry | `.dashinclude` строки | — | expand → `ParseDocument` per path |

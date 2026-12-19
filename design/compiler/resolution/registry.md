---
type: ADR
schema_version: 2
title: "Resolution registry — единая точка «кто побеждает»"
description: >-
  Порядок источников на слот (кто побеждает) — контракт платформы: один документ с каноническими
  таблицами и по одному модулю кода на область, а не политика, размазанная по решениям.
status: accepted
implementation: >-
  Внедрено; все фазы оригинала отмечены как выполненные. Модули лежат не в `DashSpec.Core`, а в
  слоях исполнения: `DisplayResolution`, `LayoutPlacementResolution`, `CompositionResolution`,
  `ResolutionLint` — `src/DashSpec.Execution.Runtime/`; `HostOpsResolution`,
  `DashSpecDiagnosticService` — `src/DashSpec.Execution.Compilation/`; `ImportMergePolicy` —
  `src/DashSpec.Execution.Core/Parsing/`; `DisplayResolutionHost` —
  `src/DashSpec.Surface.Blazor/Services/Presentation/`. Тесты в `tests/DashSpec.Core.Tests`:
  `DisplayResolutionTests` (режимы `catalog.prod`, `dashboard.embed`, `soak.dev`; заголовок отчёта,
  подпись вкладки и страницы, chrome карточки и группы, подпись фильтра, сообщение гейта),
  `HostOpsResolutionTests`, `LayoutPlacementResolutionTests`, `ImportMergePolicyTests`,
  `ResolutionLintTests`, `DashSpecDiagnosticServiceTests`. Прямых тестов на `CompositionResolution`
  и `DisplayResolutionHost` нет.
language: ru-RU
tags: [dashspec, adr, resolution]

dod:
  domain: compiler
  object: resolution
  decision: registry

boundaries:
  why: >-
    Правила merge и SSOT размазаны по решениям о словаре свойств, карточках, chrome, host-настройках,
    модулях и группах. Автор spec не должен знать «кто побеждает» — это контракт платформы. Новые
    authoring-формы (block `title`, будущие `headers` / `.dashtitles`, GDL-таблицы) — синтаксис, а
    не отдельная политика на каждое решение. В DSL нет `if` / ветвлений для resolution; политика —
    декларативная: слот, цепочка источников (слабый → сильный), режим загрузки, fallback.
  when: >-
    Применяется к слотам, значение которых может прийти из нескольких источников: заголовки,
    подписи, сообщения гейтов, chrome и серии диаграммы, размещение, host-настройки. Не покрывает:
    `if` / условную грамматику для resolution в DSL, редактируемые автором файлы precedence,
    i18n locale keys (follow-up).
  where:
    include:
      - src/DashSpec.Execution.Runtime/DisplayResolution.cs
      - src/DashSpec.Execution.Runtime/LayoutPlacementResolution.cs
      - src/DashSpec.Execution.Runtime/CompositionResolution.cs
      - src/DashSpec.Execution.Runtime/ResolutionLint.cs
      - src/DashSpec.Execution.Compilation/HostOpsResolution.cs
      - src/DashSpec.Execution.Compilation/DashSpecDiagnosticService.cs
      - src/DashSpec.Execution.Core/Parsing/ImportMergePolicy.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/DisplayResolutionHost.cs
      - tests/DashSpec.Core.Tests/DisplayResolutionTests.cs
      - tests/DashSpec.Core.Tests/HostOpsResolutionTests.cs
      - tests/DashSpec.Core.Tests/LayoutPlacementResolutionTests.cs
      - tests/DashSpec.Core.Tests/ImportMergePolicyTests.cs
      - tests/DashSpec.Core.Tests/ResolutionLintTests.cs
    exclude: []

decision:
  what: >-
    Resolution registry — один документ (канонические таблицы этого решения) и один модуль кода на
    область: порядок источников на слот. Автор пишет spec / catalog / layout в любом поддерживаемом
    виде и не создаёт `resolution.toml` и не задаёт precedence руками; parser / expander сводит
    источники в IR-поля; registry задаёт порядок источников на слот; host читает уже resolved IR, а
    live-override делает только для слотов host. Слот описывается нотацией `mode` (контекст
    загрузки — отдельные таблицы на режим, не `if`), `chain` (слева слабее, справа сильнее —
    побеждает правый заданный источник), `fallback`, `surface`, `omit` / `suppress chrome`. Новый
    источник в authoring — одна строка в chain + parse hook, не новый абзац в пяти решениях. Новые
    решения с merge не дублируют chain — только ссылка на слот этого решения.
  trade_off: >-
    Автор не может изменить порядок источников: «кто побеждает» остаётся контрактом платформы, и
    расширение возможно только строкой в chain самого registry.

alternatives: []

invariants:
  - id: resolution.registry-is-not-author-file
    rule: >-
      Автор не создаёт `resolution.toml` и не задаёт precedence руками; registry невидим в
      `.dashspec`.
    enforcement: manual
  - id: resolution.rightmost-defined-source-wins
    rule: >-
      В chain побеждает правый заданный источник (слева слабее, справа сильнее); если не задан ни
      один — срабатывает fallback слота.
    enforcement: test
  - id: resolution.separate-tables-per-mode
    rule: >-
      Один слот может иметь разные chain по mode; `mode` — контекст загрузки, отдельные таблицы, не
      `if`.
    enforcement: test
  - id: resolution.host-reads-resolved-ir
    rule: >-
      Host читает уже resolved IR; live-override — только для слотов host.
    enforcement: manual
  - id: resolution.no-duplicate-chain-in-decisions
    rule: >-
      Новые решения с merge не дублируют chain — только ссылка на слот этого решения.
    enforcement: manual
  - id: resolution.parse-produces-ir-only
    rule: >-
      Parser / expander сводят источники в IR-поля и не содержат второй политики merge; новый
      источник авторинга — одна строка в chain + parse hook.
    enforcement: manual
  - id: resolution.lint-warns-duplicate-strong-source
    rule: >-
      `ResolutionLint` выдаёт предупреждения о дублированном сильном источнике (P2) через
      диагностический сервис.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/card/display-vocabulary-no-as
    kind: complements
  - target: language/card/structured-card-and-report-composition
    kind: complements
  - target: presentation/card/chart-chrome-merge
    kind: complements
  - target: host/control-center/witdb-settings
    kind: complements
  - target: host/host-shell/dashhost-module
    kind: complements
  - target: presentation/layout/card-groups
    kind: complements
  - target: presentation/layout/card-ref-and-layout-board
    kind: complements
  - target: presentation/layout/toolbar-ref-and-layout-board
    kind: complements
  - target: presentation/card-interior/layout-board
    kind: complements
  - target: language/report/scale-pages-gates-and-suites
    kind: complements
  - target: language/document/runtime-directive
    kind: complements
  - target: language/syntax/single-unit-file-type
    kind: complements
  - target: language/document/one-language
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DisplayResolution.cs
        member: DisplayResolution
      role: enforces
      invariants:
        - resolution.rightmost-defined-source-wins
        - resolution.separate-tables-per-mode
        - resolution.host-reads-resolved-ir
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CompositionResolution.cs
        member: CompositionResolution
      role: enforces
      invariants: [resolution.rightmost-defined-source-wins]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/LayoutPlacementResolution.cs
        member: LayoutPlacementResolution
      role: enforces
      invariants: [resolution.rightmost-defined-source-wins]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/HostOpsResolution.cs
        member: HostOpsResolution
      role: enforces
      invariants: [resolution.host-reads-resolved-ir]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/Parsing/ImportMergePolicy.cs
        member: ImportMergePolicy
      role: enforces
      invariants: [resolution.parse-produces-ir-only]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ResolutionLint.cs
        member: ResolutionLint
      role: enforces
      invariants: [resolution.lint-warns-duplicate-strong-source]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/DisplayResolutionHost.cs
        member: DisplayResolutionHost
      role: enforces
      invariants: [resolution.host-reads-resolved-ir]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DisplayResolutionTests.cs
        member: DisplayResolutionTests
      role: enforces
      invariants:
        - resolution.rightmost-defined-source-wins
        - resolution.separate-tables-per-mode
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ResolutionLintTests.cs
        member: ResolutionLintTests
      role: enforces
      invariants: [resolution.lint-warns-duplicate-strong-source]
---

## Нотация слота (meta, не grammar spec)

```text
slot <dotted.name>
  mode <id> …
  chain weak → … → strong
  fallback <rule>
  surface <where in UI>
```

- **`chain`** — слева слабее, справа сильнее; **побеждает правый заданный** источник.
- **`mode`** — контекст загрузки (см. режимы); не `if`, отдельные таблицы на режим.
- **`omit`** / **`suppress chrome`** — хост не рисует surface, значение в IR может оставаться.

Новый источник в authoring → **одна строка в chain** + parse hook; не новый абзац в пяти решениях.

Примеры ниже — в синтаксисе на момент решения (`@tab`, `@dashboard`, `.dashcatalog`, `.dashspec`,
`.dashlayout`); действующая форма — см. `language/syntax/single-unit-file-type` и
`language/document/one-language`.

## Режимы (mode)

| Mode | Когда |
|------|--------|
| `catalog.prod` | Host открыл отчёт через `.dashcatalog` → `@tab` module |
| `dashboard.embed` | `@dashboard` + `tab { dashspec … }` |
| `soak.dev` | Прямой load `.dashspec` / dev upload без catalog |
| `host.ops` | Shell, theme, catalog path, WitDB |

Один слот может иметь **разные chain** по mode (таблицы ниже).

## Registry v1 — display titles

Словарь свойств — `title`, `label`, `message` (language/card/display-vocabulary-no-as).

### `report.header_title`

| Mode | Chain (weak → strong) | Fallback |
|------|------------------------|----------|
| `catalog.prod` | `catalog.entry.title` → `report.title` | `entry.id` |
| `dashboard.embed` | `report.title` → `catalog.entry.title` | `tab.id` |
| `soak.dev` | `report.title` | `document.title` → `tab.id` |

Surface: page `<h1>`, document title, catalog picker label (entry).

### `tab.label`

| Mode | Chain | Fallback |
|------|-------|----------|
| `catalog.prod` | `tab.title` (multi-tab report) or `catalog.entry.title` (single-tab) | `tab.id` |
| `dashboard.embed` | `tab.title` → `catalog.entry.title` | `tab.id` |
| `soak.dev` | `tab.title` | `tab.id` |

### `page.nav_title`

| Mode | Chain | Fallback |
|------|-------|----------|
| `all` | `page.title` | `page.id` |

### `card.chrome_title`

| Mode | Chain | Fallback | Suppress |
|------|-------|----------|----------|
| `catalog.prod` | `card.title` | `card.id` | chrome **omit**, когда `card.id` = `catalog.entry.id` (prod 1:1) |
| `dashboard.embed` | `card.title` | `entry.title` → `card.id` | — |
| `soak.dev` | `card.title` | `card.id` | — |

### `layout_group.chrome_title`

| Mode | Chain | Fallback |
|------|-------|----------|
| `all` | `layout.group.title` | `layout.group.id` |

Surface: GroupBox header (presentation/layout/card-groups). Layout geometry — только id/ref; title
не в bracket rows.

### `catalog.group.title` / `catalog.entry.title`

| Slot | Chain | Fallback |
|------|-------|----------|
| `catalog.group.title` | `catalog.group.title` | `group.id` |
| `catalog.entry.title` | `catalog.entry.title` | `entry.id` |

Parse-time only; host picker.

### Extension (не v1, зарезервировано)

| Source | Merges into slot |
|--------|------------------|
| `headers.card[id]` | `card.chrome_title` (перед `card.title` в chain) |
| `headers.group[id]` | `layout_group.chrome_title` |
| `@titles` module | то же, отдельный include |

Добавление — строка в chain, без смены mode tables.

## Registry v1 — labels & messages

| Slot | Chain (weak → strong) | Fallback |
|------|------------------------|----------|
| `filter.label` | `filter.label` | `filter.name` |
| `diagram.axis_label` | `diagram.{binding}_label` → `diagram.label` on binding | binding name |
| `gate.placeholder_message` | `gate.message` | (empty → card hidden / placeholder; language/report/scale-pages-gates-and-suites) |

## Registry v1 — composition & chrome

### `diagram.chart_chrome`

Chain (presentation/card/chart-chrome-merge):

```text
stdlib.preset
  → diagram.module.presentation
  → card.override_for[diagram_id]
  → card.inline_diagram.presentation
```

### `diagram.series_transform`

```text
diagram.module.series_transform
  → card.override_for[diagram_id].series
```

Legacy `transform series` on card — deprecated → `override for`
(language/card/structured-card-and-report-composition).

## Registry v1 — layout geometry

| Slot | SSOT | Notes |
|------|------|-------|
| `tab.card_placement` | `.dashlayout` / inline `layout board` | bracket rows; presentation/layout/card-ref-and-layout-board |
| `toolbar.filter_placement` | toolbar `.dashlayout` | presentation/layout/toolbar-ref-and-layout-board |
| `card.interior_placement` | card interior board | presentation/card-interior/layout-board |

Explicit `place { }` on card — **override** поверх board
(presentation/layout/card-ref-and-layout-board).

## Registry v1 — host & runtime

| Slot | Chain (weak → strong) | Notes |
|------|------------------------|-------|
| `host.catalog_path` | `dashhost.catalog` → `runtime.handoff` | host/host-shell/dashhost-module |
| `host.theme` | `witdb.host_settings` → `dashhost.theme` | live ops (host/control-center/witdb-settings) |
| `host.display_timezone` | `witdb` → `dashhost` → session default | |
| `connector.connection` | `runtime.toml` manifest | secrets never in DSL (language/document/runtime-directive) |
| `report.date_display` | `report.defaults` → `DateValueCodec` → `LabelFormat` | wire + cell + UI |

## Модули и слоты

| Слой | Модуль | Слоты |
|------|--------|-------|
| Это решение | Канонические таблицы (выше) | все |
| `DisplayResolution` | Display titles, labels, gate messages | display titles; labels & messages |
| `HostOpsResolution` | WitDB / dashhost / TOML bootstrap | `host.*` |
| `ImportMergePolicy` | Glob order + duplicate module id | imports |
| `LayoutPlacementResolution` | `place { }` override over board | layout geometry |
| `CompositionResolution` | Chart chrome / series transform facade | composition & chrome |
| `DisplayResolutionHost` | Session + catalog wiring | display titles; labels & messages (surfaces хоста) |
| `ResolutionLint` | Duplicate strong-source warnings (P2) | display titles … layout geometry |
| Parse / expand | IR only; no duplicate merge policy | — |
| Host | Resolved IR + live `host.*` via `HostOpsResolution` | — |

## Authoring flexibility (одна политика)

| Author writes | Platform does |
|---------------|---------------|
| `card { title = "…" }` | `card.title` в chain |
| `headers { card id "…" }` (future) | inject before `card.title` |
| GDL row `card\|id\|title\|` (future) | same inject |
| nothing on card (prod 1:1) | suppress chrome per mode table |

Гибкость синтаксиса; **один** resolved slot.

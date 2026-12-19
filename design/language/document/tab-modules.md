---
type: ADR
schema_version: 2
title: "Модули вкладок: `@tab` и ссылка `tab … dashspec` из родительского дашборда"
description: >-
  Вкладка выносится в отдельный модуль `.dashspec`, а родительский дашборд подключает его строкой
  `tab … dashspec` и сливает фильтры и карточки модуля во вкладку — shell больше не дублируется.
status: accepted
implementation: >-
  Проверено на момент переезда. Слияние делает `DashboardComposer.mergeTabModules`; повтор фильтра
  или карточки даёт ошибку; без каталога спеки разбор вкладки с модулем падает. Код расходится с
  текстом решения: сообщение парсера требует от модуля вкладки блочный формат (`module tab <id> … end
  tab`) и разрешает модуль через import — принимает ли парсер запись `@tab id { … }` из примеров
  решения, не проверял; эквивалентно переобъявленный фильтр ошибки не даёт; слияние переносит больше
  сущностей, чем таблица решения (страницы, диаграммы, пресеты хрома, тултипы, типы строк,
  документацию, defaults форматов, политику времени, dashflow).
language: ru-RU
tags: [dashspec, adr, document]

dod:
  domain: language
  object: document
  decision: tab-modules

boundaries:
  why: >-
    Крупный дашборд и вкладка сводки для заказчика (stakeholder) дублировали shell. Решение — модуль
    вкладки: отдельный файл `.dashspec`, на который родитель ссылается строкой `tab … dashspec`.
  when: >-
    Применяется к вкладке, вынесенной в отдельный модуль, и к её подключению из родительского
    дашборда. Старый внутренний `tab id as "…" { filter … }` внутри модуля удалён — фильтры модуля
    объявляются через `standalone { }` / `filters { }` (language/document/authoring-layers) — и не
    парсится.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Document/TabParser.fs
      - src/DashSpec.Modeling.Parse/Document/DashboardComposer.fs
      - src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
      - src/DashSpec.Modeling.Parse/Document/DashSpecCompiler.fs
      - tests/DashSpec.Modeling.Parse.Tests/TabEmbeddedDashboardMergeTests.fs
    exclude: []

decision:
  what: >-
    Вкладка выносится в отдельный модуль — файл `@tab <id> { … }`, а родительский дашборд подключает
    его внутри `report { }` строкой `tab <id> as "Заголовок" dashspec "<файл>.dashspec"`; путь
    считается относительно каталога корневого `.dashspec`, ядро сливает модуль во вкладку. При
    встраивании `runtime`, `configuration`, `wiring` и `report.standalone { }` модуля игнорируются
    (shell — родительский), а `report.filters { }` и `card` из `report` сливаются с родительскими.
    Файл `@tab` без родителя — самостоятельная запись каталога: хост собирает дашборд с одной
    вкладкой.
  trade_off: ""

alternatives: []

invariants:
  - id: tab-module.spec-directory-required
    rule: >-
      При вкладке, ссылающейся на модуль, разбор идёт с каталогом спеки
      (`Parse(text, specDirectory)`); без каталога — ошибка.
    enforcement: manual
  - id: tab-module.embed-ignores-shell
    rule: >-
      При встраивании `runtime`, `configuration`, `wiring` и `report.standalone { }` модуля
      игнорируются; во вкладку попадают только `filters { }` и `card` из `report`.
    enforcement: test
  - id: tab-module.union-with-duplicate-error
    rule: >-
      Фильтры и карточки модуля сливаются с родительскими как объединение; повтор имени фильтра или
      id карточки — ошибка.
    enforcement: manual
  - id: tab-module.card-order-and-label
    rule: >-
      Порядок карточек вкладки — порядок `card` в `report` модуля; заголовок вкладки — `as "…"` у
      родительской строки `tab`, иначе заголовок записи каталога.
    enforcement: manual
  - id: tab-module.standalone-entry
    rule: >-
      Модуль `@tab` без родителя собирается в дашборд с одной вкладкой: `standalone` и `filters`
      объединяются в набор фильтров документа, карточки идут в единственную вкладку.
    enforcement: manual
  - id: tab-module.inner-tab-not-parsed
    rule: Внутренняя запись `tab id as "…" { filter … }` внутри модуля не парсится.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/document/authoring-layers
    kind: complements
  - target: language/toolbar/spec-ergonomics
    kind: complements
  - target: language/document/modules-using-import
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DashboardComposer.fs
        member: DashboardComposer.mergeTabModules
      role: enforces
      invariants:
        - tab-module.union-with-duplicate-error
        - tab-module.embed-ignores-shell
        - tab-module.card-order-and-label
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DashboardComposer.fs
        member: DashboardComposer.parse
      role: enforces
      invariants: [tab-module.spec-directory-required]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
        member: DocumentProjector.parseTabEmbedded
      role: enforces
      invariants: [tab-module.embed-ignores-shell]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/TabParser.fs
        member: TabParser.parse
      role: subject
      invariants: [tab-module.embed-ignores-shell]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/TabEmbeddedDashboardMergeTests.fs
        member: dashboard merge fails when embed tab keeps filters only in standalone
      role: enforces
      invariants: [tab-module.embed-ignores-shell]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/TabEmbeddedDashboardMergeTests.fs
        member: dashboard merge parses tab multi-slot card when filters are report-level
      role: enforces
      invariants: [tab-module.union-with-duplicate-error]
---

## Синтаксис

### Ссылка из корневого дашборда

Внутри `report { }` родительского дашборда:

```text
tab stakeholder as "Сводка" dashspec "demo-stakeholder.dashspec"
```

Путь — относительно каталога корневого `.dashspec`.

### Файл модуля вкладки

```text
@tab stakeholder {
  runtime { manifest = "demo-runtime.toml" }
  configuration { sqldialect = tsql palette = "palettes/demo-apps.dashpalette" }

  !include "imports/stakeholder.dashinclude"

  wiring {
    use connector sqlserver
    use palette demo_apps
  }

  report {
    standalone {
      filter date usage_date on usage_date as "Дата отчёта" default -7d..today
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

### Минимальный встраиваемый модуль

```text
@tab stakeholder {
  !include "imports/stakeholder.dashinclude"

  report {
    filters { … }
    card … { … }
  }
}
```

## Что используется в каждом режиме

| Блок | Самостоятельная запись каталога | Встраивание в родителя (`tab … dashspec`) |
|------|----------------------------------|--------------------------------------------|
| `runtime`, `configuration`, `wiring` | **Используется** | **Игнорируется** (shell родителя) |
| `report.standalone { }` | filters + toolbar модуля | **Игнорируется** |
| `report.filters { }` | filters модуля | **Мержится** в родителя |
| `report` → `card` | cards вкладки | **Мержится** |

## Самостоятельная запись каталога

Файл `@tab id { … }` без родителя — хост собирает дашборд с одной вкладкой:

- `id` / `title` = id из `@tab` и необязательные `report "Title"` или `entry … as "Title"` в catalog;
- `standalone` + `filters` объединяются в набор фильтров документа;
- cards → единственная вкладка `@tab` id.

## Правила слияния

| Сущность | Правило |
|----------|---------|
| `filter` из `filters { }` | union; дубликат по `name` → ошибка |
| `card` | union; дубликат по `id` → ошибка |
| `tab.CardIds` | порядок `card` в `report` модуля |
| Заголовок вкладки | `tab … as "…"` у родителя; иначе заголовок записи каталога |

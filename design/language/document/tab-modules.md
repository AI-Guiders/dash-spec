---
type: ADR
schema_version: 2
title: "Модули вкладок: `@tab` и ссылка `tab … dashspec` из родительского дашборда"
description: >-
  Вкладка выносится в отдельный модуль `.dashspec`, а родительский дашборд подключает его строкой
  `tab … dashspec` и сливает фильтры и карточки модуля во вкладку — shell больше не дублируется.
status: accepted
implementation: >-
  Реализовано. Модуль вкладки — юнит `module section <id>` (samples/demo/demo-analytics.ds);
  родитель импортирует его (`from <Namespace> import sections`) и объявляет во `report` строку
  `section <id> as "Заголовок"` (samples/demo/demo-soak.ds); слияние делает
  `DashboardComposer.mergeSectionModules` (src/DashSpec.Modeling.Parse/Document/DashboardComposer.fs),
  встроенный модуль разбирает `DocumentProjector.parseSectionEmbedded`. Вкладка без карточек и без
  импортированного модуля — ошибка «declare cards or import tabs from a namespace»; модуль должен быть
  в блочном формате (сообщение парсера ещё говорит `module tab <id> with end tab`); нужен каталог спеки.
  Эквивалентно переобъявленный фильтр ошибки не даёт, иное переобъявление фильтра и повтор id карточки —
  ошибки. Слияние переносит больше сущностей, чем таблица решения: страницы, диаграммы, пресеты хрома,
  тултипы, типы строк, документацию, defaults форматов, политику времени, dashflow. Тесты —
  tests/DashSpec.Modeling.Parse.Tests/SectionEmbeddedDashboardMergeTests.fs. Отличие по повтору фильтра —
  абзац «Изменено по коду» в разделе «Правила слияния».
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
      - src/DashSpec.Modeling.Parse/Document/SectionParser.fs
      - src/DashSpec.Modeling.Parse/Document/DashboardComposer.fs
      - src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
      - src/DashSpec.Modeling.Parse/Document/DashSpecCompiler.fs
      - tests/DashSpec.Modeling.Parse.Tests/SectionEmbeddedDashboardMergeTests.fs
    exclude: []

decision:
  what: >-
    Вкладка выносится в отдельный модуль — файл `module section <id>`, а родительский дашборд
    подключает его импортом `from <Namespace> import sections` и строкой
    `section <id> as "Заголовок"` внутри `report`; ядро сливает модуль во вкладку. При
    встраивании `runtime`, `configuration`, `connect` и `report.standalone { }` модуля игнорируются
    (shell — родительский), а `report.filters { }` и `card` из `report` сливаются с родительскими.
    Файл `module section` без родителя — самостоятельная запись каталога: хост собирает дашборд с
    одной вкладкой.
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
      При встраивании `runtime`, `configuration`, `connect` и `report.standalone { }` модуля
      игнорируются; во вкладку попадают только `filters { }` и `card` из `report`.
    enforcement: test
  - id: tab-module.union-with-duplicate-error
    rule: >-
      Фильтры и карточки модуля сливаются с родительскими как объединение; повтор id карточки —
      ошибка; фильтр с тем же именем, видом и колонкой считается тем же фильтром и ошибки не даёт,
      иное переобъявление — ошибка.
    enforcement: manual
  - id: tab-module.card-order-and-label
    rule: >-
      Порядок карточек вкладки — порядок `card` в `report` модуля; заголовок вкладки — `as "…"` у
      родительской строки `section`, иначе заголовок записи каталога.
    enforcement: manual
  - id: tab-module.standalone-entry
    rule: >-
      Модуль `module section` без родителя собирается в дашборд с одной вкладкой: `standalone` и `filters`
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
        member: DashboardComposer.mergeSectionModules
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
        member: DocumentProjector.parseSectionEmbedded
      role: enforces
      invariants: [tab-module.embed-ignores-shell]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/SectionParser.fs
        member: SectionParser.parse
      role: subject
      invariants: [tab-module.embed-ignores-shell]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/SectionEmbeddedDashboardMergeTests.fs
        member: dashboard merge fails when embed tab keeps filters only in standalone
      role: enforces
      invariants: [tab-module.embed-ignores-shell]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/SectionEmbeddedDashboardMergeTests.fs
        member: dashboard merge parses tab multi-slot card when filters are report-level
      role: enforces
      invariants: [tab-module.union-with-duplicate-error]
---

Действующая форма (сэмплы `samples/demo`): модуль вкладки — юнит `module section analytics` с
`namespace Demo.Analytics` (samples/demo/demo-analytics.ds); родитель импортирует его в заголовке
(`from Demo.Analytics import sections`) и объявляет во `report` (samples/demo/demo-soak.ds):

```text
section overview as "Overview"
    cards
        peak_concurrent_kpi
        peak_concurrent_proxy
        …
    end cards
end section
```

Примеры ниже — в синтаксисе на момент решения (`@tab … { }`, `tab … dashspec "…"`); действующая
форма — см. `language/document/import-namespaces` и `language/syntax/single-unit-file-type`.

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

**Изменено по коду (отдельного решения нет).** Было: повтор имени фильтра или id карточки — ошибка;
заголовок вкладки — `as "…"` у родительской строки `tab`. Стало: повтор id карточки — ошибка («Tab
module '…' redeclares card '…' already on parent dashboard»); фильтр с тем же именем, видом и колонкой
считается тем же фильтром и ошибки не даёт (`DashboardComposer.filterDeclarationEquivalent`), иное
переобъявление — «redeclares filter '…'»; заголовок — `as "…"` у строки `section`
(src/DashSpec.Modeling.Parse/Document/DashboardComposer.fs).

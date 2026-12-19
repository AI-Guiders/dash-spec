---
type: ADR
schema_version: 2
title: "Report scale — `page`, `gate`, `phase`, catalog `group`"
description: >-
  Отчёт масштабируется аналитическими экранами: `group` в каталоге, `page` внутри `report`,
  предусловие `when` на карточке и фаза browse / detail — данные и аналитический сценарий
  выражаются в spec, а не в top-N и прокрутке.
status: accepted
implementation: >-
  Уточнение статуса оригинала: «partial — P0–P2 implemented; P3 pending». Фазы, как записано:
  P0 — решение, словарь отображения и черновики (готово); P1 — `page`, `when`, `group` (готово);
  P2 — `phase`, `focus`, `goto page` / `goto entry` (готово); P3 — `presentation viewport`
  (не сделано). На момент переезда в коде есть `page` (`ReportPageDefinition`, `PageAnalyzer`),
  `when` (`CardVisibilityParser`), `phase`, `focus`, `goto tab | page | entry`
  (`CardClickParser`), `group` (`CatalogGroupDefinition`); `presentation viewport` в парсере не
  найдено; сверх трёх форм `when` в коде есть форма oversize
  (`CardVisibilityParser.parseOversizeWhen`). Демо-черновик
  `DashSpecDemo/docs/dashspec/drafts/demo-stakeholder-report2-pages.dashspec` в репозитории не
  найден.
language: ru-RU
tags: [dashspec, adr, report]

dod:
  domain: language
  object: report
  decision: scale-pages-gates-and-suites

boundaries:
  why: >-
    Dev/prod-like объёмы (97+ CAD × 500+ users × месяцы) ломают отчёты, собранные как tab → N cards
    на одной сетке: heatmap `user × day` без выбранного пользователя; horizontal bar «DAU по всем
    продуктам»; overview, смешивающий dev soak и fleet seed. Top-N / scroll — presentation
    workaround; данные и аналитический сценарий в spec не выражены. Иерархия
    `catalog entry → @dashboard → report → tab → card` покрывает layout, но не покрывает один
    аналитический вопрос (= один экран с локальным layout), precondition («рисовать только когда
    user выбран»), browse → detail как явную фазу и группировку entry в catalog picker (без naming
    conventions). Display strings — `title` / `label` / `message` / `format`, без `as`
    (`language/card/display-vocabulary-no-as`).
  when: >-
    Применяется к грамматике report (page, when, phase, presentation viewport) и к каталогу
    `.dashcatalog` (`group`). `when` — предусловие карточки; `page` — экран с локальным layout
    внутри `report`.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Document/DocumentTypes.fs
      - src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
      - src/DashSpec.Modeling.Parse/Document/ReportBodyParser.fs
      - src/DashSpec.Modeling.Parse/Card/CardVisibilityParser.fs
      - src/DashSpec.Modeling.Parse/Card/CardClickParser.fs
      - src/DashSpec.Modeling.Parse/Catalog/CatalogParser.fs
      - src/DashSpec.Execution.Runtime/PageAnalyzer.cs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardPagePicker.razor
      - tests/DashSpec.Core.Tests/CardVisibilityAndPhaseTests.cs
      - tests/DashSpec.Core.Tests/CatalogParserTests.cs
    exclude: []

decision:
  what: >-
    Три дополнения к report grammar плюс `group` в catalog (`host/catalog/dashcatalog`). `group` —
    секция picker с `title` на group и entry; ungrouped `entry` остаётся для обратной совместимости;
    `default` — id entry, не group. `page` — аналитический экран внутри `report` с локальным
    layout; в prod 1:1 catalog `entry { title = … }` соответствует inner spec с id = entry id, а
    `title` на page/card опускается. `when` — precondition карточки (раньше в черновиках `gate`;
    канон — `when`): `when filter empty` — карточка только если фильтр пуст; `when filter` /
    `when filter set` — только если фильтр задан; `when filter { message = "…" }` — если не задан,
    placeholder вместо содержимого. `phase` — browse / detail как явная фаза. Пятый пункт —
    `presentation viewport`: scroll/pagination без отбрасывания данных.
  trade_off: ""

alternatives:
  - id: gate-as-keyword
    option: "`gate` как имя предусловия карточки"
    why: >-
      неудачное имя: путается с access gate, mutex; канон — `when`.

invariants:
  - id: report-scale.group-is-picker-section
    rule: >-
      `group` — секция picker каталога; `default` указывает id entry, а не group; ungrouped `entry`
      остаётся допустимым.
    enforcement: test
  - id: report-scale.when-precondition-forms
    rule: >-
      Карточка с `when` показывается только при выполнении предусловия (`when filter empty`,
      `when filter`, `when filter set`); `when filter { message = "…" }` даёт placeholder вместо
      содержимого.
    enforcement: test
  - id: report-scale.phase-browse-detail
    rule: >-
      `phase browse | detail` — явные фазы; `focus <phase>` переключает фазу.
    enforcement: test
  - id: report-scale.page-is-analytical-screen
    rule: >-
      `page` — аналитический экран с локальным layout внутри `report`; id страницы уникален, а
      карточки вкладки с страницами лежат внутри `page`.
    enforcement: manual
  - id: report-scale.entry-id-equals-inner-id
    rule: >-
      В prod 1:1 id внутренней spec равен id entry каталога; `title` на page/card опускается.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: host/catalog/dashcatalog
    kind: extends
  - target: language/document/authoring-layers
    kind: complements
  - target: presentation/card-click/bounded-interactions
    kind: complements
  - target: presentation/tooltip/inspect-tooltip-presentation-split
    kind: complements
  - target: language/card/display-vocabulary-no-as
    kind: extends

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Catalog/CatalogParser.fs
        member: CatalogGroupDefinition
      role: enforces
      invariants: [report-scale.group-is-picker-section]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CatalogParserTests.cs
        member: Parse_tabular_catalog_with_groups_and_default_property
      role: enforces
      invariants: [report-scale.group-is-picker-section]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardVisibilityParser.fs
        member: CardVisibilityParser.parseFilterWhen
      role: enforces
      invariants: [report-scale.when-precondition-forms]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardVisibilityAndPhaseTests.cs
        member: Parse_when_empty_and_message_block
      role: enforces
      invariants: [report-scale.when-precondition-forms]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportBodyParser.fs
        member: ReportBodyParser.tryParseStatement
      role: enforces
      invariants: [report-scale.phase-browse-detail]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardClickParser.fs
        member: CardClickParser.parseFocusEffect
      role: enforces
      invariants: [report-scale.phase-browse-detail]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardVisibilityAndPhaseTests.cs
        member: Parse_phase_and_focus
      role: enforces
      invariants: [report-scale.phase-browse-detail]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentTypes.fs
        member: ReportPageDefinition
      role: subject
      invariants: [report-scale.page-is-analytical-screen]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/PageAnalyzer.cs
        member: PageAnalyzer.Validate
      role: enforces
      invariants: [report-scale.page-is-analytical-screen]
---

Ниже — текст на момент решения: корни `@tab` / `@dashboard`, `!include`, `.dashcatalog`. Действующая
форма: юниты `module catalog <id>` / `module section <id>` / `module dashboard <id>` в `*.ds`, сборка —
`import` (`language/syntax/single-unit-file-type`, `language/document/import-namespaces`,
`language/document/tab-modules`); образец каталога — `samples/demo/demo-catalog.ds`.

## `group` в `.dashcatalog`

```text
@catalog demo_prod

default = peak_by_app

group stakeholder {
  title = "Заказчик"

  entry peak_by_app {
    title = "№1 Пик по ПО"
    dashspec = "demo-stakeholder-peak-by-app.dashspec"
  }

  entry user_peak_apps {
    title = "№2 Разных ПО у пользователя"
    dashspec = "drafts/demo-stakeholder-report2-pages.dashspec"
  }
}

group operations {
  title = "IT / качество"

  entry detail {
    title = "Детализация"
    dashspec = "demo-detail.dashspec"
  }
}

entry soak {
  title = "Dev Soak"
  dashspec = "demo-soak.dashspec"
}
```

| Правило | |
|---------|--|
| `group` | секция picker; `title` на group и entry (`language/card/display-vocabulary-no-as`) |
| Ungrouped `entry` | backward compat |
| `default` | id **entry**, не group |

## `page` — аналитический экран внутри `report`

```text
@tab stakeholder {
  report {
    standalone { … }

    page peak_by_app {
      title = "№1 Пик одновременности по ПО"
      !include "layouts/stakeholder-peak-by-app.dashlayout"
      card peak_by_app ref Q { … }
    }

    page user_peak_apps {
      title = "№2 Разных ПО у пользователя"
      …
    }
  }
}
```

Prod 1:1: catalog `entry { title = … }`; inner spec — id = entry id, `title` omitted on page/card
(`language/card/display-vocabulary-no-as`).

## `when` — precondition карточки

```text
card user_day_heatmap ref D {
  when user_name {
    message = "Выберите пользователя"
  }
  diagram …
}

card browse_top_users ref B {
  when user_name.empty
  on click { set user_name from y; focus detail }
}
```

| Форма | Смысл |
|-------|--------|
| `when filter empty` | карточка только если фильтр пуст |
| `when filter` / `when filter set` | только если фильтр задан |
| `when filter { message = "…" }` | если не задан — placeholder вместо heatmap |

## `phase` — browse / detail

```text
page user_peak_apps {
  title = "№2 …"

  phase browse {
    card browse_top_users ref B { … }
  }

  phase detail {
    card user_day_heatmap ref D {
      on click { show below list data from tooltip copy }
    }
  }
}
```

## Иерархия (target)

```text
@catalog
  group? { entry → @tab | @dashboard }
  report
    tab? / page / phase? / card (+ when, on click)
```

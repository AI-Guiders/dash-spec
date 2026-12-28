---
type: ADR
schema_version: 2
title: "Single declaration and layout by canonical id"
description: >-
  В resolved module каждый identifier объявляется ровно один раз, а bracket-board (tab, toolbar,
  card interior, `.dashlayout`) содержит только id уже объявленных сущностей — слой `ref` / slot
  остаётся временным legacy-алиасом.
status: draft
implementation: >-
  Предложено; под это решение код не менялся. Что уже есть в коде: `LayoutRef` остаётся в модели
  (`FilterDefinition.LayoutRef`, `CardDefinition.LayoutRef`), резолверы (`CardLayoutRefResolver`,
  `FilterLayoutRefResolver`, `LayoutBoardRefResolver`) принимают и `ref`, и id; повтор `ref` —
  ошибка при загрузке (`SectionAnalyzer.Validate`, `ToolbarAnalyzer.Validate`); карточка, отсутствующая
  в board вкладки или страницы, — ошибка при загрузке (`SectionAnalyzer.Validate`, `PageAnalyzer.Validate`;
  см. абзац «Изменено по коду» в конце). Модуль раскладки — файл `module layout <id>` с `namespace`
  и обязательным `scope` (`toolbar | section | page | card | host`), подключается
  `import layouts from <Namespace>` (тесты `LayoutBoardTests`); диаграмма в файле —
  `module diagram <id>`. Чего из решения в коде нет: отдельная проверка повторного объявления id
  карточки и имени фильтра (найдены только повтор `ref`, id страницы и id пресета диаграммы),
  keywords `logic { }` / `ui { }` / `export`, предупреждение на `ref`, предупреждение вместо
  ошибки для отсутствующих в layout.
language: ru-RU
tags: [dashspec, adr, layout]

dod:
  domain: presentation
  object: layout
  decision: single-declaration-and-layout-ids

boundaries:
  why: >-
    Авторинг DashSpec упирается во второй слой имён: `card … ref Q` + `[ Q ]` в `.dashlayout` — два
    namespace (id vs token); `declarations { var … }`, `entities { }`, `SLOT = id` — registry поверх
    definition (отвергнуто как дубль); `logic { filter }` + `ui { filter }` — риск двойного
    объявления одной сущности. При этом resolver уже принимает canonical id в board
    (`presentation/layout/card-ref-and-layout-board`: «ячейки — `ref` или `card` id»). Отдельный
    slot/ref слой не обязателен технически — только исторический shorthand. Нужен north star: как
    `var` в C# — identifier объявлен ровно один раз; layout ссылается, не объявляет.
  when: >-
    Применяется к resolved module (tab module + expand includes): фильтры, карточки, диаграммы и их
    раскладки (tab, toolbar, card interior, `.dashlayout`), а также экспорт и встраивание модулей.
    Не входит: auto-shortening id (abbrev) в parser; PlantUML-style relative layout; actions /
    drill-down (отдельное решение).
  where:
    include:
      - src/DashSpec.Modeling.Parse/Layout/CardLayoutRefResolver.fs
      - src/DashSpec.Modeling.Parse/Filter/FilterLayoutRefResolver.fs
      - src/DashSpec.Execution.Runtime/LayoutBoardRefResolver.cs
      - src/DashSpec.Execution.Runtime/DashboardValidator.cs
      - src/DashSpec.Modeling.Parse/Document/DashboardValidator.fs
      - src/DashSpec.Modeling.Parse/Layout/LayoutModuleScopeValidator.fs
    exclude: []

decision:
  what: >-
    В resolved module (tab module + expand includes) каждый identifier объявляется один раз: filter
    — строка `filter …` в report (имя фильтра), card — `card <id> …` (id), diagram в файле —
    `module diagram <id>` (id), inline diagram на card — anonymous с interior token `diagram`.
    Повторное объявление того же id — error (как повтор id пресета диаграммы сегодня — `SpecLibrary`).
    Use, не declaration: `bind`, проводка фильтра на карточку (`filter -> card.<id>` в
    `placement flow` или `filter -> [toolbar] chrome.card.<id>` в `show flow`), `[ … ]` в layout,
    `diagram ref <slot> <id>` на card. Bracket board (tab, toolbar, card interior,
    `.dashlayout`) содержит только id уже объявленных сущностей:
    нет `SLOT = …`, нет `entities { }`, нет второго registry; короткая сетка достигается выбором id
    при объявлении. `ref` — deprecated alias (transitional): в v1 parser и resolver поддерживают
    `ref` и id; канон для новых specs — layout по name/id без `ref`; duplicate `ref` среди
    filters/cards — error; follow-up v2 — warning, затем error на `ref`, и удаление `LayoutRef` из
    модели; `ref` не расширяем. Layout file — модуль `module layout <id>` с `namespace` и
    обязательным `scope` (`toolbar | section | page | card | host`), подключается
    `import layouts from <Namespace>`. Validator после parse: каждый token в `[ … ]` resolves к
    ровно одному declared id в scope (`toolbar` → имя фильтра, `section` (вкладка) → id карточки);
    необъявленный token — error; объявленная карточка, отсутствующая в board вкладки или страницы, —
    error при загрузке (`SectionAnalyzer.Validate`, `PageAnalyzer.Validate`); для фильтра,
    отсутствующего в toolbar board, проверки нет. Export parent —
    семантика `filters { }` / `standalone { }`, не отдельный registry; `exports { … }` не вводится
    (optional follow-up — modifier `export` на строке filter). Разделение logic / ui — optional
    packaging, не второй IR: по умолчанию monolith (один `report { filter … card … }`, declaration и
    label на одной строке); optional split — machine attrs в `logic { }`, overlay `as` / `widget` /
    chrome в `ui { }`, только ссылки на id, без второго `filter` / `card` keyword.
  trade_off: ""

alternatives:
  - id: declarations-registry-block
    option: "`declarations { var … }`"
    why: >-
      registry + body = два места.
  - id: entities-and-exports-blocks
    option: "`entities { }` / `exports { }`"
    why: >-
      то же: registry + body = два места.
  - id: slot-alias-layer
    option: "`SLOT = card_id`"
    why: >-
      магический второй namespace.
  - id: ref-token-untied-to-id
    option: "`ref` + layout token без tie to id"
    why: >-
      «помни, что Q где».
  - id: logic-ui-full-duplicate
    option: "`logic { filter }` + `ui { filter }` full duplicate"
    why: >-
      нарушает single declaration.

invariants:
  - id: single-declaration.one-declaration-per-id
    rule: >-
      В resolved module каждый identifier (имя фильтра, id карточки, id диаграммы) объявляется ровно
      один раз; повторное объявление того же id — error.
    enforcement: manual
  - id: single-declaration.board-tokens-are-declared-ids
    rule: >-
      Каждый token в `[ … ]` resolves к ровно одному объявленному id в scope (`toolbar` → имя
      фильтра, `tab` → id карточки); необъявленный token — error.
    enforcement: manual
  - id: single-declaration.no-second-namespace
    rule: >-
      Нет `SLOT = …`, `entities { }`, `exports { }` и второго registry поверх объявлений.
    enforcement: manual
  - id: single-declaration.ref-is-legacy-alias
    rule: >-
      `ref` — необязательный legacy-алиас и не расширяется; канон для новых specs — layout по
      name/id; duplicate `ref` среди filters/cards — error.
    enforcement: manual
  - id: single-declaration.missing-card-from-layout-is-error
    rule: >-
      Объявленная карточка, отсутствующая в board вкладки или страницы, — error при загрузке
      документа; предупреждения (lint) для отсутствующих в layout нет; для фильтра в toolbar board
      проверки нет.
    enforcement: static-analysis
  - id: single-declaration.split-profile-references-only
    rule: >-
      Профиль split (`logic { }` / `ui { }`) содержит только ссылки на id — без второго объявления
      `filter` / `card`.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/layout/card-ref-and-layout-board
    kind: extends
  - target: presentation/layout/dashlayout-include
    kind: extends
  - target: presentation/card-interior/layout-board
    kind: complements
  - target: presentation/layout/module-scope
    kind: extends
  - target: language/document/authoring-layers
    kind: complements
  - target: presentation/layout/toolbar-ref-and-layout-board
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/CardLayoutRefResolver.fs
        member: CardLayoutRefResolver.resolve
      role: enforces
      invariants: [single-declaration.board-tokens-are-declared-ids]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Filter/FilterLayoutRefResolver.fs
        member: FilterLayoutRefResolver.resolve
      role: enforces
      invariants: [single-declaration.board-tokens-are-declared-ids]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/LayoutBoardRefResolver.cs
        member: LayoutBoardRefResolver.Resolve
      role: enforces
      invariants: [single-declaration.board-tokens-are-declared-ids]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ToolbarAnalyzer.cs
        member: ToolbarAnalyzer.Validate
      role: enforces
      invariants: [single-declaration.ref-is-legacy-alias]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/SectionAnalyzer.cs
        member: SectionAnalyzer.Validate
      role: enforces
      invariants: [single-declaration.ref-is-legacy-alias]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/PageAnalyzer.cs
        member: PageAnalyzer.Validate
      role: enforces
      invariants: [single-declaration.missing-card-from-layout-is-error]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/SectionAnalyzer.cs
        member: SectionAnalyzer.Validate
      role: enforces
      invariants: [single-declaration.missing-card-from-layout-is-error]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DashboardValidator.cs
        member: DashboardValidator.Validate
      role: subject
      invariants: [single-declaration.one-declaration-per-id]
---

**Устарело:** `.dashlayout` заменён модулем `module layout` (`presentation/layout/dashlayout-include`). Решение не внедрено целиком: `ref` остаётся рабочим синонимом, `LayoutRef` ещё в модели.

## Места объявления

| Kind | Declaration site | Identifier |
|------|------------------|------------|
| filter | `filter …` в report | filter name (`usage_date`) |
| card | `card <id> …` | card id |
| diagram (file) | `module diagram <id>` | diagram id |
| diagram (inline) | `diagram <kind> { … }` на card | anonymous; interior token `diagram` (`presentation/card-interior/layout-board`) |

## Board содержит только canonical ids

Примеры ниже — в синтаксисе на момент решения; действующая форма — см.
`presentation/layout/dashlayout-include` и `language/document/modules-using-import`.

```text
# tab board — card ids
[ stakeholder_peak_by_app  stakeholder_utilization ]
[ stakeholder_peak_apps ]

# toolbar — filter names
[ usage_date  user_name  app_name ]

# card interior
layout {
  [ events_top ]
  [ demo_events_detail_table ]
}
```

Нет `SLOT = …`, нет `entities { }`, нет второго registry. Короткая сетка — выбор id при объявлении
(`card peak_apps …`), не alias layer:

```text
card peak_apps as "№2 …" { … }    # id короткий — layout [ peak_apps ]
```

Длинный product id (`stakeholder_peak_apps`) — тоже ok, если layout читаем.

## Export / embed — без `exports { }`

Export parent — семантика `filters { }` / `standalone { }`
(`language/document/authoring-layers`), не отдельный registry. Optional follow-up: modifier
`export` на строке filter — одно declaration site:

```text
filter date period_start … export
```

Non-goal: `exports { usage_date, … }` как второй список id.

## Пример: stakeholder tab (canonical ids in layout)

`layouts/stakeholder-grid.dashlayout`:

```text
@layout stakeholder_grid
scope tab

[ stakeholder_peak_by_app  stakeholder_utilization ]
[ stakeholder_peak_apps ]
[ stakeholder_peak_apps_period ]
[ stakeholder_idle ]
```

`demo-stakeholder.dashspec` (fragment):

```text
report {
  filter date usage_date on usage_date as "Дата отчёта" default -7d..today
  …
  card stakeholder_peak_by_app as "№1 …" {
    diagram demo_stakeholder_peak_by_app_bar
    datasource view demo.v_peak_concurrent_by_period
    bind period_grain, period_start, app_name
  }
  card stakeholder_peak_apps as "№2 …" { … }
}
```

## Пример: short-id profile (same rule, shorter board)

```text
card peak_by_app as "№1 …" { … }
card peak_apps as "№2 …" { … }
```

```text
[ peak_by_app  util ]
[ peak_apps ]
```

Один id — одно объявление; layout не вводит новых имён.

**Изменено по коду (отдельного решения нет).** Было: объявленная карточка или фильтр, требуемые
board, но отсутствующие в layout, — warning (lint), не error. Стало: карточка, отсутствующая в
board вкладки или страницы, — ошибка при загрузке документа (`SectionAnalyzer.Validate`,
`PageAnalyzer.Validate`, сообщение «layout board omits cards»); для фильтра, отсутствующего в
toolbar board, ни ошибки, ни предупреждения нет (`ToolbarAnalyzer.Validate` проверяет только
повтор `ref`).

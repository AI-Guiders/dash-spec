---
type: ADR
schema_version: 2
title: "Структурированный card и report как composition"
description: >-
  Цельность модуля достигается структурой внутри `card` (подблоки `data` / `view` / `layout` /
  `chrome`) и ролью `report` как сцены, без новых корневых блоков и без нового IR-типа.
status: draft
implementation: >-
  В старом документе статус Proposed. На момент переезда реализованы подблоки `view`, `layout`
  (с `place`), `chrome`, а также `override for <diagram_id>` и `overrides` (`CardParser`,
  `CardDiagramOverrideParser`); тест `Parse_structured_card_with_override_for`. Подблок
  `data … end data` с `datasource` и `bind` не найден: в `CardParser` нет ключа `datasource`,
  `bind` — sibling на уровне card, а `data` в коде — проводка потока (`data flow { … }`).
  Плоский card остаётся рабочим синтаксисом; lint «deprecated → error» для него не найден.
  Миграция demo-спек на structured card задумана по мере правок.
language: ru-RU
tags: [dashspec, adr, language]

dod:
  domain: language
  object: card
  decision: structured-card-and-report-composition

boundaries:
  why: >-
    Обсуждение цельности синтаксиса выявило разрыв: реестр, сцена UI и поведение читаются как
    три несвязанных слоя. Предлагались блоки `definitions { }`, `composition { }` и keyword
    `panel` как замена `card`. Принято: цельность через структуру внутри `card` (`data` /
    `view` / `layout`) и роль `report` как сцены; IR и Host — без изменений (`CardDefinition`).
  when: >-
    Применяется к канонической структуре `card` (вложенные подблоки) и к роли `report` как
    сцены модуля. Явно не делается: `definitions { }`, `composition { }`, `panel`; `scope =` на
    сущностях; новый IR-тип вместо `CardDefinition`.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Card/**
      - tests/DashSpec.Core.Tests/StructuredSyntaxTests.cs
    exclude: []

decision:
  what: >-
    Три слоя модуля без новых корней: конверт (`runtime`, `configuration`, `wiring`,
    `!include` — инфра, diagram и layout как файлы), реестр filter (`filters` —
    `presentation/filter/scopes-and-toolbar-grouping`), сцена (`report`: toolbar, pages,
    cards). `report` и есть composition; отдельный keyword не нужен. Канонический card —
    вложенные подблоки, не плоский список директив: `data` (`datasource`, `bind` — id из
    `filters`), `view` (`diagram <id>`; `legend`, если не в diagram), `layout` (`place` на page
    grid; bracket board для filter↔diagram внутри card), `chrome` (`bound_filters`, extension
    blocks). Обязательны `data` и `view`; `layout` и `chrome` опциональны. `transform series`
    не в `view`: лимит серий (`max`, `other`) — свойство diagram (блок `series` в
    `.dashdiagram`), дефолт для всех card с этим chart; на card в `view` только ссылка; card
    `transform series` (legacy) — редкий override, deprecated → `override for <diagram_id>`.
    Card меняет только дельту с явным id цели: «для кого» = id diagram preset / include, не имя
    фрагмента (`series`, `legend` — это что меняем внутри). Два равноправных способа: inline у
    ссылки (`diagram <id>` + body) и отдельный блок `overrides` / `override for <id>`; merge:
    diagram file → inline `diagram <id>` body → `override for <id>`. Поведение — siblings
    внутри `card`: `when`, `on click`, `filters` (видимость локальных filter), `limits`,
    `overrides` / `override for <id>`. Один паттерн для filter · diagram · card: что → как
    выглядит → (для chart) лимит серий → где на сцене. Legacy-плоский card парсится в
    migration window с lint «deprecated → error» и desugar в тот же `CardDefinition`. Keyword
    `panel` не вводится.
  trade_off: >-
    На время миграции в языке живут две формы card: структурированный канон и плоский legacy-вид,
    который разбирается в migration window (lint «deprecated → error») и раскладывается в тот же
    `CardDefinition`.

alternatives:
  - id: root-definitions-composition-blocks
    option: Корневые блоки `definitions { }` / `composition { }`.
    why: Лишние контейнеры.
  - id: panel-keyword
    option: Keyword `panel` вместо `card`.
    why: Не несёт новой семантики для Host; дублирует `card`.

invariants:
  - id: structured-card.no-new-root-blocks
    rule: >-
      Корневых `definitions { }` и `composition { }` нет; composition — это `report`; keyword
      `panel` не вводится.
    enforcement: manual
  - id: structured-card.sub-blocks-data-view-required
    rule: >-
      Канонический card состоит из подблоков `data`, `view`, `layout`, `chrome`; обязательны
      `data` и `view`, `layout` и `chrome` опциональны.
    enforcement: manual
  - id: structured-card.same-card-definition
    rule: >-
      Структурированный card разбирается в существующий `CardDefinition`; новый IR-тип не
      вводится, Host не меняется.
    enforcement: test
  - id: structured-card.series-in-diagram
    rule: >-
      Лимит серий (`max`, `other`) живёт в блоке `series` diagram-файла; card `transform series`
      deprecated и заменяется на `override for <diagram_id>`.
    enforcement: manual
  - id: structured-card.override-target-must-match-view
    rule: >-
      `for <id>` совпадает с diagram, на который ссылается `view` (lint); при
      `diagram ref <slot> <preset_id>` в `for` указывается preset id, а не slot.
    enforcement: manual
  - id: structured-card.override-merge-order
    rule: >-
      Merge: diagram file → inline `diagram <id>` body → `override for <id>`; `view` без
      override — только `diagram <id>`.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/document/authoring-layers
    kind: complements
  - target: presentation/filter/scopes-and-toolbar-grouping
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardParser.fs
        member: CardParser
      role: enforces
      invariants:
        - structured-card.no-new-root-blocks
        - structured-card.sub-blocks-data-view-required
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardTypes.fs
        member: CardDefinition
      role: subject
      invariants: [structured-card.same-card-definition]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardChromeParser.fs
        member: CardChromeParser
      role: subject
      invariants: [structured-card.sub-blocks-data-view-required]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardDiagramOverrideParser.fs
        member: CardDiagramOverrideParser.parseOverridesBlock
      role: enforces
      invariants:
        - structured-card.override-target-must-match-view
        - structured-card.override-merge-order
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardDiagramOverrideParser.fs
        member: CardDiagramOverrideParser.tryParseDiagramInlineBody
      role: enforces
      invariants: [structured-card.override-merge-order]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/StructuredSyntaxTests.cs
        member: Parse_structured_card_with_override_for
      role: enforces
      invariants:
        - structured-card.same-card-definition
        - structured-card.override-merge-order
---

## Канонический `card`

```text
card stakeholder_peak_by_app
  title = "Пик одновременности по ПО"

  data
    datasource view demo.v_peak_concurrent_by_period
    bind period_grain, period_start, app_name
  end data

  view
    diagram demo_stakeholder_peak_by_app_bar
  end view

  layout
    place
      row = 1
      col = 1
      span = 8
    end place
  end layout

  chrome
    bound_filters = hidden
  end chrome
end card
```

| Подблок | Слой (как у filter) | Содержимое |
|---------|---------------------|------------|
| **data** | bind (данные) | `datasource`, `bind` (id из `filters`) |
| **view** | ссылка на chart | `diagram` (id); `legend` — если не в diagram |
| **layout** | геометрия | `place` на page grid; bracket board для filter↔diagram внутри card |
| **chrome** | оболочка | `bound_filters`, extension blocks (`views`, …) |

**Не в `view`:** `transform series` — параметр **diagram** (блок `series` в `.dashdiagram`).

**Обязательны в каноне:** `data`, `view`. **Опциональны:** `layout`, `chrome`.

### `series` — в diagram, не на card

Лимит серий (`max`, `other`) — свойство **вида графика** (bar/line с `series = app_name`), не
card и не SQL.

**Канон** — в файле `@diagram`:

```text
@diagram demo_stakeholder_peak_by_app_bar
  include presentation "../../presentations/bar-horizontal-320.dashpresentation"

  series
    max = 12
  end series

  bind bar
    category = app_name
    value = peak_concurrent_proxy
    reference = purchased_seats
    order_by = "peak_concurrent_proxy DESC, app_name"
  end bind
  show
    render = chartjs
    orientation = horizontal
    scale_value = integer
  end show
end diagram
```

На card в `view` — **только ссылка**:

```text
view
  diagram demo_stakeholder_peak_by_app_bar
end view
```

| Место | Роль |
|-------|------|
| **diagram `series`** | дефолт для всех card с этим chart |
| **card `transform series`** (legacy) | редкий override; **deprecated** → **`override for <diagram_id>`** |

Миграция demo: перенести `transform series max = N` с card в `.dashdiagram`; если max разный
per card — `override for <id>`.

### Override diagram на card — `for <diagram_id>`

Дефолт живёт в **diagram file** (и presentation presets). Card меняет только дельту — с **явным
id** цели (как в `plugins/viz/render-plugins`: `diagram <id> { … }`).

**«Для кого»** = **id diagram preset / include**, не имя фрагмента (`series`, `legend` — это
*что* меняем внутри).

Два равноправных способа:

**A. Inline у ссылки** (дельта рядом с `diagram`):

```text
view
  diagram demo_stakeholder_peak_by_app_bar
    series
      max = 12
    end series
  end diagram
end view
```

**B. Отдельный блок `overrides`** (все дельты в одном месте; удобно, когда `view` только
ссылки):

```text
view
  diagram demo_stakeholder_peak_by_app_bar
end view

overrides
  for demo_stakeholder_peak_by_app_bar
    series
      max = 12
    end series
  end for
end overrides
```

Синоним одной цели (если override один) — **одно поле inline**, без лишнего `end series`:

```text
override for demo_stakeholder_peak_by_app_bar
  series max = 12
end override
```

Несколько полей — вложенный блок `series` + **один** `end series`, затем `end override`:

```text
override for demo_stakeholder_peak_by_app_bar
  series
    max = 12
    other = "Прочие"
  end series
end override
```

Закрытие: `end series` — только если открывали многострочный `series`; снаружи всегда
`end override` / `end for` / `end overrides`, не второй `end series`.

| Синтаксис | Когда |
|-----------|--------|
| **`diagram <id>` + body** | 1–2 поля; дельта видна сразу у ссылки |
| **`overrides` / `override for <id>`** | несколько полей или несколько diagram на card |
| **`transform series` на card** (legacy) | deprecated → `override for <id>` |

Внутри `for <id>` — те же подблоки, что в diagram file:

| Подблок | Пример |
|---------|--------|
| **`series`** | `max`, `other` |
| **`legend`** | `min`, `max` |
| **`show`** | `height`, `orientation` |
| **bind-поля** | `y = other_column` (редко) |

Правила:

- **`for <id>`** должен совпадать с diagram, на который ссылается `view` (lint).
- При `diagram ref <slot> <preset_id>` в **`for`** — **preset id** (`demo_events_detail_table`),
  не slot.
- Merge: **diagram file → inline `diagram <id>` body → `override for <id>`**
  (`plugins/viz/render-plugins`).
- **`view`** без override — только `diagram <id>` (чистая ссылка).

**Не путать:**

| Блок | Роль |
|------|------|
| **`data.bind`** | какие **filter** в SQL |
| **`override for <diagram_id>`** | дельта **конкретного** chart preset |
| **`filters events_top`** | видимость filter на card |

#### Card-local filter + interior layout

```text
card events_detail
  filters events_top

  data
    datasource view demo.v_events_detail
    bind usage_date, user_name, app_name, events_top
  end data

  view
    diagram ref events_table demo_events_detail_table
  end view

  layout
    [ events_top ]
    [ events_table ]
  end layout
end card
```

- `filters events_top` — **видимость** (виджет на card).
- `layout [ events_top ] [ events_table ]` — **геометрия** filter над diagram.

#### Legacy: плоский card

```text
card x
  diagram …
  datasource …
  bind …
end card
```

Парсится в migration window; lint **deprecated** → error. Desugar в тот же `CardDefinition`.

## Симметрия слоёв (filter · diagram · card)

| Сущность | Данные | Оформление | Shaping / прочее | Геометрия / видимость |
|----------|--------|------------|------------------|------------------------|
| **filter** | `bind` в `filters` | `show` | — | `toolbar` / `page toolbar` / `card filters` |
| **diagram** | `bind` (оси, category, value) | `show` (+ presentation) | **`series`** (max, other) | — |
| **card** | `data` | `view` → ссылка на diagram | — | `layout`; **`override for <id>`** |

Один паттерн: **что → как выглядит → (для chart) лимит серий → где на сцене**.

## Полный пример (stakeholder)

```text
@tab stakeholder

runtime … end runtime
configuration … end configuration
!include "diagrams/stakeholder/*.dashdiagram"

wiring
  use connector sqlserver
  use palette demo_apps
  layout grid
    columns = 12
    gap = 16
  end grid
end wiring

filters
  filter usage_date
    bind date
      column = usage_date
      default = -30d..today
    end bind
    show
      label = "Дата отчёта"
    end show
  end filter
  filter period_grain … end filter
  filter period_start … end filter
end filters

report
  title = "Сводка"

  toolbar
    chrome … end chrome
    usage_date, user_name, app_name
  end toolbar

  page peak_util
    title = "№1 Закупка и утилизация"
    include layout "layouts/stakeholder-page-peak-util.dashlayout"
    toolbar period_grain, period_start, app_name

    card stakeholder_peak_by_app
      title = "Пик одновременности по ПО"
      data … end data
      view … end view
      layout … end layout
      chrome … end chrome
    end card

    card stakeholder_utilization
      …
    end card
  end page

  page multi_app
    derive usage_date from period_start grain period_grain
    phase browse
      card stakeholder_peak_apps_browse
        when user_name empty
        on click … end click
        data … end data
        view … end view
      end card
    end phase
  end page
end report
```

## Миграция

| Было | Стало |
|------|--------|
| `card` + плоские `diagram` / `bind` / `datasource` | `card` + `data` / `view` / `layout` |
| `transform series` на card | `series` в diagram; исключения → **`override for <diagram_id>`** |
| `standalone` | `toolbar` (`presentation/filter/scopes-and-toolbar-grouping`) |
| `panel` (черновик) | **не вводим** |

Парсер: structured card → существующий `CardDefinition`; flat card — compat.

## Открытые вопросы

- Строгий порядок подблоков в card (`data` → `view` → `layout` → `chrome`) или любой
- `legend` в diagram `show` vs отдельно на card `view`
- `bind` / `show` в `.dashdiagram` — миграция с плоского `bar { }` (отдельный этап)
- Имя блока в diagram: `series` (не `transform series`)
- Цель override: **`for <diagram_id>`** (или inline body у `diagram <id>`)
- Внутри: именованные фрагменты (`series`, `legend`, `show`, bind-поля)

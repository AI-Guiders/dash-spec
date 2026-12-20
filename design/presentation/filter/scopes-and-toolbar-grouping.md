---
type: ADR
schema_version: 2
title: "Фильтры — bind, show, видимость и раскладка"
description: >-
  Четыре оси фильтра разведены по разным конструкциям: `bind` — что фильтровать, `show` — как оформить,
  видимость — где в UI показать, `card layout` — как разложить рядом с диаграммой.
status: accepted
implementation: >-
  Реализовано: `FilterParser` — только структурная форма `filter <id>` с блоками `bind` / `show` /
  `place` (kind-first объявление — ошибка разбора; `label` обязателен — `resolveStructuredLabel`;
  начальное значение — блок `defaults`, `default` в `bind` отклоняется), `FilterPlacementAnalyzer`,
  `ToolbarFilterVisibility`, `PageToolbarResolver`, `CardInteriorLayoutCompactor`; в модели документа
  есть `DashboardFilters`, `LocalFilters`, `InteriorBoard`. Рядом существуют табличная форма `filters`
  (`language/block-grammar/filters-pipe-table`) и блок `standalone` (`defaults`, `filter`, `toolbar`).
  Видимость: список `toolbar a, b` остался на уровне отчёта (`ToolbarPlacementParser`); строка
  `toolbar …` внутри `page` и список `filters a, b` на карточке удалены — фильтр на страницу или
  карточку проводится блоком потока (`placement flow`: `filter -> page.<id>` / `card.<id>`; legacy
  `show flow`: `filter -> [toolbar] chrome.page.<id>` / `chrome.card.<id>` —
  `presentation/placement/flow`); блок `filters` на карточке — только `layout` и `apply = manual`
  (`CardParser`). Отдельного теста «`show` обязателен» нет; тест видимости —
  `ToolbarFilterVisibilityTests`.
language: ru-RU
tags: [dashspec, adr, presentation]

dod:
  domain: presentation
  object: filter
  decision: scopes-and-toolbar-grouping

boundaries:
  why: >-
    DSL фильтров наслоился: объявление (`filter …`), видимость (`toolbar`, `page toolbar`,
    `card filters`), раскладка (`card layout`), привязка к запросу (`bind` на card). Автор видит один и
    тот же id в нескольких местах и не понимает, что к чему относится. Термин placement использовался
    неоднозначно: список `usage_date, user_name` на toolbar — это членство и порядок на панели отчёта, не
    геометрия относительно диаграммы; `card layout [ filter ] [ diagram ]` — раскладка виджета фильтра и
    диаграммы внутри карточки. Цель — разделить что фильтровать, как показать, где показать в UI и как
    разложить рядом с диаграммой, по аналогии с `diagram` + `presentation`.
  when: >-
    Применяется к объявлениям фильтров, тулбарам отчёта и страницы, локальным фильтрам карточки и раскладке
    внутри карточки. Явно не делается: `scope = toolbar` на каждом filter; слияние `bind` card с блоком
    `bind` внутри filter; `.dashfilter`-файл в v1; тела filter внутри `toolbar` (только ссылки).
    Переиспользуемый `show` (`include show`) в v1 не вводится — отложено до появления ≥2 отчётов с
    одинаковым `show`.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Filter/FilterParser.fs
      - src/DashSpec.Modeling.Parse/Filter/FilterTypes.fs
      - src/DashSpec.Execution.Runtime/FilterPlacementAnalyzer.cs
      - src/DashSpec.Execution.Runtime/ToolbarFilterVisibility.cs
      - src/DashSpec.Execution.Runtime/PageToolbarResolver.cs
      - src/DashSpec.Execution.Runtime/CardInteriorLayoutCompactor.cs
      - tests/DashSpec.Core.Tests/ToolbarFilterVisibilityTests.cs
    exclude: []

decision:
  what: >-
    Фильтр описывается четырьмя осями и одной связью. bind (данные): `filter` → `bind date` / `bind field` /
    `bind top` — только данные: `column`, `grain_filter`, `single`, `min`/`max`, вложенный `labels` для
    grain (начальное значение — не в `bind`, а в блоке `defaults`, `filter.<id>.<property>`); вид — в
    `bind <kind>`. show (оформление): `label`, `widget`, `density`, `bind_scope`, `apply`, опционально
    `ref` для board; в структурной форме блок `show` обязателен (нужен `label`). Видимость: `toolbar …` на
    панели отчёта; на странице и карточке — блок потока внутри них (`placement flow`: `filter ->
    page.<id>` / `card.<id>`; legacy `show flow`: `filter -> [toolbar] chrome.page.<id>` /
    `chrome.card.<id>`, `presentation/placement/flow`) — списки ссылок по имени на записи реестра
    `filters`, без дублирования column/label/default; `filters` —
    единственное место объявлений, тела filter в `toolbar` не вкладываются; `toolbar` = chrome + список
    ссылок. Раскладка: только `card layout [ … ] [ … ]` внутри карточки; без него — поведение Host по
    умолчанию (filter сверху, diagram ниже); это единственный spatial placement filter ↔ diagram.
    Привязка к card — `card … bind usage_date, app_name`: какие значения фильтров идут в SQL карточки.
    Слово place для toolbar-списка не используется; для геометрии внутри card — только `layout`;
    toolbar-фильтры не привязаны геометрически к диаграмме — панель над карточками. Каждому filter из
    `bind` card нужна валидная видимость (toolbar / page toolbar / card filters / host) — проверяет
    `FilterPlacementAnalyzer`. Окно миграции: `standalone { … }` → `toolbar { chrome …; id, id }` +
    объявления в `filters`; `filter date x on col as "Label" …` → `filter x` + `bind` + `show`;
    `filters dashboard { a, b }` → `toolbar a, b`; «placement» в смысле toolbar-списка → видимость,
    «placement» filter у diagram → `card layout`; `standalone` и `as` на filter — warning → error
    (сейчас kind-first форма `filter date x …` — ошибка разбора, `FilterParser.parse`).
  trade_off: ""

alternatives:
  - id: filter.one-line-shorthand
    option: 'Однострочный shorthand: `filter date usage_date on usage_date label "Дата отчёта" default -30d..today`'
    why: >-
      Смешивает bind + show + kind. Не канон; допустим временно как deprecated sugar.

invariants:
  - id: filter.bind-data-only
    rule: >-
      `bind` несёт только данные (`column`, `grain_filter`, `single`, `min`/`max`, `labels`); начальное
      значение фильтра — не в `bind`, а в блоке `defaults` (`filter.<id>.<property>`); вид фильтра — в
      `bind <kind>`.
    enforcement: manual
  - id: filter.show-ui-only
    rule: >-
      `show` несёт только оформление: `label`, `widget`, `density`, `bind_scope`, `apply`, опционально
      `ref` для board.
    enforcement: manual
  - id: filter.show-required-for-field-and-date
    rule: >-
      В структурной форме (`filter <id> … end filter`) блок `show` обязателен для field/date/top — нужен
      `label`; в таблице `filters` подпись — колонка `label`.
    enforcement: manual
  - id: filter.filters-registry-single-place
    rule: >-
      Все объявления фильтров живут в блоке `filters`; `toolbar` содержит только chrome и список ссылок.
    enforcement: manual
  - id: filter.visibility-by-reference
    rule: >-
      Списки видимости (`usage_date, user_name`) — ссылки по имени на записи реестра `filters`, без
      дублирования column/label/default.
    enforcement: manual
  - id: filter.bound-filter-has-valid-visibility
    rule: >-
      Каждый filter из `bind` card имеет валидную видимость (toolbar / page toolbar / card filters / host).
    enforcement: manual
  - id: filter.page-toolbar-intersects-bound-filters
    rule: >-
      Host пересекает `page … toolbar` с фильтрами, которые реально `bind` на карточках страницы.
    enforcement: test
  - id: filter.layout-only-in-card
    rule: >-
      Геометрия filter ↔ diagram задаётся только `card layout`; toolbar-фильтры геометрически к диаграмме
      не привязаны.
    enforcement: manual
  - id: filter.no-placement-term-for-toolbar-list
    rule: >-
      Документация не называет toolbar-список «placement относительно диаграммы».
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/toolbar/spec-ergonomics
    kind: complements
  - target: presentation/layout/card-ref-and-layout-board
    kind: complements
  - target: presentation/layout/toolbar-ref-and-layout-board
    kind: complements
  - target: language/document/authoring-layers
    kind: complements
  - target: language/card/display-vocabulary-no-as
    kind: complements
  - target: presentation/filter/page-toolbar-line
    kind: complements
  - target: presentation/placement/flow
    kind: extends
  - target: language/block-grammar/filters-pipe-table
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Filter/FilterParser.fs
        member: FilterParser.parseStructuredBindBlock
      role: enforces
      invariants: [filter.bind-data-only]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Filter/FilterParser.fs
        member: FilterParser.parse
      role: enforces
      invariants: [filter.show-required-for-field-and-date]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Filter/FilterTypes.fs
        member: FilterDefinition
      role: subject
      invariants: [filter.filters-registry-single-place]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/FilterPlacementAnalyzer.cs
        member: FilterPlacementAnalyzer.Validate
      role: enforces
      invariants: [filter.bound-filter-has-valid-visibility]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ToolbarFilterVisibility.cs
        member: ToolbarFilterVisibility.ResolveVisibleFilters
      role: enforces
      invariants: [filter.page-toolbar-intersects-bound-filters]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/PageToolbarResolver.cs
        member: PageToolbarResolver.ResolveActiveToolbarBoard
      role: subject
      invariants: [filter.visibility-by-reference]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardInteriorLayoutCompactor.cs
        member: CardInteriorLayoutCompactor
      role: enforces
      invariants: [filter.layout-only-in-card]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ToolbarFilterVisibilityTests.cs
        member: Page_toolbar_chart_top_visible_not_on_card_local_filters
      role: enforces
      invariants: [filter.page-toolbar-intersects-bound-filters]
---

## Четыре оси (терминология)

| Ось | Вопрос | Конструкция в spec | IR / runtime |
|-----|--------|-------------------|--------------|
| **bind** (данные) | Что фильтровать? Колонка, default, grain? | `filter` → `bind date` / `bind field` / `bind top` | `FilterDefinition` (kind, column, default, …) |
| **show** (оформление) | Как подписать? Какой виджет? | `filter` → `show` | label, widget, ref (`presentation/layout/toolbar-ref-and-layout-board`) |
| **видимость** | Где в иерархии UI показать виджет? | `toolbar …`, `page … toolbar …`, `card filters …` | `DashboardFilters`, page toolbar, `LocalFilters` |
| **раскладка** | Где **относительно диаграммы** внутри card? | `card layout [ … ] [ … ]` | `InteriorBoard`, `CardInteriorLayoutCompactor` |

Пятая связь — **потребитель запроса** (не путать с `bind` внутри filter):

| Ось | Вопрос | Конструкция |
|-----|--------|-------------|
| **привязка к card** | Какие значения фильтров идут в SQL карточки? | `card … bind usage_date, app_name` |

**Не используем** слово *place* для toolbar-списка. Для геометрии внутри card — только **`layout`** (как в
`presentation/layout/card-ref-and-layout-board`).

Связь id → объявление: списки видимости (`usage_date, user_name`) — **ссылки по имени** на записи в реестре
`filters`, без дублирования column/label/default.

## Объявление filter — только структурный блок

Один id фильтра; два подблока (как `diagram` + `include presentation`):

Примеры ниже — в синтаксисе на момент решения; действующая форма — см.
`presentation/placement/flow` и `language/block-grammar/filters-pipe-table`. Сейчас: начальное значение
фильтра — не `default` в `bind`, а блок `defaults` (`filter.<id>.<property>`, `FilterParser`); строка
`toolbar a, b` внутри `page` и список `filters a, b` на карточке удалены — фильтр на страницу или
карточку проводится блоком потока (`CardParser`, `DocumentProjector.parsePageBlock`); ключа `datasource`
на карточке нет — строки приходят из `data flow { … }` или карточного пресета (`use <card-preset>`).
Действующий образец — тест `Parse_page_toolbar_and_derive` (`tests/DashSpec.Core.Tests/EndSyntaxTests.cs`):

```text
report
  standalone
    defaults
      filter.usage_date.range = -7d..today
      filter.period_start.range = today..today
    end defaults
    filter usage_date
      bind date
        column = usage_date
      end bind
      show
        label = "Дата"
      end show
    end filter
    filter period_start
      bind date
        column = period_start
      end bind
      show
        label = "Период"
      end show
    end filter
    toolbar usage_date, period_start
  end standalone

  page p
    show flow
      usage_date -> [toolbar] chrome.page.p
    end show flow
    card c as "C"
      diagram bar
        category = x
        value = y
      end bar
      data flow { fixture_src [rows] -> [rows] __diagram__ }
      bind
        usage_date
      end bind
    end card
  end page
```

Пример на момент решения:

```text
filter usage_date
  bind date
    column = usage_date
    default = -30d..today
  end bind
  show
    label = "Дата отчёта"
  end show
end filter

filter user_name
  bind field
    column = demo.v_events_detail.user_sam
  end bind
  show
    label = "Пользователь"
    widget = combobox
  end show
end filter

filter events_top
  bind top
    default = 200
  end bind
  show
    label = "Строк (TOP)"
  end show
end filter
```

Сложный date:

```text
filter period_start
  bind date
    column = period_start
    default = today
    grain_filter = period_grain
    labels
      day = "День"
      month = "Месяц"
      year = "Год"
    end labels
  end bind
  show
    label = "Период"
    widget = day
    ref = period_start
  end show
end filter
```

Lint v1: **`widget`** — в `show`; **default / grain** — в `bind`.

## Реестр и видимость

### `filters` — единственное место объявлений

Все `filter … bind … show …` живут в блоке **`filters`**. Тела filter **не** вкладываются в `toolbar`.

```text
filters
  filter usage_date … end filter
  filter user_name … end filter
  filter app_name … end filter
  filter period_grain … end filter
  filter period_start … end filter
end filters
```

### `toolbar` — chrome + список ссылок (видимость на панели отчёта)

```text
toolbar
  chrome
    layout = bar
    sticky = line
    apply = auto
    debounce_ms = 400
  end chrome

  usage_date, user_name, app_name
end toolbar
```

- Строка `usage_date, user_name, app_name` — **не данные**, а **какие id из реестра показать** на общей
  панели и **в каком порядке**.
- Board `[ D P G ]` — тот же смысл, плюс сетка (`presentation/layout/toolbar-ref-and-layout-board`); токены —
  id или `ref` из `show`.
- Toolbar-фильтры **не привязаны геометрически к диаграмме** — панель над карточками. Связь с chart только
  через **`bind` на card**.

### `page … toolbar` — видимость на странице

```text
page peak_util
  toolbar period_grain, period_start, app_name
  …
end page
```

Подмножество реестра для активной страницы (`presentation/filter/page-toolbar-line`).

### `card filters` — видимость на карточке

```text
card events_detail
  filters events_top
  …
end card
```

Filter объявлен в `filters`, но виджет рисуется **на карточке** (типично `top`).

## Раскладка относительно диаграммы — только `card layout`

Когда filter локальный у card, геометрия задаётся **внутри card**:

```text
card events_detail
  filters events_top
  diagram ref events_table demo_events_detail_table
  datasource view demo.v_events_detail
  bind usage_date, user_name, app_name, events_top
  layout
    [ events_top ]
    [ events_table ]
  end layout
end card
```

| Строка board | Слот | Строка сетки |
|--------------|------|--------------|
| `[ events_top ]` | виджет TOP | 1 |
| `[ events_table ]` | диаграмма (diagram ref) | 2 |

`CardInteriorLayoutCompactor` мапит токены на row/col/span **внутри карточки**.

## Полный пример (stakeholder)

```text
report
  title = "Сводка"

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
    filter app_name … end filter
    filter user_name … end filter
    filter period_grain … end filter
    filter period_start … end filter
  end filters

  toolbar
    chrome … end chrome
    usage_date, user_name, app_name
  end toolbar

  page peak_util
    toolbar period_grain, period_start, app_name
    card stakeholder_peak_by_app
      bind period_grain, period_start, app_name
      diagram …
    end card
  end page
end report
```

| id | bind (данные) | show | видимость | раскладка | SQL card |
|----|---------------|------|-----------|-----------|----------|
| usage_date | date, default | label | toolbar | — | на других page |
| period_grain | field | combobox | page toolbar | — | peak_util cards |
| events_top | top | label | card filters | card layout row 1 | events_detail |

## Замены (migration window)

| Было | Стало |
|------|--------|
| `standalone { … }` | `toolbar { chrome …; id, id }` + объявления в `filters` |
| `filter date x on col as "Label" …` | `filter x` + `bind` + `show` |
| `filters dashboard { a, b }` | `toolbar a, b` |
| «placement» в смысле toolbar-списка | **видимость** (список ссылок) |
| «placement» filter у diagram | **`card layout`** |

---
type: ADR
schema_version: 2
title: "Display vocabulary — remove `as`"
description: >-
  Один токен `as` размазан на четыре роли; словарь сжимается до `title`, `label`, `message` и
  отдельной фразы `show` — размещение строки задаёт блок, а не ключевое слово.
status: draft
implementation: >-
  Предложение, принято частично. В коде: `title` парсится у карточки (`title = "…"`, причём карточка
  обязана иметь заголовок — `CardParser`: «Card requires title (title = "…" or card.<id> in module
  texts)») и у записи каталога (`CatalogParser`); `label` — у фильтра. `as` по-прежнему принимается
  (`CardParser.fs`, `FilterParser.fs` — в том числе `column as "…"` у field-фильтров, — и
  `CatalogParser.fs`); в IR подписи bindings хранятся с суффиксом `_as` (`tooltip_as` в
  `DiagramParser.fs`), переименования в `{key}_label` нет; у `on click` парсится только легаси-форма
  `show below as list|plain|kv from tooltip|cell` (`CardClickParser.parseShowEffect`: размещение только
  `below`), целевая грамматика `show below list data from tooltip` не реализована; ключ `message` у
  `gate` в парсере не найден. Тест `Parse_filter_column_as_label`
  (tests/DashSpec.Core.Tests/FilterParserTests.cs) закрепляет легаси-форму `column as "label"`.
  Механическая переписка демо `docs/dashspec/` задумана отдельным PR после парсера. Текст ниже —
  предложение; чем оно отличается от кода, сказано в этом поле.
language: ru-RU
tags: [dashspec, adr, card]

dod:
  domain: language
  object: card
  decision: display-vocabulary-no-as

boundaries:
  why: >-
    `as` пришёл из PlantUML как alias (`participant "Name" as A`). В DashSpec им размазали:
    catalog / tab / card / page titles; column и filter labels; gate messages; effect formats
    (`show below as list`). Один токен — разные роли; один и тот же title («№1 …») дублируется на
    entry → report → page → card. Автор не видит, какая строка где в UI. Explicit > implicit:
    layer задаёт тип блока, не отдельное ключевое слово на каждый synonym (`heading` / `caption` /
    …). PlantUML `as` — это alias диаграммы; DashSpec не рисует одну static diagram, поэтому `as`
    не переносится: display — это явные свойства на блоках.
  when: >-
    Применяется к отображаемым строкам: имена именованных сущностей, подписи полей данных, тексты
    empty-state у `gate` и фраза `show` у `on click`. Parse error на `… as "…"` — после migration
    window. Не входит: rename `id` сущностей; `title` на diagram kinds (там используется `label`
    на bindings); i18n / locale keys.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Card/CardParser.fs
      - src/DashSpec.Modeling.Parse/Card/CardClickParser.fs
      - src/DashSpec.Modeling.Parse/Filter/FilterParser.fs
      - src/DashSpec.Modeling.Parse/Filter/FilterTypes.fs
      - src/DashSpec.Modeling.Parse/Catalog/CatalogParser.fs
      - src/DashSpec.Modeling.Parse/BlockGrammar.fs
    exclude: []

decision:
  what: >-
    Удалить `as` из grammar (parse error на `… as "…"` после migration window; не alias-сахар).
    Словарь — три property-ключа и одна фраза: `title` — human name именованной сущности (`group`,
    `entry`, `tab`, `report`, `page`, `card`); `label` — подпись поля данных (`filter`, bindings
    осей/колонок диаграммы); `message` — текст empty-state / placeholder у `gate`; `show` —
    отдельная grammar у `on click`
    (`presentation/card-click/bounded-interactions`), без meta-key `format` / `as`. Нет `heading`,
    `caption`, `as`, `format`. `title` — одно слово, размещение задаёт блок-контейнер: `group` →
    секция каталога-пикера; `entry` → пункт пикера + заголовок отчёта по умолчанию; `tab` → подпись
    вкладки (embed / `@dashboard`); `report` → заголовок страницы (необязательный override);
    `page` → подпункты навигации под tab; `card` → chrome карточки (необязательно). Prod-конвенция
    1:1: `title` только на `entry`; внутренние `@tab` / `page` / `card` берут `id = entry id` и
    `title` не пишут; header и пикер — из entry, без второго заголовка карточки. Embed / dev soak
    (`@dashboard` + `tab { dashspec … }`): `tab { title = "…" }`; cards may set `title` when
    id ≠ entry. `label` — только для полей данных: `label = "…"` в блоке фильтра (shorthand без
    блока — optional v1.1); в диаграмме — `{key}_label` в properties (rename from `{key}_as`).
    IR: `CatalogEntryDefinition.Title` ← `entry { title = … }`; `CardDefinition.Title` ←
    `card { title = … }` (optional); `FilterDefinition.Label` ← `label =` only; alias `x_as`
    deprecated one release. `show` заменяет `show below as list`: грамматика
    `show <placement> <variant> data from <source> [copy]`, placement — `below` (implemented),
    `above`, `left`, `right` (parse + host follow-up), variant — `list`, `kv`, `plain`, source —
    `tooltip`, `cell`; `data from` — что показать, `set … from x` — куда записать filter (разные
    конструкции); placement — якорь тела карточки относительно viz slot (diagram + legend), не
    clicked cell; cell-adjacent hover = inspect
    (`presentation/tooltip/inspect-tooltip-presentation-split`). Допустима блочная форма
    (optional sugar).
  trade_off: ""

alternatives: []

invariants:
  - id: display-vocabulary.no-as-keyword
    rule: >-
      `as` удалён из grammar; после migration window `… as "…"` — parse error.
    enforcement: manual
  - id: display-vocabulary.title-label-message-only
    rule: >-
      Словарь — только `title`, `label`, `message` (плюс фраза `show`); нет `heading`, `caption`,
      `as`, `format`.
    enforcement: manual
  - id: display-vocabulary.title-on-entry-only-in-prod
    rule: >-
      В prod-спеке `title` ставится только на `entry`; внутренние `@tab` / `page` / `card`
      используют `id = entry id` и `title` опускают.
    enforcement: manual
  - id: display-vocabulary.label-for-data-fields-only
    rule: >-
      `label` — подпись поля данных (filter, bindings осей/колонок); в IR bindings — `{key}_label`.
    enforcement: manual
  - id: display-vocabulary.show-placement-variant-source
    rule: >-
      `show <placement> <variant> data from <source> [copy]`; `data from` — что показать,
      `set … from` — куда записать filter.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/diagram/column-as
    kind: complements
  - target: host/catalog/dashcatalog
    kind: complements
  - target: language/document/authoring-layers
    kind: complements
  - target: presentation/card-click/bounded-interactions
    kind: complements
  - target: language/report/scale-pages-gates-and-suites
    kind: complements
  - target: presentation/tooltip/inspect-tooltip-presentation-split
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardParser.fs
        member: CardParser
      role: subject
      invariants:
        - display-vocabulary.no-as-keyword
        - display-vocabulary.title-label-message-only
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Filter/FilterParser.fs
        member: FilterParser
      role: subject
      invariants:
        - display-vocabulary.no-as-keyword
        - display-vocabulary.label-for-data-fields-only
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Filter/FilterTypes.fs
        member: FilterDefinition
      role: subject
      invariants: [display-vocabulary.label-for-data-fields-only]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Catalog/CatalogParser.fs
        member: CatalogParser
      role: subject
      invariants:
        - display-vocabulary.no-as-keyword
        - display-vocabulary.title-on-entry-only-in-prod
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Catalog/CatalogParser.fs
        member: CatalogEntryDefinition
      role: subject
      invariants: [display-vocabulary.title-label-message-only]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/BlockGrammar.fs
        member: BlockGrammar
      role: subject
      invariants: [display-vocabulary.label-for-data-fields-only]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardClickParser.fs
        member: parseShowEffect
      role: subject
      invariants: [display-vocabulary.show-placement-variant-source]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FilterParserTests.cs
        member: Parse_filter_column_as_label
      role: exception
      invariants: [display-vocabulary.no-as-keyword]
---

Ниже — предложение целиком (статус `draft`); что из него уже есть в коде, перечислено в поле
`implementation` в шапке.

## Vocabulary (3 property keys + show phrase)

| Key | Applies to | Meaning |
|-----|------------|---------|
| **`title`** | `group`, `entry`, `tab`, `report`, `page`, `card` | human name **именованной сущности** |
| **`label`** | `filter`, diagram axis/column binding | подпись **поля данных** |
| **`message`** | `gate` | текст empty-state / placeholder |

**`show`** — отдельная grammar у `on click` (`presentation/card-click/bounded-interactions`), без
meta-key `format` / `as`.

## `title` — one word, block defines placement

Host maps by **container block**:

| Block | `title` in UI |
|-------|----------------|
| `group` | catalog picker section |
| `entry` | catalog picker item + default report header |
| `tab` | tab label (embed / `@dashboard`) |
| `report` | page header (optional override) |
| `page` | sub-nav under tab |
| `card` | card chrome (optional) |

```text
group stakeholder {
  title = "Заказчик"

  entry peak_by_app {
    title = "№1 Пик одновременности по ПО"
    dashspec = "demo-stakeholder-peak-by-app.dashspec"
  }
}

@tab peak_by_app {
  report {
    page default {
      card peak_by_app {
        diagram demo_stakeholder_peak_by_app_bar
        bind period_grain, period_start, app_name
      }
    }
  }
}
```

### Prod 1:1 entry convention

Standalone catalog entry:

- **`title` only on `entry`** (canonical product name);
- inner `@tab` / `page` / `card` **id = entry id**, **`title` omitted**;
- Host: header + picker from entry; card chrome без второго заголовка.

Embed / dev soak (`@dashboard` + `tab { dashspec … }`): `tab { title = "…" }`; cards may set `title`
when id ≠ entry.

## `label` — data fields only

```text
filter date usage_date {
  column = usage_date
  label = "Дата отчёта"
  default = -7d..today
}

filter top events_top {
  label = "Строк (TOP)"
  default = 200
}

diagram heatmap {
  x = usage_date
  x_label = "День"
  y = user_sam
  y_label = "Пользователь"
  value = peak_concurrent_apps
  value_label = "Разных ПО"
  tooltip = peak_apps
  tooltip_label = "Состав в пике"
}
```

Shorthand (optional v1.1): `filter date usage_date on usage_date label "Дата"` — без block.

## `message` — gate

```text
card user_day_heatmap {
  gate requires user_name {
    message = "Выберите пользователя или кликните bar выше"
  }
  diagram …
}
```

```text
gate when user_name.empty   # no message — browse card simply hidden when set
```

## `show` — placement + variant (not `format`)

Replaces `show below as list`. Grammar:

```text
show <placement> <variant> data from <source> [copy]
```

| Slot | Whitelist v1 | Notes |
|------|--------------|-------|
| **placement** | `below` | **implemented** |
| **placement** | `above`, `left`, `right` | parse + host follow-up (`presentation/card-click/bounded-interactions`) |
| **variant** | `list`, `kv`, `plain` | shape of detail strip |
| **source** | `tooltip`, `cell` | after **`data from`** |
| **copy** | optional | selectable UI |

```text
on click {
  show below list data from tooltip copy
  show right kv data from cell
}
```

Placement — card body anchor относительно **viz slot** (diagram + legend), не clicked cell.

| placement | Meaning |
|-----------|---------|
| `below` / `above` | strip под/над viz (inside card) |
| `left` / `right` | split `[ selection \| viz ]` / `[ viz \| selection ]` |

Cell-adjacent hover = inspect (`presentation/tooltip/inspect-tooltip-presentation-split`).

Block form (optional sugar):

```text
show {
  placement = below
  list data from tooltip copy
}
```

## Migration

| Legacy | Target |
|--------|--------|
| `entry id as "T"` | `entry id { title = "T"; … }` |
| `group id as "T"` | `group id { title = "T"; … }` |
| `tab id as "T"` | `tab id { title = "T"; … }` |
| `card id as "T"` | `card id { title = "T"; … }` or omit (entry owns) |
| `page id as "T"` | `page id { title = "T"; … }` |
| `report "T" { }` | `report { title = "T"; … }` |
| `col as "L"` | `col` + `col_label = "L"` or `label = "L"` in filter block |
| `filter … on col as "L"` | `filter … { column = col; label = "L" }` |
| `gate requires f as "msg"` | `gate requires f { message = "msg" }` |
| `show below as list` | `show below list data from tooltip` |
| `show below as kv` | `show below kv data from cell` |
| `show below list from tooltip` | `show below list data from tooltip` (alias one release) |

---
type: ADR
schema_version: 2
title: "`bind` — единственный список фильтров карточки"
description: >-
  Список фильтров карточки задаётся только `bind`: `where` на card удалён, а компилятор собирает
  условия запроса из `bind` по виду фильтра.
status: accepted
implementation: >-
  Реализовано. Парсер отклоняет `where` на card ошибкой с объяснением замены, `QueryCompiler`
  собирает условия из `bind` (у top-фильтра нет условия в WHERE, у date — параметры `_from` и
  `_to`), тест на отказ legacy-синтаксиса есть; `CardDefinition.WhereTemplate` в коде отсутствует,
  как и требует решение. Примеры ниже оставлены в исходной фигурной форме `card … { }`; в текущих
  тестах карточка записывается `card … end card`.
language: ru-RU
tags: [dashspec, adr, card]

dod:
  domain: language
  object: card
  decision: bind-only-filters

boundaries:
  why: >-
    Ранее карточка дублировала одни и те же имена: `bind usage_date, app_name` и рядом
    `where [[usage_date]] and [[app_name]]`. `where` выглядел как SQL, но компилятор только
    извлекал `[[name]]` и всегда склеивал через `AND`: слово `and` не несло семантики, а колонки и
    операторы жили в `filter …`, не в `where`.
  when: >-
    Применяется к карточке и к списку фильтров, участвующих в её запросе и chips. Объявление
    фильтров не меняется: `filters dashboard { … }` — фильтры в toolbar, `filters { activity_day }`
    на card — виджет только на этой карточке, `bind` — какие из них участвуют в запросе и chips.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Card/CardParser.fs
      - src/DashSpec.Modeling.Parse/Card/CardTypes.fs
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - tests/DashSpec.Core.Tests/DashboardParseTests.cs
    exclude: []

decision:
  what: >-
    На card — только `bind`. `QueryCompiler` для каждого имени в `bind` добавляет условие по виду
    фильтра (таблица ниже); пустое значение фильтра — соответствующий `AND` не добавляется, как
    раньше для optional `[[…]]`. `where` на card удалён: парсер отклоняет legacy-синтаксис с
    понятной ошибкой, а шаблон `where` удалён из IR карточки.
  trade_off: ""

alternatives: []

invariants:
  - id: bind-only.where-rejected-on-card
    rule: >-
      `where` на card не поддерживается: парсер отклоняет его ошибкой, которая объясняет замену —
      список фильтров в `bind`.
    enforcement: test
  - id: bind-only.where-compiled-from-bind
    rule: >-
      Условия запроса карточки компилируются из имён в `bind` по виду фильтра: `date` — диапазон,
      `field` — равенство или `IN`.
    enforcement: manual
  - id: bind-only.top-is-not-a-where-condition
    rule: >-
      `top` попадает в `TOP` / `LIMIT` на `SELECT`, а не в `WHERE`.
    enforcement: manual
  - id: bind-only.empty-filter-skips-condition
    rule: >-
      Пустое значение фильтра не добавляет соответствующее условие.
    enforcement: manual
  - id: bind-only.no-where-template-in-ir
    rule: >-
      В IR карточки нет шаблона `where`.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/sql-dialect/datasource-and-dialect
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardParser.fs
        member: CardParser.onWhere
      role: enforces
      invariants: [bind-only.where-rejected-on-card]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/QueryCompiler.cs
        member: QueryCompiler.AppendBoundFilters
      role: enforces
      invariants: [bind-only.where-compiled-from-bind]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardTypes.fs
        member: CardDefinition
      role: subject
      invariants: [bind-only.no-where-template-in-ir]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DashboardParseTests.cs
        member: Parse_rejects_legacy_where_block
      role: enforces
      invariants: [bind-only.where-rejected-on-card]
---

## Синтаксис

Удалённая форма:

```text
bind usage_date, app_name
where [[usage_date]] and [[app_name]]
```

Решение — на card только `bind`:

```text
card peak as "Peak" {
  bind usage_date, app_name
  diagram demo_peak_concurrent_line
  datasource view demo.v_daily_peak_concurrent_proxy
}
```

Table + top:

```text
card events_detail as "Events" {
  filters { events_top }
  bind app_name, user_name, events_top
  diagram demo_events_detail_table
  datasource view demo.v_events_detail
}
```

## Действия `QueryCompiler` по виду фильтра

| `FilterKind` | Действие |
|--------------|----------|
| `date` | `AND col >= @name_from AND col < upper(@name_to)` |
| `field` | `AND col = @…` или `IN (…)` |
| `top` | `TOP` / `LIMIT` на `SELECT`, **не** в `WHERE` |

Пустое значение фильтра → соответствующий `AND` не добавляется (как раньше для optional `[[…]]`).

## Card-local и dashboard filters

Без изменений:

- `filters dashboard { … }` — фильтры в toolbar
- `filters { activity_day }` на card — виджет только на этой карточке
- `bind` — какие из них участвуют в запросе и chips

Документация: [FILTERS_RU.md](../../../docs/FILTERS_RU.md).

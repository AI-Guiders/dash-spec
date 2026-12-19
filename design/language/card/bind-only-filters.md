---
type: ADR
schema_version: 2
title: "`bind` — единственный список фильтров карточки"
description: >-
  Список фильтров карточки задаётся только `bind`: `where` на card удалён, а компилятор собирает
  условия запроса из `bind` по виду фильтра.
status: accepted
implementation: >-
  Реализовано. `CardParser` отклоняет `where` на card ошибкой «'where' is no longer used — list filters
  in bind …» (src/DashSpec.Modeling.Parse/Card/CardParser.fs), тест `Parse_rejects_legacy_where_block`
  (tests/DashSpec.Core.Tests/DashboardParseTests.cs); `QueryCompiler.AppendBoundFilters` собирает
  условия из `bind` (date — параметры `@<name>_from` / `@<name>_to`, с `grain` — `@<name>_anchor`; field —
  `=` или `IN (…)`; top уходит в лимит SELECT, а не в WHERE); `CardDefinition.WhereTemplate` в коде нет.
  Встроенный список фильтров на card удалён (`CardParser`: «inline filters list removed; use flow:
  filter -> [toolbar] chrome.card.<id>»); блок `filters` на card остаётся только для `layout` и
  `apply = manual`; фильтр только этой карточки объявляется проводкой `filter -> card.<id>` в
  `placement flow` (`presentation/placement/flow`); `filters dashboard { … }` остаётся. Примеры ниже —
  в фигурной форме `card … { }` на момент решения; сейчас карточка записывается `card … end card`
  (`language/block-grammar/labeled-end-closers`).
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
    фильтров не меняется: `filters dashboard { … }` — фильтры в toolbar; виджет только на одной
    карточке — проводка `filter -> card.<id>` в `placement flow` (`presentation/placement/flow`);
    `bind` — какие из них участвуют в запросе и chips.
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
  - target: presentation/placement/flow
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

Примеры ниже — в синтаксисе на момент решения (фигурные скобки, `card peak as "Peak"`); действующая
форма — см. `language/block-grammar/labeled-end-closers`.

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
| `date` | `AND col >= @name_from AND col < upper(@name_to)` (верхняя граница — средствами диалекта, `ISqlDialectBackend.FormatDateRangeUpperExclusive`) |
| `date` с `grain` | `AND col = @name_anchor` (период-якорь по зерну `grain`: `PeriodAnchorResolver.ResolveAnchor`) |
| `field` | `AND col = @…` или `IN (…)` |
| `top` | `TOP` / `LIMIT` на `SELECT`, **не** в `WHERE` |

Пустое значение фильтра → соответствующий `AND` не добавляется (как раньше для optional `[[…]]`).

## Card-local и dashboard filters

Без изменений (кроме записи карточного виджета — строка «Сейчас» ниже):

- `filters dashboard { … }` — фильтры в toolbar
- `filters { activity_day }` на card — виджет только на этой карточке
- `bind` — какие из них участвуют в запросе и chips

Сейчас: встроенный список фильтров на card удалён — `CardParser` отвечает «inline filters list removed; use
flow: filter -> [toolbar] chrome.card.<id>»; блок `filters` на card остаётся только для `layout` и
`apply = manual`; фильтр только этой карточки записывается проводкой
`filter -> card.<id>` в `placement flow` (`presentation/placement/flow`).

Документация: [FILTERS_RU.md](../../../docs/FILTERS_RU.md).

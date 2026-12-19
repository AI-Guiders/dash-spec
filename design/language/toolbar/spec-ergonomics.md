---
type: ADR
schema_version: 2
title: "`on`, `toolbar`, `use card.*`, `bind dashboard`"
description: >-
  Эргономика спеки: фильтр пишется одной строкой (`filter date x on <column> as "Label" …`),
  `toolbar { … }` заменяет `filters dashboard`, `bind dashboard` подключает все фильтры тулбара,
  локальные фильтры карточки попадают в bind автоматически, `place` необязателен.
status: accepted
implementation: >-
  Инлайновая форма фильтра, блок `toolbar`, `bind dashboard` и автопривязка локальных фильтров
  карточки реализованы в парсере (`FilterParser`, `CardParser`, `DashboardParser`,
  `CardBindResolver`); правило одной строки держат `TokenReader.TryKeywordSameLine` и
  `ParserUtilities` (`TryReadLayoutRef`). Пресеты `[card.*]` в `@diagramlibrary` в парсере и
  сэмплах не найдены (директива упоминается только в сценарии миграции тестов); `use <preset>`
  на карточке парсится. Комментария с грамматикой в файле `FilterParser.cs` больше нет —
  парсер фильтров перенесён в F# (`src/DashSpec.Modeling.Parse/Filter/FilterParser.fs`).
  Таблица слоёв парсера из оригинала (`Parsing/Lexing/`, `Analysis/`,
  `Resolution/SpecResolver`) устарела и не переносилась: лексер —
  `src/DashSpec.Modeling.Parse/Lexing/`, разбор — `FilterParser.fs`, `CardParser.fs`,
  `DashboardParser.fs` в том же проекте, сборка и уплотнение — `CardResolver` и
  `TabLayoutCompactor` в `src/DashSpec.Execution.Runtime/`. Рантайм-валидация top/table и
  datasource после resolve пресетов не проверялась.
language: ru-RU
tags: [dashspec, adr, toolbar]

dod:
  domain: language
  object: toolbar
  decision: spec-ergonomics

boundaries:
  why: >-
    После решения о bind-only фильтрах карточки всё ещё повторяли одно и то же: фильтры
    (`column = … as`), `bind`, `diagram`, `datasource` и ручной `place`.
  when: >-
    Применяется к авторской записи фильтров, тулбара, привязок и пресетов карточки. Легаси-форма
    `filter date x { column = … as "…" … }` по-прежнему парсится, `filters dashboard` /
    `filters chrome` — алиасы. `place` остаётся для исключений: сетку задают порядок карточек в
    `tab … cards { … }` и `TabLayoutCompactor`.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Filter/FilterParser.fs
      - src/DashSpec.Modeling.Parse/Card/CardParser.fs
      - src/DashSpec.Modeling.Parse/Card/CardTypes.fs
      - src/DashSpec.Modeling.Parse/Document/DashboardParser.fs
      - src/DashSpec.Modeling.Parse/Lexing/TokenReader.fs
      - src/DashSpec.Modeling.Parse/ParserUtilities.fs
      - src/DashSpec.Execution.Runtime/CardResolver.cs
      - src/DashSpec.Execution.Runtime/TabLayoutCompactor.cs
      - tests/DashSpec.Core.Tests/FilterParserTests.cs
      - tests/DashSpec.Core.Tests/ToolbarLayoutCompactorTests.cs
    exclude: []

decision:
  what: >-
    Фильтры — одной строкой: `filter date usage_date on usage_date as "Дата отчёта" default
    -7d..today`, `filter field app_name on demo.v_daily_active_events.app_name as "Products"
    widget combobox`, `filter top events_top as "Строк (TOP)" default 200`; легаси-блок
    `filter date x { column = … as "…" … }` по-прежнему парсится. Тулбар — блок
    `toolbar { usage_date, user_name, app_name }` и `toolbar chrome { layout = bar, apply = auto }`
    вместо `filters dashboard`; `filters dashboard` / `filters chrome` — алиасы. `bind dashboard`
    подключает все фильтры из `toolbar { … }`; `filters { … }` на карточке автоматически
    добавляются в bind после parse. Пресеты — секции `[card.<id>]` в `@diagramlibrary` (TOML:
    `diagram`, `datasource`, `bind`), карточка берёт пресет через `use <preset>`; override на
    карточке — `bind`, `diagram`, `datasource`, `legend` и другие свойства. `place` опционален:
    порядок карточек в `tab … cards { … }` и `TabLayoutCompactor` задают сетку. Правило слоя
    parse: inline-свойства — только на той же физической строке, что и заголовок `filter …`; `{`
    на следующей строке — всегда `propertyBlock`; пустое тело (`on … as "…"` + newline) — ε, без
    «перетекания» на следующий `filter`. Опциональные postfix-токены (`ref`, trailing `as` после
    имени без `on`) читаются только на текущей строке (`TokenReader.TryKeywordSameLine`,
    `ParserUtilities.TryReadLayoutRef`): обычный `TryKeyword` перед проверкой делает
    `SkipNewlines()` и ломает границу строк — следующий `filter` съедается как inline-свойство.
    После resolve пресетов `CardResolver` объединяет пресет карточки, расширение bind и пресет
    диаграммы; рантайм-валидация top/table и datasource идёт после resolve.
  trade_off: >-
    Ради короткой записи принято правило одной строки: inline-свойства действуют только на
    физической строке заголовка `filter`, продолжение на следующей строке — только блоком. При
    этом старая блочная форма фильтра и алиасы `filters dashboard` / `filters chrome` остаются —
    в языке сосуществуют два написания одной конструкции.

alternatives: []

invariants:
  - id: spec-ergonomics.inline-props-same-line
    rule: >-
      Inline-свойства фильтра действуют только на той же физической строке, что и заголовок
      `filter`; `{` на следующей строке — всегда `propertyBlock`; пустое тело не «перетекает»
      на следующий `filter`.
    enforcement: test
  - id: spec-ergonomics.postfix-tokens-same-line
    rule: >-
      Опциональные postfix-токены (`ref`, trailing `as` после имени без `on`) читаются только на
      текущей строке через `TokenReader.TryKeywordSameLine` / `ParserUtilities.TryReadLayoutRef`,
      а не через `TryKeyword` с пропуском переводов строк.
    enforcement: test
  - id: spec-ergonomics.legacy-block-filter-parses
    rule: >-
      Легаси-блок `filter date x { column = … as "…" … }` по-прежнему парсится.
    enforcement: test
  - id: spec-ergonomics.card-filters-auto-bound
    rule: >-
      `filters { … }` на карточке автоматически добавляются в bind (после parse); `bind dashboard`
      подключает все фильтры из `toolbar { … }`.
    enforcement: manual
  - id: spec-ergonomics.place-optional
    rule: >-
      Сетку задают порядок карточек в `tab … cards { … }` и `TabLayoutCompactor`; `place` —
      только для исключений.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/card/bind-only-filters
    kind: complements
  - target: plugins/viz/render-plugins
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Lexing/TokenReader.fs
        member: TryKeywordSameLine
      role: enforces
      invariants:
        - spec-ergonomics.inline-props-same-line
        - spec-ergonomics.postfix-tokens-same-line
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/ParserUtilities.fs
      role: enforces
      invariants: [spec-ergonomics.postfix-tokens-same-line]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Filter/FilterParser.fs
      role: enforces
      invariants:
        - spec-ergonomics.inline-props-same-line
        - spec-ergonomics.legacy-block-filter-parses
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardTypes.fs
        member: CardBindResolver
      role: enforces
      invariants: [spec-ergonomics.card-filters-auto-bound]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardResolver.cs
        member: CardResolver
      role: enforces
      invariants: [spec-ergonomics.card-filters-auto-bound]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/TabLayoutCompactor.cs
        member: TabLayoutCompactor
      role: enforces
      invariants: [spec-ergonomics.place-optional]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FilterParserTests.cs
        member: Parse_on_syntax_filter_followed_by_block_filter
      role: enforces
      invariants: [spec-ergonomics.inline-props-same-line]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FilterParserTests.cs
        member: Parse_date_filter_inline_range_without_widget_does_not_bleed_into_next_line
      role: enforces
      invariants: [spec-ergonomics.inline-props-same-line]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FilterParserTests.cs
        member: Parse_filter_ref_does_not_consume_next_line_filter
      role: enforces
      invariants: [spec-ergonomics.postfix-tokens-same-line]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FilterParserTests.cs
        member: Parse_filter_block_multiline
      role: enforces
      invariants: [spec-ergonomics.legacy-block-filter-parses]
---

## Фильтры: `on <column> as "Label"`

```text
filter date usage_date on usage_date as "Дата отчёта" default -7d..today
filter field app_name on demo.v_daily_active_events.app_name as "Products" widget combobox
filter top events_top as "Строк (TOP)" default 200
```

Legacy `filter date x { column = … as "…" … }` по-прежнему парсится.

## Toolbar вместо `filters dashboard`

```text
toolbar { usage_date, user_name, app_name }
toolbar chrome { layout = bar, apply = auto }
```

`filters dashboard` / `filters chrome` — алиасы.

## `bind dashboard` и auto-bind локальных фильтров

```text
card activity_5min as "Activity 5-min" {
  filters { activity_day }
  bind dashboard
  use demo_activity_5min
}
```

- `dashboard` → все фильтры из `toolbar { … }`
- `filters { … }` на card автоматически добавляются в bind (после parse)

## `[card.*]` в `@diagramlibrary`

```toml
[card.demo_peak_concurrent]
diagram = "demo_peak_concurrent_line"
datasource = "demo.v_daily_peak_concurrent_proxy"
bind = "dashboard"
```

```text
card peak_concurrent_proxy as "Peak concurrent (proxy)" {
  use demo_peak_concurrent
}
```

Override на card: `bind`, `diagram`, `datasource`, `legend`, …

## `place` опционален

Порядок карточек в `tab … cards { … }` + `TabLayoutCompactor` задают сетку; `place` только для
исключений.

## Грамматика (слой parse)

Формальная грамматика фильтров и дисамбигуация `filterBody` — у парсера фильтров
(`src/DashSpec.Modeling.Parse/Filter/FilterParser.fs`).

Ключевое правило: **inline-свойства только на той же физической строке**, что и заголовок
`filter …`; `{` на следующей строке — всегда `propertyBlock`. Пустое тело (`on … as "…"` +
newline) — ε, без «перетекания» на следующий `filter`.

**Опциональные postfix-токены** (`ref`, trailing `as` после имени без `on`) — только на текущей
строке: `TokenReader.TryKeywordSameLine` / `ParserUtilities.TryReadLayoutRef`. Обычный
`TryKeyword` перед проверкой делает `SkipNewlines()` и ломает границу строк (следующий `filter`
съедается как inline-свойство).

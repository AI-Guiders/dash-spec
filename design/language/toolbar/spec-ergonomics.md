---
type: ADR
schema_version: 2
title: "`on`, `toolbar`, `use card.*`, `bind dashboard`"
description: >-
  Эргономика спеки: объявление фильтра, `toolbar` вместо `filters dashboard`, `bind dashboard`
  подключает все фильтры тулбара, пресеты карточки через `use <preset>`, `place` необязателен;
  запись фильтра и проводки виджетов приведены к действующим решениям о структурном фильтре и
  flow-проводках.
status: accepted
implementation: >-
  Фильтры объявляются структурным блоком `filter <id> … end filter` с `bind <kind>` (обязателен),
  `show` и `place` (`FilterParser.parse` / `parseStructuredIdFirst`,
  src/DashSpec.Modeling.Parse/Filter/FilterParser.fs) — по
  `presentation/filter/scopes-and-toolbar-grouping`. Kind-first запись `filter date|field|top …`
  удалена (ошибка «kind-first declarations removed»), тела в `{ }` — «brace bodies removed»;
  путь `parseLegacyKindFirst` остался в файле без вызовов. Слово `default` в объявлении
  отклоняется — значение задаётся в блоке `defaults` (`filter.<id>.<property> = …`). `toolbar` и
  алиасы `filters dashboard` / `filters chrome` читают `ReportBodyParser.parseFiltersChromePublic`
  и `DocumentProjector`; `bind dashboard` расширяет `CardBindResolver.Expand`
  (src/DashSpec.Execution.Runtime/CardBindResolver.cs). Список фильтров на карточке удалён
  (`language/card/bind-only-filters`): блок `filters` на карточке — только `layout` и
  `apply = manual` (`CardParser.parseLocalFiltersBlock`), проводка виджета —
  `filter -> card.<id>` или `filter -> [toolbar] chrome.card.<id>` в flow. Пресеты `[card.<id>]`
  читает `SpecLibraryLoader` (TOML `@diagramlibrary`: `diagram`, `datasource` — обязательны,
  `bind`), `use <preset>` на карточке парсит `CardParser`, применяет
  `CardResolver.ApplyCardPreset`; `datasource` на карточке `CardParser` не разбирает. Правило
  одной строки держат `TokenReader.TryKeywordSameLine` и `ParserUtilities.tryReadLayoutRef` (в коде
  с маленькой буквы). Лексер — `src/DashSpec.Modeling.Parse/Lexing/`, разбор — `FilterParser.fs`,
  `CardParser.fs`, `DocumentProjector.fs`, `ReportBodyParser.fs`, сборка и уплотнение —
  `CardResolver` и `SectionLayoutCompactor` в `src/DashSpec.Execution.Runtime/`. Тестов на отказ
  kind-first записи и фигурных скобок не найдено. Рантайм-валидация top/table после resolve
  пресетов не проверялась.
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
    Применяется к авторской записи фильтров, тулбара, привязок и пресетов карточки. Действующая
    форма — по `presentation/filter/scopes-and-toolbar-grouping` и
    `language/block-grammar/labeled-end-closers`: фильтр — блок `filter <id> … end filter` с
    `bind` / `show`; kind-first запись и тела в `{ }` удалены; `filters dashboard` /
    `filters chrome` — алиасы `toolbar`. Виджет фильтра на карточке задаётся проводкой в flow
    (`language/card/bind-only-filters`). `place` остаётся для исключений: сетку задают порядок
    карточек в `section … cards … end cards` и `SectionLayoutCompactor`.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Filter/FilterParser.fs
      - src/DashSpec.Modeling.Parse/Card/CardParser.fs
      - src/DashSpec.Modeling.Parse/Card/CardTypes.fs
      - src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
      - src/DashSpec.Modeling.Parse/Document/ReportBodyParser.fs
      - src/DashSpec.Modeling.Parse/Lexing/TokenReader.fs
      - src/DashSpec.Modeling.Parse/ParserUtilities.fs
      - src/DashSpec.Execution.Runtime/CardBindResolver.cs
      - src/DashSpec.Execution.Runtime/CardResolver.cs
      - src/DashSpec.Execution.Runtime/SectionLayoutCompactor.cs
      - src/DashSpec.Execution.Core/Parsing/SpecLibraryLoader.cs
      - tests/DashSpec.Core.Tests/FilterParserTests.cs
      - tests/DashSpec.Core.Tests/ToolbarLayoutCompactorTests.cs
    exclude: []

decision:
  what: >-
    Фильтры объявляются блоком `filter <id> … end filter`: обязательный `bind date|field|top`
    (`column`, `grain_filter`, `single`, `min` / `max`, вложенный `labels`), `show` (`label`, `widget`,
    `ref`) и необязательный `place`; значение по умолчанию задаётся в блоке `defaults`
    (`filter.<id>.<property> = …`), слово `default` в объявлении отклоняется. Kind-first запись
    (`filter date usage_date on usage_date as "Дата отчёта" …`) и тела в `{ }` удалены — парсер
    отвечает ошибкой. Тулбар — `toolbar` (chrome и список ссылок на id из реестра `filters`) вместо
    `filters dashboard`; `filters dashboard` / `filters chrome` — алиасы. `bind dashboard`
    подключает все фильтры тулбара отчёта (`CardBindResolver.Expand`). Список фильтров на карточке
    не пишется: виджет фильтра карточки — проводка `filter -> card.<id>` в `placement flow` или
    `filter -> [toolbar] chrome.card.<id>` в `show flow`; блок `filters` на карточке остаётся
    только для `layout` и `apply = manual`. Пресеты — секции `[card.<id>]` в `@diagramlibrary`
    (TOML: `diagram`, `datasource` — обязательны, `bind`), карточка берёт пресет через
    `use <preset>`; override на карточке — `bind`, `diagram`, `legend` и другие свойства. `place`
    опционален: порядок карточек в `section … cards … end cards` и `SectionLayoutCompactor` задают
    сетку. Правило слоя parse: необязательные postfix-токены заголовка (`ref`, `dashboard` /
    `chrome` после `filters`, `use`) читаются только на текущей строке
    (`TokenReader.TryKeywordSameLine`, `ParserUtilities.tryReadLayoutRef`): обычный `TryKeyword`
    перед проверкой делает `SkipNewlines()` и ломает границу строк. После resolve пресетов
    `CardResolver` объединяет пресет карточки, расширение bind и пресет диаграммы
    (`CardDiagramResolver`).
  trade_off: >-
    Ради короткой записи принято правило одной строки: inline-свойства действуют только на
    физической строке заголовка `filter`, продолжение на следующей строке — только блоком. При
    этом старая блочная форма фильтра и алиасы `filters dashboard` / `filters chrome` остаются —
    в языке сосуществуют два написания одной конструкции.

alternatives: []

invariants:
  - id: spec-ergonomics.filter-declaration-is-id-first
    rule: >-
      Фильтр объявляется блоком `filter <id> … end filter` с обязательным `bind <kind>` и блоками
      `show` / `place`; значение по умолчанию задаётся в блоке `defaults`.
    enforcement: test
  - id: spec-ergonomics.kind-first-and-brace-bodies-removed
    rule: >-
      Kind-first запись `filter date|field|top <id> …` и тело фильтра в `{ }` отклоняются парсером
      с ошибкой, которая называет замену.
    enforcement: manual
  - id: spec-ergonomics.postfix-tokens-same-line
    rule: >-
      Необязательные postfix-токены заголовка (`ref`, `dashboard` / `chrome` после `filters`, `use`)
      читаются только на текущей строке через `TokenReader.TryKeywordSameLine` /
      `ParserUtilities.tryReadLayoutRef`, а не через `TryKeyword` с пропуском переводов строк.
    enforcement: test
  - id: spec-ergonomics.card-filter-widget-wired-in-flow
    rule: >-
      Виджет фильтра на карточке задаётся проводкой `filter -> card.<id>` в `placement flow` или
      `filter -> [toolbar] chrome.card.<id>` в `show flow`; встроенный список фильтров на карточке
      удалён, блок `filters` на карточке — только `layout` и `apply = manual`.
    enforcement: test
  - id: spec-ergonomics.bind-dashboard-expands-toolbar-filters
    rule: >-
      `bind dashboard` на карточке подключает все фильтры тулбара отчёта.
    enforcement: manual
  - id: spec-ergonomics.card-preset-from-diagramlibrary
    rule: >-
      Пресет карточки — секция `[card.<id>]` TOML `@diagramlibrary` с обязательными `diagram` и
      `datasource` и списком `bind`; карточка берёт его через `use <preset>`.
    enforcement: manual
  - id: spec-ergonomics.place-optional
    rule: >-
      Сетку задают порядок карточек в `section … cards … end cards` и `SectionLayoutCompactor`; `place` —
      только для исключений.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/card/bind-only-filters
    kind: complements
  - target: presentation/filter/scopes-and-toolbar-grouping
    kind: constrains
  - target: language/block-grammar/labeled-end-closers
    kind: constrains
  - target: data/dataflow/report-scope-routing-and-events
    kind: complements
  - target: plugins/viz/render-plugins
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Filter/FilterParser.fs
        member: FilterParser.parse
      role: enforces
      invariants:
        - spec-ergonomics.filter-declaration-is-id-first
        - spec-ergonomics.kind-first-and-brace-bodies-removed
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Filter/FilterParser.fs
        member: FilterParser.parseFilterBody
      role: enforces
      invariants: [spec-ergonomics.kind-first-and-brace-bodies-removed]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Lexing/TokenReader.fs
        member: TryKeywordSameLine
      role: enforces
      invariants: [spec-ergonomics.postfix-tokens-same-line]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/ParserUtilities.fs
        member: tryReadLayoutRef
      role: enforces
      invariants: [spec-ergonomics.postfix-tokens-same-line]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportBodyParser.fs
        member: ReportBodyParser.parseFiltersChromePublic
      role: subject
      invariants: [spec-ergonomics.postfix-tokens-same-line]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardBindResolver.cs
        member: CardBindResolver.Expand
      role: enforces
      invariants: [spec-ergonomics.bind-dashboard-expands-toolbar-filters]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/Parsing/SpecLibraryLoader.cs
        member: SpecLibraryLoader.ParseCardPreset
      role: enforces
      invariants: [spec-ergonomics.card-preset-from-diagramlibrary]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardResolver.cs
        member: CardResolver.ApplyCardPreset
      role: enforces
      invariants: [spec-ergonomics.card-preset-from-diagramlibrary]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardParser.fs
        member: CardParser.parseLocalFiltersBlock
      role: enforces
      invariants: [spec-ergonomics.card-filter-widget-wired-in-flow]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/SectionLayoutCompactor.cs
        member: SectionLayoutCompactor
      role: subject
      invariants: [spec-ergonomics.place-optional]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FilterParserTests.cs
        member: Parse_filter_block_multiline
      role: enforces
      invariants: [spec-ergonomics.filter-declaration-is-id-first]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FilterParserTests.cs
        member: Parse_filter_ref_does_not_consume_next_line_filter
      role: enforces
      invariants: [spec-ergonomics.postfix-tokens-same-line]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardInteriorLayoutTests.cs
        member: Parse_card_interior_layout_with_diagram_and_filter_refs
      role: enforces
      invariants: [spec-ergonomics.card-filter-widget-wired-in-flow]
---

Примеры ниже — в синтаксисе на момент решения; действующая форма — см.
`presentation/filter/scopes-and-toolbar-grouping` и `language/block-grammar/labeled-end-closers`.

## Что действует сейчас

- Фильтр — блок `filter <id> … end filter` с `bind date|field|top`, `show` и необязательным
  `place` (`FilterParser.parse`); kind-first запись `filter date|field|top …` удалена — парсер
  отвечает «kind-first declarations removed — use filter <id> ... end filter with bind/show
  blocks», тело в `{ }` — «brace bodies removed». Слово `default` в объявлении отклоняется:
  значение задаётся в блоке `defaults` (`filter.<id>.<property> = …`). Образец —
  `samples/demo/demo-soak.ds`.
- `toolbar` — chrome и список ссылок на id из реестра `filters`; `filters dashboard` /
  `filters chrome` — алиасы (`ReportBodyParser.parseFiltersChromePublic`). Видимость фильтра на
  панели задаётся строкой `show flow`: `usage_date -> [toolbar] chrome.dashboard`.
- `bind dashboard` на карточке расширяется в фильтры тулбара отчёта (`CardBindResolver.Expand`).
- Виджет фильтра на карточке — проводкой `filter -> card.<id>` в `placement flow` или
  `filter -> [toolbar] chrome.card.<id>` в `show flow` (`language/card/bind-only-filters`);
  встроенный список `filters { … }` на карточке удалён, блок `filters` на карточке — только
  `layout` и `apply = manual` (`CardParser.parseLocalFiltersBlock`).
- Пресеты `[card.<id>]` читает `SpecLibraryLoader` из TOML `@diagramlibrary` (`diagram` и
  `datasource` обязательны, `bind` — список через запятую); `use <preset>` на карточке применяет
  `CardResolver.ApplyCardPreset`. Ключ `datasource` на самой карточке `CardParser` не разбирает.
- `place` опционален: сетку задают порядок карточек в `cards … end cards` внутри `section <id>`
  отчёта и `SectionLayoutCompactor`.

## Фильтры: `on <column> as "Label"`

```text
filter date usage_date on usage_date as "Дата отчёта" default -7d..today
filter field app_name on demo.v_daily_active_events.app_name as "Products" widget combobox
filter top events_top as "Строк (TOP)" default 200
```

Сейчас: kind-first запись и легаси-блок с `{ }` удалены — `FilterParser.parse` отвечает ошибкой.

## Toolbar вместо `filters dashboard`

```text
toolbar { usage_date, user_name, app_name }
toolbar chrome { layout = bar, apply = auto }
```

`filters dashboard` / `filters chrome` — алиасы. Сейчас: `toolbar` — chrome и список ссылок
(`ReportBodyParser.parseFiltersChromePublic`); в образце `samples/demo/demo-soak.ds` — блок
`toolbar chrome … end chrome` и видимость фильтров строками `show flow`
(`usage_date -> [toolbar] chrome.dashboard`).

## `bind dashboard` и auto-bind локальных фильтров

```text
card activity_5min as "Activity 5-min" {
  filters { activity_day }
  bind dashboard
  use demo_activity_5min
}
```

- `dashboard` → все фильтры тулбара отчёта (`CardBindResolver.Expand`)
- Сейчас: встроенный список `filters { … }` на карточке удалён (`CardParser`: «inline filters list
  removed; use flow: filter -> [toolbar] chrome.card.<id>»); блок `filters` на карточке — только
  `layout` и `apply = manual`; виджет фильтра карточки — проводка в flow
  (`language/card/bind-only-filters`).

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

Override на card (по решению): `bind`, `diagram`, `datasource`, `legend`, …; сейчас `datasource` на
карточке `CardParser` не разбирает, ключи пресета `[card.<id>]` (`diagram`, `datasource`, `bind`)
читает `SpecLibraryLoader.ParseCardPreset`.

## `place` опционален

Порядок карточек в `tab … cards { … }` + `SectionLayoutCompactor` задают сетку; `place` только для
исключений. Сейчас: порядок карточек пишут в `cards … end cards` внутри `section <id>` отчёта
(`samples/demo/demo-soak.ds`).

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

Сейчас: это правило относилось к kind-first записи. В действующем разборе
(`FilterParser.parseStructuredIdFirst`) заголовок — `filter <id>`, далее блок `bind` / `show` /
`place`; на той же строке читаются только postfix-токены заголовка (`filters dashboard` /
`filters chrome`, `use`, `ref`).

---
type: ADR
schema_version: 2
title: "Filter `ref` and toolbar layout board"
description: >-
  Фильтр получает необязательный `ref`, а тулбар — bracket-board в тех же строках `[ … ]`, что и
  раскладка вкладки: пять и больше фильтров в одной строке раскладываются по сетке dashboard, а не
  идут сплошным списком.
status: accepted
implementation: >-
  Реализовано: `FilterLayoutRefResolver`, `ToolbarPlacementParser`, `ToolbarLayoutCompactor`,
  `LayoutBoardPlacer`, `TabLayoutBoardResolver`; проверки — `ToolbarAnalyzer` (повторный `ref`) и
  `FilterPlacementAnalyzer` (top-фильтр в toolbar). На момент переезда код расходится с текстом
  решения: стили сетки тулбара (`.filters-grid`) лежат в плагине стека
  `plugins/stack/DashSpec.Stack.Radzen/wwwroot/css/parts/filters.css`, а не в Host; демо-файлов
  `layouts/soak-toolbar.dashlayout` и `demo-soak.dashspec` в репозитории нет; форма
  `include toolbar` в парсере не найдена (есть `scope toolbar` у layout-модулей —
  `LayoutModuleScopeValidator`); место проверки «каждый фильтр в board ровно один раз» и запрета
  совмещать `include toolbar` с inline board не найдено.
language: ru-RU
tags: [dashspec, adr, layout]

dod:
  domain: presentation
  object: layout
  decision: toolbar-ref-and-layout-board

boundaries:
  why: >-
    Toolbar — плоский `toolbar { usage_date, user_name, … }`. На soak 5+ фильтров в одной строке
    нечитаемы. Для карточек уже есть `ref` и bracket-board
    (`presentation/layout/card-ref-and-layout-board`); та же модель подходит для toolbar (тоже
    grid).
  when: >-
    Применяется к тулбару отчёта (включая запись `filters dashboard { … }`) и к фильтрам, которые в
    нём размещаются. Отдельный файл раскладки `.dashtoolbarlayout` не вводится — переиспользуется
    `.dashlayout` (`presentation/layout/dashlayout-include`). Не входит в решение: `place` на
    фильтре (follow-up) и отдельный `toolbar layout grid` (тулбар делит grid dashboard).
  where:
    include:
      - src/DashSpec.Modeling.Parse/Filter/FilterLayoutRefResolver.fs
      - src/DashSpec.Modeling.Parse/Filter/FilterTypes.fs
      - src/DashSpec.Modeling.Parse/Toolbar/ToolbarPlacementParser.fs
      - src/DashSpec.Modeling.Parse/Document/DocumentTypes.fs
      - src/DashSpec.Execution.Runtime/ToolbarLayoutCompactor.cs
      - src/DashSpec.Execution.Runtime/LayoutBoardPlacer.cs
      - src/DashSpec.Execution.Runtime/TabLayoutBoardResolver.cs
      - src/DashSpec.Execution.Runtime/ToolbarAnalyzer.cs
      - src/DashSpec.Execution.Runtime/FilterPlacementAnalyzer.cs
    exclude: []

decision:
  what: >-
    `ref` на фильтре пишется после `as "Label"` / `on … as "Label"`, до `{` или inline-свойств;
    `ref` опционален, каноническое имя — ident фильтра (`usage_date`). Toolbar board пишется inline
    теми же строками `[ … ]`, что tab layout (`presentation/layout/card-ref-and-layout-board`);
    без обёртки `{ }` допустимо, если сразу `[`. Legacy `toolbar { usage_date, user_name }` — одна
    неявная строка (row-major порядок); `filters dashboard { … }` — alias, board-синтаксис
    поддерживается и там. Строка board мапится на `layout grid` dashboard (`columns`, по умолчанию
    12) тем же алгоритмом, что `TabLayoutBoardResolver`: одна ячейка — вся ширина, N ячеек —
    `columns / N` каждая. Host рендерит toolbar через CSS grid; `toolbar chrome { layout = bar }`
    — только стиль ячеек (inline vs card), не отдельная геометрия. В dashboard shell (или
    standalone `@tab` с toolbar) board подключается файлом `include toolbar "…dashlayout"` — тот
    же формат, что `.dashlayout`, с `scope toolbar`; совместить `include toolbar` и inline toolbar
    board нельзя. Валидация: `ref` уникален среди фильтров; каждый токен board — это `ref` или имя
    фильтра; каждый фильтр попадает в board ровно один раз; top-фильтры по-прежнему запрещены в
    toolbar.
  trade_off: ""

alternatives:
  - id: separate-toolbar-layout-file
    option: Отдельный файл раскладки `.dashtoolbarlayout`.
    why: >-
      Не вводится — переиспользуется `.dashlayout`.
  - id: separate-toolbar-grid
    option: Отдельный `toolbar layout grid`.
    why: >-
      Тулбар делит grid dashboard.

invariants:
  - id: toolbar.ref-unique-among-filters
    rule: >-
      `ref` уникален среди фильтров документа.
    enforcement: manual
  - id: toolbar.board-token-is-ref-or-name
    rule: >-
      Каждый токен toolbar board разрешается ровно в один `ref` или имя фильтра; неизвестный или
      неоднозначный токен — ошибка.
    enforcement: manual
  - id: toolbar.filter-once-in-board
    rule: >-
      Каждый фильтр попадает в board ровно один раз.
    enforcement: manual
  - id: toolbar.top-filters-forbidden
    rule: >-
      Top-фильтры по-прежнему запрещены в toolbar.
    enforcement: manual
  - id: toolbar.include-and-inline-board-exclusive
    rule: >-
      `include toolbar` и inline toolbar board нельзя совместить в одном документе.
    enforcement: manual
  - id: toolbar.shares-dashboard-grid
    rule: >-
      Строка toolbar board мапится на `layout grid` dashboard тем же алгоритмом, что tab layout
      board (одна ячейка — вся ширина; N ячеек — поровну).
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/layout/card-ref-and-layout-board
    kind: extends
  - target: presentation/layout/dashlayout-include
    kind: extends
  - target: language/toolbar/spec-ergonomics
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ToolbarAnalyzer.cs
        member: ToolbarAnalyzer.Validate
      role: enforces
      invariants: [toolbar.ref-unique-among-filters]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Filter/FilterLayoutRefResolver.fs
        member: FilterLayoutRefResolver.resolve
      role: enforces
      invariants: [toolbar.board-token-is-ref-or-name]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/FilterPlacementAnalyzer.cs
        member: FilterPlacementAnalyzer.CollectErrors
      role: enforces
      invariants: [toolbar.top-filters-forbidden]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Toolbar/ToolbarPlacementParser.fs
        member: ToolbarPlacementParser.parse
      role: subject
      invariants:
        - toolbar.include-and-inline-board-exclusive
        - toolbar.filter-once-in-board
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ToolbarLayoutCompactor.cs
        member: ToolbarLayoutCompactor.Compact
      role: enforces
      invariants: [toolbar.shares-dashboard-grid]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/TabLayoutBoardResolver.cs
        member: TabLayoutBoardResolver.Resolve
      role: enforces
      invariants: [toolbar.shares-dashboard-grid]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentTypes.fs
        member: ToolbarBoard
      role: subject
      invariants:
        - toolbar.include-and-inline-board-exclusive
        - toolbar.filter-once-in-board
---

## Синтаксис

`ref` на фильтре — после `as "Label"` / `on … as "Label"`, до `{` или inline-свойств:

```text
filter date usage_date on usage_date as "Дата" ref D default -7d..today
filter field app_name on demo.v_daily_active_events.app_name as "Продукты" ref A widget combobox
```

Toolbar board (inline) — та же грамматика строк `[ … ]`, что tab layout
(`presentation/layout/card-ref-and-layout-board`):

```text
toolbar {
  [ D P G ]
  [ U A ]
}
```

Допустимо без обёртки, если сразу `[`:

```text
toolbar [ D P G ] [ U A ]
```

`include toolbar` + `.dashlayout` — в dashboard shell (или standalone `@tab` с toolbar):

```text
include toolbar "layouts/soak-toolbar.dashlayout"
```

Файл — тот же формат, что `.dashlayout` (`presentation/layout/dashlayout-include`):

```text
@layout soak_toolbar
scope toolbar

[ D P G ]
[ U A ]
```

## Сетка

| Ячеек в строке | span | col |
|----------------|------|-----|
| 1 | full | 1 |
| N | `columns / N` | `1 + i * span` |

## Модель

- `FilterDefinition.LayoutRef?`
- `DashboardDocument.ToolbarBoard?` — сырые токены board
- `DashboardDocument.DashboardFilters` — resolved имена фильтров (row-major), как для bind/state

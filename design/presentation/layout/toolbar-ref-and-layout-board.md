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
  Реализовано: `ref` фильтра — `ref = D` в блоке `show … end show` (`FilterDefinition.LayoutRef`);
  board тулбара разбирает `ToolbarPlacementParser` (формы: `toolbar [ D A ] [ U ]`, блок
  `toolbar … end toolbar`, плоский список `toolbar a, b`; `filters dashboard` — псевдоним), токены
  разрешает `ToolbarPlacementResolver.resolveFilterNames` через `FilterLayoutRefResolver.resolve`,
  доску тулбара планируют `ToolbarLayoutCompactor` и `LayoutBoardPlacer`, доску вкладки —
  `SectionLayoutBoardResolver` (`SectionLayoutPlanner`). Проверки: повторный `ref` —
  `ToolbarAnalyzer.Validate`; top-фильтр в toolbar — `FilterPlacementAnalyzer.CollectErrors`;
  токен, повторяющийся в board тулбара, и совмещение board с плоским списком —
  `ToolbarPlacementResolver.resolveFilterNames`; импортированная и inline-доска — ошибка
  «declares more than one toolbar layout board» (`DocumentTypes.AssignToolbarBoard`). Тесты —
  tests/DashSpec.Core.Tests/LayoutBoardTests.cs: `Parse_filter_ref_and_toolbar_layout_board`,
  `ToolbarLayoutCompactor_places_board_on_grid`, `ToolbarLayoutCompactor_applies_weighted_board_row`,
  `Parse_imported_toolbar_layout`, `Parse_toolbar_board_rejects_flat_list_combo`; тестов на
  повторный `ref`, top-фильтр, повтор токена и на импортированную доску вместе с inline не найдено.
  Доска из файла — модуль раскладки `scope toolbar`, импорт `import layouts from <Namespace>` в
  заголовке модуля dashboard (форма `include toolbar` в коде не найдена). Стили сетки тулбара
  (`.filters-grid`, `.filters-grid-layout`) лежат в плагине стека
  `plugins/stack/DashSpec.Stack.Radzen/wwwroot/css/parts/filters.css`. Файлов
  `layouts/soak-toolbar.dashlayout` и `demo-soak.dashspec` в репозитории нет. Клетка board может
  нести вес (`:weight`) и резинку `[]` — presentation/layout/board-weights-and-filter-place,
  presentation/layout/assembled-slot-plane.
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
      - src/DashSpec.Modeling.Parse/Document/ToolbarPlacementResolver.fs
      - src/DashSpec.Execution.Runtime/ToolbarLayoutCompactor.cs
      - src/DashSpec.Execution.Runtime/LayoutBoardPlacer.cs
      - src/DashSpec.Execution.Runtime/SectionLayoutBoardResolver.cs
      - src/DashSpec.Execution.Runtime/ToolbarAnalyzer.cs
      - src/DashSpec.Execution.Runtime/FilterPlacementAnalyzer.cs
      - tests/DashSpec.Core.Tests/LayoutBoardTests.cs
    exclude: []

decision:
  what: >-
    `ref` на фильтре — `ref = <Ident>` в блоке `show { … }` (в решении — позиционный `ref` после
    подписи); `ref` опционален, каноническое имя — ident фильтра (`usage_date`). Toolbar board
    пишется inline теми же строками `[ … ]`, что tab layout
    (`presentation/layout/card-ref-and-layout-board`): `toolbar [ D P G ] [ U A ]` или блок
    `toolbar … end toolbar` со строками board. Плоский `toolbar usage_date, user_name` — одна
    неявная строка (row-major порядок); `filters dashboard` — псевдоним, board-синтаксис
    поддерживается и там. Строка board мапится на сетку dashboard (число колонок — из рисунка
    `layout grid`, presentation/layout/assembled-slot-plane) тем же алгоритмом, что
    `SectionLayoutBoardResolver`: одна ячейка — вся ширина, N ячеек без весов — поровну, клетка с весом
    `:weight` — доля ряда (presentation/layout/board-weights-and-filter-place). Host рендерит
    toolbar через CSS grid; `toolbar chrome { layout = bar }` — только стиль ячеек (inline vs card),
    не отдельная геометрия. Доска из файла — модуль раскладки `scope toolbar`, подключённый
    импортом `import layouts from <Namespace>` в заголовке модуля dashboard (тот же формат модуля,
    что для вкладки — `presentation/layout/dashlayout-include`; в решении —
    `include toolbar "…dashlayout"`); совмещать импортированную доску и inline toolbar board, как и
    board с плоским списком, нельзя. Валидация: `ref` уникален среди фильтров; каждый токен board —
    это `ref` или имя фильтра; каждый фильтр попадает в board ровно один раз; top-фильтры
    по-прежнему запрещены в toolbar.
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
    enforcement: test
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
      Импортированную доску тулбара (`scope toolbar`) и inline toolbar board нельзя совместить в
      одном документе.
    enforcement: manual
  - id: toolbar.board-exclusive-with-flat-list
    rule: >-
      Toolbar board нельзя совместить с плоским списком фильтров (`toolbar a, b`) в одном документе.
    enforcement: test
  - id: toolbar.shares-dashboard-grid
    rule: >-
      Строка toolbar board мапится на сетку dashboard тем же алгоритмом, что tab layout board (одна
      ячейка — вся ширина; N ячеек без весов — поровну).
    enforcement: test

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
  - target: presentation/layout/board-weights-and-filter-place
    kind: complements
  - target: presentation/layout/assembled-slot-plane
    kind: complements
  - target: language/document/import-namespaces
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
        file: src/DashSpec.Modeling.Parse/Document/ToolbarPlacementResolver.fs
        member: resolveFilterNames
      role: enforces
      invariants:
        - toolbar.filter-once-in-board
        - toolbar.board-exclusive-with-flat-list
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
      invariants: [toolbar.include-and-inline-board-exclusive]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentTypes.fs
        member: AssignToolbarBoard
      role: enforces
      invariants: [toolbar.include-and-inline-board-exclusive]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ToolbarLayoutCompactor.cs
        member: ToolbarLayoutCompactor.Compact
      role: enforces
      invariants: [toolbar.shares-dashboard-grid]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/SectionLayoutBoardResolver.cs
        member: SectionLayoutBoardResolver.Resolve
      role: enforces
      invariants: [toolbar.shares-dashboard-grid]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentTypes.fs
        member: ToolbarBoard
      role: subject
      invariants:
        - toolbar.include-and-inline-board-exclusive
        - toolbar.board-exclusive-with-flat-list
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/LayoutBoardTests.cs
        member: Parse_filter_ref_and_toolbar_layout_board
      role: enforces
      invariants: [toolbar.board-token-is-ref-or-name]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/LayoutBoardTests.cs
        member: Parse_toolbar_board_rejects_flat_list_combo
      role: enforces
      invariants: [toolbar.board-exclusive-with-flat-list]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/LayoutBoardTests.cs
        member: ToolbarLayoutCompactor_places_board_on_grid
      role: enforces
      invariants: [toolbar.shares-dashboard-grid]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/LayoutBoardTests.cs
        member: SectionLayoutBoardResolver_single_cell_row_is_full_width
      role: enforces
      invariants: [toolbar.shares-dashboard-grid]
---

**Устарело:** `.dashlayout`, `include toolbar` и `@tab` в примерах заменены модулем `module layout` и `import layouts from <Namespace>` (`language/document/import-namespaces`). Действует: клетка доски тулбара ссылается на фильтр по id или имени.

## Синтаксис

Примеры ниже — в синтаксисе на момент решения; действующая форма — см.
`presentation/layout/dashlayout-include` и блоки с пометкой «Сейчас».

`ref` на фильтре — после `as "Label"` / `on … as "Label"`, до `{` или inline-свойств:

```text
filter date usage_date on usage_date as "Дата" ref D default -7d..today
filter field app_name on demo.v_daily_active_events.app_name as "Продукты" ref A widget combobox
```

Сейчас (проверено тестом `Parse_filter_ref_and_toolbar_layout_board`,
tests/DashSpec.Core.Tests/LayoutBoardTests.cs): `ref` пишется свойством в блоке `show` фильтра, board
тулбара — строками `[ … ]` в блоке `toolbar`:

```text
filter usage_date
    bind date
        column = usage_date
    end bind
    show
        label = "Date"
        ref = D
    end show
end filter

toolbar
[ D A ]
[ U ]
end toolbar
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

Сейчас (проверено тестом `Parse_imported_toolbar_layout`,
tests/DashSpec.Core.Tests/LayoutBoardTests.cs): доска тулбара — модуль раскладки `scope toolbar`,
импортированный в заголовке модуля dashboard:

```text
module layout tb
namespace Layouts.Toolbar
scope toolbar

[ D A ]
[ U ]
```

```text
module dashboard t
  import layouts from Layouts.Toolbar
```

## Сетка

| Ячеек в строке | span | col |
|----------------|------|-----|
| 1 | full | 1 |
| N | `columns / N` | `1 + i * span` |

Сейчас: клетка может нести вес `:weight` (доля ряда) и резинку `[]` —
`presentation/layout/board-weights-and-filter-place`; число колонок берётся из рисунка `layout grid`
— `presentation/layout/assembled-slot-plane`.

## Модель

- `FilterDefinition.LayoutRef?`
- `DashboardDocument.ToolbarBoard?` — сырые токены board
- `DashboardDocument.DashboardFilters` — resolved имена фильтров (row-major), как для bind/state

Сейчас — записи F# `FilterDefinition.LayoutRef` (`src/DashSpec.Modeling.Parse/Filter/FilterTypes.fs`),
`DashboardDocument.ToolbarBoard`, `DashboardDocument.DashboardFilters`
(`src/DashSpec.Modeling.Parse/Document/DocumentTypes.fs`).

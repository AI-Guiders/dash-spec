---
type: ADR
schema_version: 2
title: "Card `ref` and tab layout board"
description: >-
  `ref` — короткий псевдоним карточки для layout, а board `[ Q W ]` в `layout board` модуля вкладки
  задаёт раскладку вкладки; `card` id остаётся каноническим для логов и bind.
status: accepted
implementation: >-
  Реализовано. `ref` карточки читает `CardParser` (`ParserUtilities.tryReadLayoutRef` — необязательный
  хвост `ref <id>` строки заголовка), board парсит `LayoutProjector.parseBoard`; раскладывают
  `SectionLayoutBoardResolver` (через `SectionLayoutPlanner.Plan`), `LayoutBoardPlacer` и `SectionLayoutCompactor`;
  карточный `place` поверх board применяет `LayoutPlacementResolution.ApplyExplicitPlacementOverrides`.
  Повтор `ref` и карточка, отсутствующая в board, — ошибки при загрузке (`SectionAnalyzer.Validate`,
  `PageAnalyzer.Validate`). Тесты разбора и раскладки — `LayoutBoardTests` (`Parse_card_ref_and_section_layout_board`,
  `SectionLayoutBoardResolver_places_2x2_grid`, `SectionLayoutBoardResolver_single_cell_row_is_full_width`,
  `SectionLayoutBoardResolver_uneven_rows_distribute_per_row`, `Parse_imported_layout_at_section_module_shell`);
  приоритет `place` над board — `LayoutPlacementResolutionTests`
  (`ApplyExplicitPlacementOverrides_overwrites_board`); тестов на повтор `ref` и пропуск карточки
  не найдено.
language: ru-RU
tags: [dashspec, adr, presentation]

dod:
  domain: presentation
  object: layout
  decision: card-ref-and-layout-board

boundaries:
  why: >-
    Длинные `card stakeholder_peak_by_app` неудобны в layout. Metabase-стиль ASCII-сетки (`[Q E] / [T F]`)
    читается в git лучше, чем только `place { row col span }` на каждой карточке. `layout grid` (dashboard) и
    `place` (card) уже введены (presentation/layout/explicit-grid-placement); нужен компактный tab-level layout
    без PlantUML-решателя.
  when: >-
    Применяется к раскладке карточек вкладки: board допустим строками `[ … ]` после `layout` в блоке
    `section`, в блоке `layout board` внутри `connect` модуля вкладки (`module section <id>`) или
    импортированным модулем `layout`. Без board и без `place` работает `SectionLayoutCompactor`
    (порядок карточек и эвристики по kind).
  where:
    include:
      - src/DashSpec.Modeling.Parse/Card/CardParser.fs
      - src/DashSpec.Modeling.Parse/Layout/LayoutProjector.fs
      - src/DashSpec.Modeling.Parse/Layout/LayoutBoardCellParser.fs
      - src/DashSpec.Modeling.Parse/Layout/LayoutTypes.fs
      - src/DashSpec.Execution.Runtime/SectionLayoutBoardResolver.cs
      - src/DashSpec.Execution.Runtime/LayoutBoardPlacer.cs
      - src/DashSpec.Execution.Runtime/SectionLayoutCompactor.cs
      - tests/DashSpec.Core.Tests/LayoutBoardTests.cs
    exclude: []

decision:
  what: >-
    `ref` — опциональный короткий псевдоним карточки для layout (после `as "Title"`, до `{`); `card` id
    остаётся каноническим для логов и bind. Layout board на вкладке: строки `[ … ]`, ячейки — `ref` или
    `card` id через пробел. Размер сетки: строк — число строк board, колонок — max(ячеек в строке) по всем
    строкам; строка с разным числом ячеек считается отдельно (не жёсткая N-колоночная матрица). Маппинг на
    `layout grid { columns = 12 }`: строка board → `row` (1-based); одна ячейка в строке → span `columns`
    (full), col 1; N ячеек → span `columns / N`, col `1 + i * span`. Приоритет: `place { … }` на карточке
    переопределяет board, затем board вкладки (`layout board` в `connect` или импортированный модуль
    `layout`), затем `SectionLayoutCompactor` (порядок карточек и эвристики по kind).
  trade_off: ""

alternatives:
  - id: markdown-table-only
    option: "Только markdown `| Q | W |`"
    why: >-
      Хуже парсится, смешение с rich text.
  - id: inline-columns-list
    option: "`layout columns = 2 { Q W / E }`"
    why: >-
      Менее наглядно, чем коробочки.
  - id: plantuml-left-of
    option: "PlantUML `left of`"
    why: >-
      Отклонено так же, как и для `layout grid`: причины — в presentation/layout/explicit-grid-placement.

invariants:
  - id: layout-board.ref-unique-per-tab
    rule: >-
      `ref` уникален среди карточек вкладки.
    enforcement: manual
  - id: layout-board.every-card-once
    rule: >-
      Если board задан, каждая карточка вкладки входит в него ровно один раз.
    enforcement: manual
  - id: layout-board.token-resolves-to-ref-or-id
    rule: >-
      Токен board резолвится в `ref` или `card` id; `tab … cards { Q W }` допускает ref в списке (резолв при
      assign).
    enforcement: manual
  - id: layout-board.ref-optional-alias
    rule: >-
      `ref` опционален; `card` id остаётся каноническим для логов и bind.
    enforcement: test
  - id: layout-board.grid-size-rows-and-max-cells
    rule: >-
      Строк = число строк `[ … ]`, колонок = max(ячеек в строке); каждая строка делит ширину на свои ячейки,
      строка из одной ячейки занимает всю ширину.
    enforcement: test
  - id: layout-board.place-overrides-board
    rule: >-
      `place { … }` на карточке переопределяет board.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/layout/explicit-grid-placement
    kind: extends
  - target: language/document/tab-modules
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardParser.fs
        member: CardParser
      role: enforces
      invariants: [layout-board.ref-optional-alias]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutProjector.fs
        member: LayoutProjector.parseBoard
      role: enforces
      invariants:
        - layout-board.token-resolves-to-ref-or-id
        - layout-board.grid-size-rows-and-max-cells
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/SectionLayoutBoardResolver.cs
        member: SectionLayoutBoardResolver.Resolve
      role: enforces
      invariants:
        - layout-board.grid-size-rows-and-max-cells
        - layout-board.place-overrides-board
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/LayoutBoardPlacer.cs
        member: LayoutBoardPlacer
      role: enforces
      invariants: [layout-board.grid-size-rows-and-max-cells]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/SectionLayoutCompactor.cs
        member: SectionLayoutCompactor
      role: subject
      invariants: [layout-board.place-overrides-board]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/LayoutBoardTests.cs
        member: Parse_card_ref_and_section_layout_board
      role: enforces
      invariants:
        - layout-board.ref-optional-alias
        - layout-board.grid-size-rows-and-max-cells
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/LayoutBoardTests.cs
        member: SectionLayoutBoardResolver_uneven_rows_distribute_per_row
      role: enforces
      invariants: [layout-board.grid-size-rows-and-max-cells]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/LayoutBoardTests.cs
        member: SectionLayoutBoardResolver_single_cell_row_is_full_width
      role: enforces
      invariants: [layout-board.grid-size-rows-and-max-cells]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/SectionAnalyzer.cs
        member: SectionAnalyzer.Validate
      role: enforces
      invariants:
        - layout-board.ref-unique-per-tab
        - layout-board.every-card-once
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/LayoutPlacementResolution.cs
        member: LayoutPlacementResolution.ApplyExplicitPlacementOverrides
      role: enforces
      invariants: [layout-board.place-overrides-board]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/LayoutPlacementResolutionTests.cs
        member: ApplyExplicitPlacementOverrides_overwrites_board
      role: enforces
      invariants: [layout-board.place-overrides-board]
---

**Устарело:** запись доски внутри `tab … { layout { … } }` (скобочная форма) заменена `layout board … end layout board` и импортом модуля раскладки. Действует: клетка доски ссылается на карточку, каждая карточка стоит на доске один раз.

## `ref` на карточке

```text
card stakeholder_peak_by_app as "№1 Пик …" ref Q
  ...
end card
```

`ref` — опционально, в строке заголовка карточки, после `as "Title"`.

## Layout board на вкладке

В блоке `layout board` внутри `connect` модуля вкладки (форма проверена тестом
`Parse_card_ref_and_section_layout_board`; на момент решения board писали внутри `tab … { layout { … } }`):

```text
module section demo
  connect
  layout board
  [ Q W ]
  [ E ]
  [ R ]
  [ T ]
  end layout board
  end connect
  report
  …
end section
```

Строки — `[ … ]`, ячейки — `ref` или `card` id через пробел.

## Размер сетки (информационно)

| Метрика | Правило |
|---------|---------|
| строки | число строк `[ … ]` |
| колонки | `max(ячеек в строке)` по всем строкам |

Пример `[ Q E ]` / `[ T F ]` → 2 строки × 2 колонки.

## Строки с разным числом ячеек

Каждая строка считается отдельно (не жёсткая N-колоночная матрица):

```text
layout {
  [ Q E ]
  [ R T Y ]
  [ F ]
}
```

→ 3 строки, `ColumnCount = max(2, 3, 1) = 3` (метаданные). На `columns = 12`:

| строка | ячейки | span | col |
|--------|--------|------|-----|
| 1 | Q, E | 6 | 1, 7 |
| 2 | R, T, Y | 4 | 1, 5, 9 |
| 3 | F | 12 (full) | 1 |

Q и E не «привязаны» к трети ширины под R — они занимают половину строки 1, R/T/Y — треть строки 2.

## Маппинг на `layout grid`

На фоне `layout grid { columns = 12 }`:

| Ячеек в строке | span | col |
|----------------|------|-----|
| 1 | `columns` (full) | 1 |
| N | `columns / N` | `1 + i * span` |

Строка board → `row` (1-based).

---
type: ADR
schema_version: 2
title: "Layout board weights and filter `place`"
description: >-
  A board cell may carry a `:weight`, so a row splits the grid width unequally, and a filter gets
  the same explicit `place { row col span }` as a card, overriding the board placement for that
  filter.
status: accepted
implementation: >-
  Implemented. Cells with an optional `:weight` (also the empty cell `[]` and `[]:weight`, added
  by `presentation/layout/assembled-slot-plane`) are read by `LayoutBoardCellParser.parseCell`;
  weighted rows are placed by `LayoutBoardRowPlacer.PlaceRow` via `LayoutBoardPlacer.Resolve`,
  which `ToolbarLayoutCompactor.Compact`, `SectionLayoutPlanner.Plan` and
  `CardInteriorLayoutCompactor.Compact` call; `FilterDefinition.Placement` is in the F# model.
  Tests: `ToolbarLayoutCompactor_applies_weighted_board_row` and
  `ToolbarLayoutCompactor_filter_place_overrides_board` (`LayoutBoardTests`). No test found for a
  rejected `:weight` or for the same algorithm on tab and group inner rows.
language: en-US
tags: [dashspec, adr, layout]

dod:
  domain: presentation
  object: layout
  decision: board-weights-and-filter-place

boundaries:
  why: >-
    Bracket layout rows divide width equally (`columns / N`). Toolbar and tab boards need unequal
    columns (e.g. narrow date + wide combobox). Cards already support explicit
    `place { row col span }` overriding the board (`presentation/layout/explicit-grid-placement`);
    filters did not — it was a non-goal of `presentation/layout/toolbar-ref-and-layout-board`.
  when: >-
    Applies to `[ … ]` rows of the toolbar, tab/page boards and group inner rows — for cards and
    for filters. Not covered: ratios tied to viewport breakpoints (`place @sm`); weights that do
    not sum to `columns`.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Layout/LayoutBoardCellParser.fs
      - src/DashSpec.Modeling.Parse/Filter/FilterTypes.fs
      - src/DashSpec.Execution.Runtime/LayoutBoardRowPlacer.cs
      - src/DashSpec.Execution.Runtime/LayoutBoardPlacer.cs
      - src/DashSpec.Execution.Runtime/ToolbarLayoutCompactor.cs
      - src/DashSpec.Execution.Runtime/SectionLayoutPlanner.cs
      - tests/DashSpec.Core.Tests/LayoutBoardTests.cs
    exclude: []

decision:
  what: >-
    In `[ … ]` rows a cell may be a `ref` or `filter` id with an optional `:weight` (positive
    integer, default 1). On `columns = 12`, weights 1 and 3 give spans 3 and 9. Single-cell rows
    stay full width; unweighted cells behave as before (equal split). The lexer adds `:` as a token
    inside board rows only (parser). A filter gets the same `place` grammar as a card
    (`presentation/layout/explicit-grid-placement`): `row`, `col`, `span` (`full` / `half` / `third`
    or integer), written on the filter line or inside the structured filter. Precedence: explicit
    `place` on a filter overrides toolbar/tab board placement for that filter (mirrors cards).
    `LayoutBoardPlacer` centralizes weighted row placement; `SectionLayoutPlanner` and
    `ToolbarLayoutCompactor` call it. `FilterDefinition.Placement` lives in Core and in the F#
    parse model.
  trade_off: >-
    Weights that do not sum to `columns` are not supported: the fractional grid uses integer spans
    and the last cell absorbs the remainder.

alternatives: []

invariants:
  - id: board-weights.cell-is-ref-with-positive-weight
    rule: >-
      A board cell is a `ref` or id with an optional `:weight` (positive integer, default 1); any
      other use of `:` in a cell is a parse error.
    enforcement: manual
  - id: board-weights.span-proportional-to-weight
    rule: >-
      Spans are proportional to the weights over the row's `columns` (1 and 3 give 3 and 9 on 12);
      unweighted cells split equally; a single-cell row stays full width.
    enforcement: test
  - id: board-weights.filter-place-overrides-board
    rule: >-
      Explicit `place` on a filter overrides the toolbar/tab board placement for that filter, as it
      does for cards.
    enforcement: test
  - id: board-weights.same-algorithm-across-boards
    rule: >-
      Toolbar, tab/page boards and group inner rows use the same weight algorithm; card `place` is
      unchanged.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/layout/card-ref-and-layout-board
    kind: extends
  - target: presentation/layout/toolbar-ref-and-layout-board
    kind: extends
  - target: presentation/layout/explicit-grid-placement
    kind: extends

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutBoardCellParser.fs
        member: LayoutBoardCellParser.parseCell
      role: enforces
      invariants:
        - board-weights.cell-is-ref-with-positive-weight
        - board-weights.span-proportional-to-weight
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/LayoutBoardRowPlacer.cs
        member: LayoutBoardRowPlacer.PlaceRow
      role: enforces
      invariants:
        - board-weights.span-proportional-to-weight
        - board-weights.same-algorithm-across-boards
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/LayoutBoardTests.cs
        member: ToolbarLayoutCompactor_applies_weighted_board_row
      role: enforces
      invariants: [board-weights.span-proportional-to-weight]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/LayoutBoardPlacer.cs
        member: LayoutBoardPlacer.Resolve
      role: enforces
      invariants:
        - board-weights.filter-place-overrides-board
        - board-weights.same-algorithm-across-boards
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ToolbarLayoutCompactor.cs
        member: ToolbarLayoutCompactor.Compact
      role: enforces
      invariants: [board-weights.same-algorithm-across-boards]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/SectionLayoutPlanner.cs
        member: SectionLayoutPlanner.Plan
      role: enforces
      invariants: [board-weights.same-algorithm-across-boards]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/LayoutBoardTests.cs
        member: ToolbarLayoutCompactor_filter_place_overrides_board
      role: enforces
      invariants: [board-weights.filter-place-overrides-board]
---

## Weighted board cells

```text
toolbar
[ D:1 P:3 ]
end toolbar
```

On `columns = 12`, weights `1` and `3` → spans **3** and **9**. Single-cell rows stay full width.
Unweighted cells behave as today (equal split).

## Filter `place`

The examples below use the syntax at decision time; the current form — see
`presentation/layout/toolbar-ref-and-layout-board`.

```text
filter field products … ref P
place { row = 1 col = 4 span = 9 }
```

Or inside structured filter (form taken from the parser test `ToolbarLayoutCompactor_filter_place_overrides_board`):

```text
filter d1
  bind date
    column = c1
  end bind
  show
    label = "D1"
    ref = D
  end show
  place { row = 2 col = 1 span = 6 }
end filter
```

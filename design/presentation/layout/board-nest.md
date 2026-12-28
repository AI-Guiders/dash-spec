---
type: ADR
schema_version: 2
title: "Layout board nest (cell as grid)"
description: >-
  A named inner board — `nest <id> { … }` — occupies one weighted cell of a bracket row on a tab
  or page layout board and is placed with the same placer, weights and card refs as cards.
status: accepted
implementation: >-
  Implemented. The parser keyword `nest` (`LayoutProjector.projectBoardEntriesFromAstWithNests`),
  `LayoutBoardNestDefinition` with the `LayoutBoardEntry.NestRow` case,
  `LayoutBoardPlacer` / `LayoutBoardRowPlacer`, `LayoutBoardRefResolver`, `SectionLayoutPlanner.Plan`,
  `SectionLayoutPlan.Nests` (`LayoutNestPlacement`) and the `.card-nest` container of
  `HostSectionBoardSlot.razor` exist. The assembled plane carries a nest as a `Slot` whose `Node.Kind`
  is `Nest` and whose `Inner` container holds the inner slots (`SlotPlaneBuilder.PlanNestedBoards`,
  presentation/layout/assembled-slot-plane). Tests: `SectionLayoutPlanner_places_nest_in_bracket_cell_with_inner_rows`
  (planner, `tests/DashSpec.Core.Tests/LayoutBoardTests.cs`) and `Parse_section_layout_module_with_nest`
  (parser, `tests/DashSpec.Modeling.Parse.Tests/LayoutModuleParserTests.fs`). A duplicate nest id
  is an error in the planner (`SectionLayoutPlanner.CollectNests`) and in the resolution lint
  (`ResolutionLint`); `title` inside a nest is a parse error (unknown property). Not implemented:
  no explicit check for a card / nest id clash — the token resolves to the nest
  (`LayoutBoardRefResolver.Resolve`). A `nest` written inside a `nest` or a `group` is not rejected
  by the parser: it is lifted into the list of top-level nests, and a reference to it from the
  inner rows fails as an unknown card ref (`CardLayoutRefResolver.resolve`). Added later, beyond
  this decision: `vstack` / `hstack` blocks are projected into rows and into synthesized nest rows
  (`__stack_N`).
language: en-US
tags: [dashspec, adr, layout]

dod:
  domain: presentation
  object: layout
  decision: board-nest

boundaries:
  why: >-
    Tab boards place cards on a shared column grid. Groups
    ([presentation/layout/card-groups](card-groups.md)) add an inner grid but only as a full-width
    row with optional GroupBox chrome. Authors need a nested board inside one cell of a bracket
    row — same placer, weights and card refs — without new card or filter mechanics.
  when: >-
    Applies to tab and page layout boards (`.ds` layout units with `scope section` / `scope page`,
    inline `layout board`). Not covered:
    toolbar, card interior board, catalog / toolbar groups. Non-goals for v1: `nest` inside
    `nest` or inside `group`; per-nest `columns` (a nest inherits the dashboard `layout grid`);
    `title` on a nest (use `group` when chrome is needed).
  where:
    include:
      - src/DashSpec.Modeling.Parse/Layout/LayoutTypes.fs
      - src/DashSpec.Modeling.Parse/Layout/LayoutProjector.fs
      - src/DashSpec.Execution.Runtime/LayoutBoardPlacer.cs
      - src/DashSpec.Execution.Runtime/LayoutBoardRowPlacer.cs
      - src/DashSpec.Execution.Runtime/LayoutBoardRefResolver.cs
      - src/DashSpec.Execution.Runtime/SectionLayoutPlanner.cs
      - src/DashSpec.Execution.Runtime/SectionLayoutPlan.cs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/HostSectionBoardSlot.razor
      - tests/DashSpec.Core.Tests/LayoutBoardTests.cs
      - tests/DashSpec.Modeling.Parse.Tests/LayoutModuleParserTests.fs
    exclude: []

decision:
  what: >-
    A nest is a named inner board declared on the tab or page layout; it does not consume an
    outer grid row. `nest <id> { … }` holds inner bracket rows only (the same as group inner
    rows); the token `<id>` in `[ … ]` occupies one weighted cell and renders the nested grid;
    `:weight` is the share of the outer row width. A layout token resolves to a nest id before a
    card ref or id; duplicate ids or a card / nest id clash are a parse or lint error. A nest has
    no chrome; unlike a group it is one cell in a `CardRow`, and there is no nested `nest` in v1.
    `SectionLayoutPlanner` resolves the nest's outer placement and the inner placements through
    `LayoutBoardPlacer`; the Host renders `.card-nest` at the outer placement, and children use
    the same `PlacementSlot` component as tab cards.
  trade_off: ""

alternatives: []

invariants:
  - id: board-nest.occupies-one-cell
    rule: >-
      A nest occupies one weighted cell of a `CardRow`; its inner rows are bracket rows, the same
      as a group's inner rows.
    enforcement: test
  - id: board-nest.id-resolved-before-card
    rule: >-
      A layout token that matches a nest id resolves to the nest before a card ref or id;
      duplicate ids or a card / nest id clash are a parse or lint error.
    enforcement: manual
  - id: board-nest.no-chrome-no-nesting
    rule: >-
      A nest has no chrome (`title`) and no nested `nest` in v1; it inherits the dashboard
      `layout grid` columns.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/layout/card-groups
    kind: complements
  - target: presentation/layout/board-weights-and-filter-place
    kind: extends
  - target: presentation/layout/card-ref-and-layout-board
    kind: extends

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutTypes.fs
        member: LayoutBoardNestDefinition
      role: subject
      invariants: [board-nest.no-chrome-no-nesting]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutProjector.fs
        member: LayoutProjector.projectBoardEntriesFromAstWithNests
      role: subject
      invariants: [board-nest.occupies-one-cell]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/LayoutBoardPlacer.cs
        member: LayoutBoardPlacer.Resolve
      role: enforces
      invariants: [board-nest.occupies-one-cell]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/SectionLayoutPlanner.cs
        member: SectionLayoutPlanner.Plan
      role: enforces
      invariants: [board-nest.id-resolved-before-card]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/LayoutBoardRefResolver.cs
        member: LayoutBoardRefResolver.Resolve
      role: enforces
      invariants: [board-nest.id-resolved-before-card]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Dashboard/HostSectionBoardSlot.razor
        member: HostSectionBoardSlot
      role: subject
      invariants: [board-nest.occupies-one-cell]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/LayoutBoardTests.cs
        member: SectionLayoutPlanner_places_nest_in_bracket_cell_with_inner_rows
      role: enforces
      invariants: [board-nest.occupies-one-cell]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/LayoutModuleParserTests.fs
        member: Parse_section_layout_module_with_nest
      role: enforces
      invariants: [board-nest.occupies-one-cell]
---

## Syntax

```text
nest analytics_strip {
  [ Q E ]
  [ T ]
}

[ wide_card analytics_strip:2 narrow_card ]
```

| Element | Role |
|---------|------|
| `nest <id> { … }` | Inner bracket rows only (same as group inner rows) |
| Token `<id>` in `[ … ]` | Occupies one weighted cell; renders nested grid |
| `:weight` | Share of outer row width ([presentation/layout/board-weights-and-filter-place](board-weights-and-filter-place.md)) |

Resolution: layout token matches **nest id** before card ref/id. Duplicate ids or card/nest id
clash → parse/lint error.

## `group` vs `nest`

| | `group` | `nest` |
|---|---------|--------|
| Outer row | Full width (`1 / -1`) | One cell in a `CardRow` |
| Chrome | Optional `title` | None (layout container only) |
| Nesting | No nested groups ([presentation/layout/card-groups](card-groups.md)) | No nested `nest` in v1 |

## Planner / Host

- `SectionLayoutPlanner` resolves the nest's outer `PlacementDefinition` and the inner placements via
  `LayoutBoardPlacer`.
- Host renders `.card-nest` at the outer placement; children go through the same `PlacementSlot`
  component as tab cards (`HostSectionBoardSlot.razor`).

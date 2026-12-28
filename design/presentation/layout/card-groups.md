---
type: ADR
schema_version: 2
title: "Layout card groups (GroupBox)"
description: >-
  `group` blocks in tab and page layout boards turn bracket rows into one full-width outer row with an
  optional title — shared visual chrome for dashboard cards.
status: accepted
implementation: >-
  Implemented: `LayoutBoardDefinition.Entries` (`CardRow` / `GroupRow` / `NestRow`),
  `LayoutBoardGroupDefinition`, placement by `SectionLayoutPlanner.Plan`; the parser test
  `Parse_section_layout_module_with_card_group` (class `LayoutProjectorTests` in
  `LayoutModuleParserTests.fs`) and the planner test
  `SectionLayoutPlanner_places_group_inner_cards_and_top_level_rows` (`LayoutBoardTests.cs`). The third
  entry case, `NestRow`, was added later by presentation/layout/board-nest. The host no longer
  consumes `SectionLayoutPlan`: the assembled plane carries a group as a `Slot` with
  `Node.Kind = Group` and an `Inner` container (`SlotPlaneBuilder.PlanNestedBoards`,
  presentation/layout/assembled-slot-plane); `DashboardPageController.HostSectionBoardSlots` reads the
  board slice, `DashboardSectionBoard` / `HostSectionBoardSlot.razor` render it as `section.card-group`
  with the outer row `1 / -1` (`PlacementGridCss.GroupOuterStyle`); the flat `VisibleCards()` list
  of the controller is no longer a board fallback. In a layout module a group takes
  `title = "…"` (a string literal) and rows / stacks only; any other property is a parse error. Not
  implemented: a `group` nested inside a `group` is dropped silently by the projector instead of
  being reported.
language: en-US
tags: [dashspec, adr, layout]

dod:
  domain: presentation
  object: layout
  decision: card-groups

boundaries:
  why: >-
    Tab layout boards (`[ card … ]` rows) place cards on a CSS grid but carry no shared visual
    chrome. Repeated title prefixes (e.g. «Распределение запусков утилит по …») clutter dashboards.
    Catalog `group` groups report picker entries only
    (language/report/scale-pages-gates-and-suites) and toolbar `group` groups filters
    (presentation/filter/scopes-and-toolbar-grouping) — neither wraps dashboard cards.
  when: >-
    Applies to tab and page layout boards: `.ds` layout units with `scope section` / `scope page`
    and inline `layout board`. Not in scope: nested groups, group-level filters, collapse, toolbar and card
    interior groups.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Layout/LayoutTypes.fs
      - src/DashSpec.Modeling.Parse/Layout/LayoutProjector.fs
      - src/DashSpec.Execution.Runtime/SectionLayoutPlanner.cs
      - src/DashSpec.Execution.Runtime/SectionLayoutPlan.cs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashSpecEmbeddedReport.razor
      - src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/DashboardLayoutHelper.cs
      - tests/DashSpec.Modeling.Parse.Tests/LayoutModuleParserTests.fs
      - tests/DashSpec.Core.Tests/LayoutBoardTests.cs
    exclude: []

decision:
  what: >-
    `group <id> { … }` blocks are introduced in tab and page layout boards. A group is one outer
    grid row spanning the full width; `title = "…"` is an optional group header (GroupBox label);
    `[ … ]` rows inside a group are inner bracket rows with the same rules as the tab board; the
    card `title` serves as the short label inside the group. Model: `LayoutBoardDefinition` holds
    `Entries` — `CardRow` (bracket row) and `GroupRow`
    (`LayoutBoardGroupDefinition { Id, Title?, Rows }`); for backward compatibility `Rows` projects
    only top-level `CardRow` cells, so toolbar and host are unchanged. Placement: `SectionLayoutPlanner`
    sends a top-level `CardRow` to the main grid (unchanged) and a `GroupRow` to an outer row
    `grid-column: 1 / -1`, with a nested grid for the inner board. The host renders the board slice
    of the assembled slot plane, where a group is a `Slot` with `Node.Kind = Group` and an `Inner`
    container (`LayoutSlotEngine.PlanHostSectionBoard`, presentation/layout/assembled-slot-plane).
  trade_off: ""

alternatives: []

invariants:
  - id: card-groups.block-in-tab-page-board
    rule: >-
      `group <id> { … }` with an optional `title = "…"` is allowed in tab and page layout boards
      (`.ds` layout unit with `scope section` / `scope page`, inline `layout board`); inner `[ … ]`
      rows follow the tab board rules.
    enforcement: test
  - id: card-groups.one-outer-row
    rule: >-
      A `GroupRow` occupies one outer grid row spanning the full width (`grid-column: 1 / -1`);
      its inner board gets nested grid placements; top-level `CardRow` placement is unchanged.
    enforcement: test
  - id: card-groups.rows-projection-top-level-only
    rule: >-
      `LayoutBoardDefinition.Rows` returns only top-level `CardRow` cells (toolbar and host
      compatibility).
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/report/scale-pages-gates-and-suites
    kind: complements
  - target: presentation/filter/scopes-and-toolbar-grouping
    kind: complements
  - target: presentation/layout/board-nest
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutProjector.fs
        member: LayoutProjector.projectBoardFromAst
      role: enforces
      invariants: [card-groups.block-in-tab-page-board]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/SectionLayoutPlanner.cs
        member: SectionLayoutPlanner.Plan
      role: enforces
      invariants: [card-groups.one-outer-row]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutTypes.fs
        member: LayoutBoardDefinition.Rows
      role: enforces
      invariants: [card-groups.rows-projection-top-level-only]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutTypes.fs
        member: LayoutBoardGroupDefinition
      role: subject
      invariants: [card-groups.block-in-tab-page-board]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/LayoutBoardTests.cs
        member: SectionLayoutPlanner_places_group_inner_cards_and_top_level_rows
      role: enforces
      invariants: [card-groups.one-outer-row]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/LayoutModuleParserTests.fs
        member: LayoutProjectorTests.Parse_section_layout_module_with_card_group
      role: enforces
      invariants: [card-groups.block-in-tab-page-board]
---

## Syntax

The example uses the current module form; it is pinned by the parser test
`Parse_section_layout_module_with_card_group` and the planner test
`SectionLayoutPlanner_places_group_inner_cards_and_top_level_rows`.

```text
module layout product_overview
namespace Demo.Layouts
scope section

group launches_distribution {
  title = "Распределение запусков утилит"
  [ by_location by_project by_program by_user ]
}

[ by_form ]
[ by_hour ]
```

| Element | Role |
|---------|------|
| `group <id> { … }` | one outer grid row spanning full width |
| `title = "…"` | optional group header (GroupBox label) |
| `[ … ]` inside group | inner bracket rows (same rules as tab board) |
| Card `title` | short label inside group («По локациям») |

## Three different «group» concepts

| Concept | Decision | Scope |
|---------|----------|-------|
| Catalog group | language/report/scale-pages-gates-and-suites | Report picker sections |
| Toolbar filter group | presentation/filter/scopes-and-toolbar-grouping | Filter bar |
| **Layout card group** | presentation/layout/card-groups | Dashboard card chrome |

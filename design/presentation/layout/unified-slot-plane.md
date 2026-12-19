---
type: ADR
schema_version: 2
title: "Unified layout slot plane (host grid = card grid)"
description: >-
  One canonical model for every grid: a slot has a scope, a token, a placement and a content
  kind; the Host iterates the ordered slot list and dispatches rendering by
  `(Scope, ContentKind)` through registries instead of per-feature Razor branches.
status: accepted
implementation: >-
  Phases M2–M5 of the original are marked done in it (M1 was the then-current phase):
  LayoutSlotScope, LayoutSlotContentKind,
  LayoutSlotDescriptor and CardInteriorSlotPlan; LayoutSlotEngine with PlacementSlotGrid /
  PlacementSlot and shared grid CSS variables; DashboardFiltersSection on the slot grid;
  PlanHostTabBoard / PlanHostTabBoardCards with DashboardTabBoard and HostTabBoardSlot;
  ILayoutSlotRendererRegistry dispatch for card interior and tab board. Verified at migration:
  all of the above are in the tree (planners in DashSpec.Execution.Runtime, grid components in
  DashSpec.Presentation, registry and board components in DashSpec.Surface.Blazor); tests
  LayoutSlotEngineTests and CardInteriorSlotPlanTests exist. Drift: the types the decision
  places in `DashSpec.Core.Layout` live in DashSpec.Execution.Runtime; `CardRenderService`
  (with `CardRenderResult`, `InteriorSlotRenders`) is in DashSpec.Surface.Blazor / DashSpec.Viz.
language: en-US
tags: [dashspec, adr, presentation, layout, slot-plane]

dod:
  domain: presentation
  object: layout
  decision: unified-slot-plane

boundaries:
  why: >-
    Authors and operators reason about one idea: a grid of slots; each slot holds a typed
    component that knows how to render (card shell, filter widget, diagram/table/matrix, nest,
    group). Host-level tab/page boards and card interior boards differ only in scope and
    allowed content kinds, not in placement math or CSS variables. Parse/layout already shared
    bracket boards and `PlacementDefinition`, while Host Blazor still branched: tab cards vs
    `DashboardFiltersSection` vs `DashboardCardView` interior `if/else` chains.
  when: >-
    Applies to the composition of host tab boards, the page toolbar, card interior and card
    filter chrome. Not in scope: replacing `CardDefinition` as the bind/click/chrome unit,
    moving query compilation into Blazor, `nest` inside card interior (still out of scope per
    `presentation/card-interior/multi-slot`).
  where:
    include:
      - src/DashSpec.Execution.Runtime/LayoutSlotDescriptor.cs
      - src/DashSpec.Execution.Runtime/LayoutSlotEngine.cs
      - src/DashSpec.Execution.Runtime/CardInteriorSlotPlan.cs
      - src/DashSpec.Presentation/Components/PlacementSlotGrid.razor
      - src/DashSpec.Presentation/Components/PlacementSlot.razor
      - src/DashSpec.Surface.Blazor/Services/Presentation/ILayoutSlotRendererRegistry.cs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardTabBoard.razor
      - src/DashSpec.Surface.Blazor/Components/Dashboard/HostTabBoardSlot.razor
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardFiltersSection.razor
      - src/DashSpec.Surface.Blazor/Services/Rendering/CardRenderService.cs
      - tests/DashSpec.Core.Tests/LayoutSlotEngineTests.cs
      - tests/DashSpec.Core.Tests/CardInteriorSlotPlanTests.cs
    exclude: []

decision:
  what: >-
    One canonical slot plane for the host grid and the card grid (concepts in the table
    below). Invariant: the Host iterates `LayoutSlotDescriptor` ordered by placement, and
    render dispatch is by `(Scope, ContentKind)` via registries — not ad-hoc Razor branches
    per feature. The slot plane is composition only: SQL and chart building stay at
    card/slot compile time in Execution, where `CardRenderService` builds payloads per diagram
    slot (`CardRenderResult`, `InteriorSlotRenders`); the Host materializes the slot list and
    calls the filter / viz / card registries; plugins bring viz and filter widgets registered
    by plugin id. The composition contract of `presentation/card-interior/multi-slot` (card
    interior + plugins) is a subset of this plane.
  trade_off: ""

alternatives: []

invariants:
  - id: layout-slot.dispatch-by-scope-and-content-kind
    rule: >-
      The Host iterates `LayoutSlotDescriptor` ordered by placement and dispatches rendering by
      `(Scope, ContentKind)` through registries, not through ad-hoc Razor branches per feature.
    enforcement: manual
  - id: layout-slot.plane-is-composition-only
    rule: >-
      SQL and chart building stay at card/slot compile time in Execution; the slot plane does
      not compile queries.
    enforcement: manual
  - id: layout-slot.renderer-does-not-compile-sql
    rule: >-
      A slot renderer (plugin or host shell) paints the slot and does not compile SQL.
    enforcement: manual
  - id: layout-slot.planners-covered-by-tests
    rule: >-
      Slot planners (card interior, page toolbar, tab board) are covered by tests before UI
      refactors.
    enforcement: test
  - id: layout-slot.card-definition-stays-the-unit
    rule: >-
      `CardDefinition` remains the bind/click/chrome unit; query compilation is not moved into
      Blazor.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/layout/card-ref-and-layout-board
    kind: complements
  - target: presentation/layout/toolbar-ref-and-layout-board
    kind: complements
  - target: presentation/card-interior/layout-board
    kind: complements
  - target: plugins/plugin-kernel/families-and-microkernel-host
    kind: complements
  - target: presentation/card-interior/multi-slot
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/LayoutSlotDescriptor.cs
        member: LayoutSlotDescriptor
      role: enforces
      invariants: [layout-slot.dispatch-by-scope-and-content-kind]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/LayoutSlotEngine.cs
        member: LayoutSlotEngine
      role: enforces
      invariants: [layout-slot.dispatch-by-scope-and-content-kind]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardInteriorSlotPlan.cs
        member: CardInteriorSlotPlan
      role: enforces
      invariants: [layout-slot.dispatch-by-scope-and-content-kind]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/ILayoutSlotRendererRegistry.cs
        member: ILayoutSlotRendererRegistry
      role: enforces
      invariants: [layout-slot.dispatch-by-scope-and-content-kind]
    - anchor:
        family: code
        file: src/DashSpec.Presentation/Components/PlacementSlotGrid.razor
        member: PlacementSlotGrid
      role: subject
      invariants: [layout-slot.dispatch-by-scope-and-content-kind]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Dashboard/HostTabBoardSlot.razor
        member: HostTabBoardSlot
      role: subject
      invariants: [layout-slot.renderer-does-not-compile-sql]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardTabBoard.razor
        member: DashboardTabBoard
      role: subject
      invariants: [layout-slot.dispatch-by-scope-and-content-kind]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardFiltersSection.razor
        member: DashboardFiltersSection
      role: subject
      invariants: [layout-slot.dispatch-by-scope-and-content-kind]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Rendering/CardRenderService.cs
        member: CardRenderService
      role: enforces
      invariants: [layout-slot.plane-is-composition-only]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/LayoutSlotEngineTests.cs
        member: PlanHostTabBoard_emits_card_nest_and_group_slots
      role: enforces
      invariants: [layout-slot.planners-covered-by-tests]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/LayoutSlotEngineTests.cs
        member: PlanHostPageToolbar_preserves_filter_order_and_scope
      role: enforces
      invariants: [layout-slot.planners-covered-by-tests]
---

## Slot plane (canonical model)

| Concept | Meaning |
|---------|---------|
| **Scope** | Where the grid lives: `HostTabBoard`, `HostPageToolbar`, `CardInterior`, `CardFilterChrome` |
| **Token** | Cell ref from bracket board (`usage_date:2`, `main`, `drill`, card id) |
| **Placement** | `row / col / span` on a column grid |
| **Content kind** | What may occupy the slot: `Card`, `Nest`, `Group`, `Filter`, `PrimaryDiagram`, `SecondaryDiagram`, … |
| **Renderer** | Plugin or host shell that paints the slot; **does not** compile SQL |

## Data vs display

| Layer | Responsibility |
|-------|----------------|
| **Parse / Core** | Boards, tokens, placements, binds, diagram slot map |
| **Execution** | `CardRenderService` builds payloads per diagram slot (`CardRenderResult`, `InteriorSlotRenders`) |
| **Host** | Materialize slot list → call filter/viz/card registries |
| **Plugins** | Viz + filter widgets; register by plugin id |

Author mental model: **two nested grids** (host → card), same slot rules.

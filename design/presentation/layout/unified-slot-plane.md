---
type: ADR
schema_version: 2
title: "Unified layout slot plane (host grid = card grid)"
description: >-
  One canonical model for every grid: a slot has a scope, a token, a placement and a content
  kind; the host reads the slot list ordered by placement and dispatches rendering by the slot's
  `(Scope, content kind)` through registries instead of per-feature Razor branches.
status: accepted
implementation: >-
  Implemented. `LayoutSlotScope` (`HostSectionBoard`, `HostPageToolbar`, `CardInterior`,
  `CardFilterChrome`) lives in the F# model `src/DashSpec.Modeling.Parse/Layout/SlotPlane.fs`
  (relocated from C# `Execution.Runtime` by `presentation/layout/assembled-slot-plane`).
  `LayoutSlotDescriptor`, `LayoutSlotContentKind` (`Card`, `Nest`, `Group`, `Filter`,
  `PrimaryDiagram`, `SecondaryDiagram`), the planners `LayoutSlotEngine` (`PlanCardInterior`,
  `PlanHostPageToolbar`, `PlanHostSectionBoard`, `PlanHostSectionBoardCards`) and `CardInteriorSlotPlan`
  stay in `src/DashSpec.Execution.Runtime` — they are the planner output that
  `SlotPlaneBuilder.Build` folds into the assembled `SlotPlane` (`Slot` records; the render reads
  the plane — `presentation/layout/assembled-slot-plane`). Grid components `PlacementSlotGrid.razor`,
  `PlacementSlot.razor`, `CardInteriorGrid.razor` are in `src/DashSpec.Presentation/Components`
  (shared grid CSS variables — `PlacementGridCss.GridVariables`). Dispatch —
  `ILayoutSlotRendererRegistry.Supports(scope, kind)` / `LayoutSlotRendererRegistry` (registered
  in `src/DashSpec.Host/Configuration/HostViewerServiceCollectionExtensions.cs`); supported
  pairs: (HostPageToolbar, Filter), (HostSectionBoard, Card | Nest | Group), (CardInterior,
  Filter | Slot). `DashboardSectionBoard.razor`, `HostSectionBoardSlot.razor`, `CardInteriorSlotContent.razor`
  and `DashboardFiltersSection.razor` (on `PlacementSlotGrid`, scope `HostPageToolbar`) are in
  `src/DashSpec.Surface.Blazor/Components/Dashboard`. Payloads are built by `CardRenderService`
  (`src/DashSpec.Surface.Blazor/Services/Rendering/CardRenderService.cs`); `CardRenderResult`
  with `InteriorSlotRenders` is `src/DashSpec.Viz/CardRenderResult.cs` — not in `DashSpec.Core.Layout`
  as the decision placed them. The shell grid is not a scope of this plane
  (`presentation/layout/host-shell-slot-plane`, `presentation/layout/assembled-slot-plane`).
  Tests: `tests/DashSpec.Core.Tests/LayoutSlotEngineTests.cs`,
  `tests/DashSpec.Core.Tests/CardInteriorSlotPlanTests.cs`,
  `tests/DashSpec.Core.Tests/SlotPlaneBuilderTests.cs`.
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
      - src/DashSpec.Execution.Runtime/LayoutSlotContentKind.cs
      - src/DashSpec.Execution.Runtime/CardInteriorSlotPlan.cs
      - src/DashSpec.Execution.Runtime/SlotPlaneBuilder.cs
      - src/DashSpec.Modeling.Parse/Layout/SlotPlane.fs
      - src/DashSpec.Presentation/Components/PlacementSlotGrid.razor
      - src/DashSpec.Presentation/Components/PlacementSlot.razor
      - src/DashSpec.Surface.Blazor/Services/Presentation/ILayoutSlotRendererRegistry.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/LayoutSlotRendererRegistry.cs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardSectionBoard.razor
      - src/DashSpec.Surface.Blazor/Components/Dashboard/HostSectionBoardSlot.razor
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardFiltersSection.razor
      - src/DashSpec.Surface.Blazor/Services/Rendering/CardRenderService.cs
      - src/DashSpec.Viz/CardRenderResult.cs
      - tests/DashSpec.Core.Tests/LayoutSlotEngineTests.cs
      - tests/DashSpec.Core.Tests/CardInteriorSlotPlanTests.cs
      - tests/DashSpec.Core.Tests/SlotPlaneBuilderTests.cs
    exclude: []

decision:
  what: >-
    One canonical slot plane for the host grid and the card grid (concepts in the table
    below). Invariant: the host reads the slot list ordered by placement, and render dispatch is
    by `(Scope, content kind)` via registries — not ad-hoc Razor branches per feature. Changed by
    `presentation/layout/assembled-slot-plane`: the list is the assembled `SlotPlane`
    (`SlotPlaneBuilder`, once per document revision), a slot's tenant is a node of the document
    wiring graph, and the dispatch key is `(Scope, Node.Kind)`
    (`ILayoutSlotRendererRegistry.Supports`). The slot plane is composition only: SQL and chart
    building stay at card/slot compile time, where `CardRenderService` builds payloads per diagram
    slot (`CardRenderResult`, `InteriorSlotRenders`); the host materializes the slot list and
    calls the filter / viz / card registries; plugins bring viz and filter widgets registered
    by plugin id. The composition contract of `presentation/card-interior/multi-slot` (card
    interior + plugins) is a subset of this plane.
  trade_off: ""

alternatives: []

invariants:
  - id: layout-slot.dispatch-by-scope-and-content-kind
    rule: >-
      The host reads the slot list ordered by placement and dispatches rendering by
      `(Scope, content kind)` — now `(Scope, Node.Kind)` of the slot's graph node — through
      registries, not through ad-hoc Razor branches per feature.
    enforcement: manual
  - id: layout-slot.plane-is-composition-only
    rule: >-
      SQL and chart building stay at card/slot compile time; the slot plane does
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
  - target: presentation/layout/assembled-slot-plane
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/LayoutSlotDescriptor.cs
        member: LayoutSlotDescriptor
      role: subject
      invariants: [layout-slot.dispatch-by-scope-and-content-kind]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/LayoutSlotEngine.cs
        member: LayoutSlotEngine
      role: subject
      invariants: [layout-slot.dispatch-by-scope-and-content-kind]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardInteriorSlotPlan.cs
        member: CardInteriorSlotPlan
      role: subject
      invariants: [layout-slot.dispatch-by-scope-and-content-kind]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/SlotPlane.fs
        member: Slot
      role: subject
      invariants: [layout-slot.dispatch-by-scope-and-content-kind]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/ILayoutSlotRendererRegistry.cs
        member: ILayoutSlotRendererRegistry
      role: enforces
      invariants: [layout-slot.dispatch-by-scope-and-content-kind]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/LayoutSlotRendererRegistry.cs
        member: LayoutSlotRendererRegistry.Supports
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
        file: src/DashSpec.Surface.Blazor/Components/Dashboard/HostSectionBoardSlot.razor
        member: HostSectionBoardSlot
      role: subject
      invariants: [layout-slot.renderer-does-not-compile-sql]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardSectionBoard.razor
        member: DashboardSectionBoard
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
        member: PlanHostSectionBoard_emits_card_nest_and_group_slots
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
| **Scope** | Where the grid lives: `HostSectionBoard`, `HostPageToolbar`, `CardInterior`, `CardFilterChrome` (`LayoutSlotScope`, `src/DashSpec.Modeling.Parse/Layout/SlotPlane.fs`) |
| **Token** | Cell ref from bracket board (`usage_date:2`, `main`, `drill`, card id) — `LayoutSlotDescriptor.Token` in the planner output |
| **Placement** | `row / col / span` on a column grid; in the assembled plane — per viewport class (`PlacementVariants`: `Wide` / `Mid` / `Narrow`) |
| **Content kind** | What may occupy the slot: `Card`, `Nest`, `Group`, `Filter`, `PrimaryDiagram`, `SecondaryDiagram` (`LayoutSlotContentKind`); the render dispatches by the kind of the slot's graph node (`WiringNodeKind`) |
| **Renderer** | Plugin or host shell that paints the slot; **does not** compile SQL |

Now (per `presentation/layout/assembled-slot-plane`): the slot list the host reads is the assembled
`SlotPlane` (`SlotPlaneBuilder.Build`); a slot (`Slot`) holds a document wiring graph node, its
placement variants, its scope and provenance; `LayoutSlotDescriptor` remains the planners' output.

## Data vs display

| Layer | Responsibility |
|-------|----------------|
| **Parse / Core** | Boards, tokens, placements, binds, diagram slot map; the model records `Slot`, `SlotPlane`, `LayoutSlotScope` (`SlotPlane.fs`) |
| **Execution** | Planners (`LayoutSlotEngine`, `CardInteriorSlotPlan`) and the assembly (`SlotPlaneBuilder`) — `src/DashSpec.Execution.Runtime` |
| **Host** | Reads the assembled plane → calls the filter / viz / card registries (`ILayoutSlotRendererRegistry.Supports(scope, kind)`) |
| **Payloads** | `CardRenderService` builds payloads per diagram slot (`CardRenderResult`, `InteriorSlotRenders`) — `src/DashSpec.Surface.Blazor/Services/Rendering`, `src/DashSpec.Viz` (not in Execution) |
| **Plugins** | Viz + filter widgets; register by plugin id |

Author mental model: **two nested grids** (host → card), same slot rules.

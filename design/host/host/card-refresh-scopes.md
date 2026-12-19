---
type: ADR
schema_version: 2
title: "Host refresh scopes for click effects"
description: >-
  The refresh kind that Core derives from parsed click effects is mapped to a Host refresh
  coordinator method: a click refreshes the report, the card interior slots or nothing — never
  always the full card.
status: accepted
implementation: >-
  Implemented. `CardInteractionRefresh` has four values — `None`, `Report`, `CardLocal`,
  `CardInteriorSlots`; `CardClickRefreshPlanner.Plan` returns `CardLocal` for effects that set only
  card-local filters. The coordinator methods `RefreshDashboardAsync`, `RefreshCardLocalAsync`,
  `RefreshSingleCardAsync` and `RefreshCardInteriorSlotsAsync` live in
  src/DashSpec.Surface.Blazor/Services/Presentation/DashboardRefreshCoordinator.cs;
  `DashboardPageController.ApplyCardClickNavigationAsync` dispatches through them, and the planner is
  covered by CardClickRefreshPlannerTests. The `ApplyFilters` path of the table is
  `DashboardPageController.ApplyFiltersAsync`. No test covers the coordinator mapping itself.
language: en-US
tags: [dashspec, adr, host]

dod:
  domain: host
  object: host
  decision: card-refresh-scopes

boundaries:
  why: >-
    `DashboardRefreshCoordinator` used to always run a CardFull refresh (Loading + Busy + primary
    SQL), although parsed click effects already imply different refresh semantics
    ([presentation/card-click/bounded-interactions](../../presentation/card-click/bounded-interactions.md)).
    Core exposes `CardClickRefreshPlanner` → `CardInteractionRefresh`.
  when: >-
    Applies to how Host maps `CardInteractionRefresh` to coordinator methods and to two Host-only
    refresh scopes that do not come from `on click` (local filter apply on a card, plugin action
    `RefreshCard`). It does not describe the author workflow: authors read the authoring guide
    (docs/AUTHORING_GUIDE_RU.md), not this decision.
  where:
    include:
      - src/DashSpec.Execution.Runtime/CardClickRefreshPlanner.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/DashboardRefreshCoordinator.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
      - src/DashSpec.Surface.Blazor/Services/Rendering/CardRenderService.cs
      - src/DashSpec.Viz/Platform/ICardRenderer.cs
      - tests/DashSpec.Core.Tests/CardClickRefreshPlannerTests.cs
    exclude: []

decision:
  what: >-
    The coordinator method follows `CardInteractionRefresh`: `Report` → `RefreshDashboardAsync`
    (the `ApplyFiltersAsync` path), with `Card.Loading` / `Busy`; `CardLocal` →
    `RefreshCardLocalAsync`, with `Card.Loading` / `Busy`; `CardInteriorSlots` →
    `RefreshCardInteriorSlotsAsync`, without `Card.Loading` / `Busy`; `None` → no refresh.
    `CardLocal` also comes from a click whose effects set only card-local filters. Host-only
    triggers that do not come from `on click`: local filter apply on a card → `RefreshCardLocalAsync`
    (`ApplyCardFiltersAsync`); plugin action `RefreshCard` → `RefreshSingleCardAsync` (CardFull).
    For `CardInteriorSlots`, Host calls `ICardRenderer.RenderInteriorSlotsAsync` and applies
    `CardCellDrillOverlay` on the compile of its target drill slot. A new click effect is added to
    the effect table of the click decision and to `CardClickRefreshPlanner` first, then wired in Host.
  trade_off: ""

alternatives: []

invariants:
  - id: card-refresh.kind-decided-by-core-planner
    rule: >-
      The refresh kind is decided by `CardClickRefreshPlanner` in Core; Host only maps it to a
      coordinator method.
    enforcement: test
  - id: card-refresh.interior-slots-without-loading
    rule: >-
      A `CardInteriorSlots` refresh goes through `RefreshCardInteriorSlotsAsync` and does not set
      `Card.Loading` / `Busy`.
    enforcement: manual
  - id: card-refresh.plugin-action-is-full-card
    rule: >-
      The plugin action `RefreshCard` is a CardFull refresh through `RefreshSingleCardAsync`.
    enforcement: manual
  - id: card-refresh.drill-overlay-on-drill-slot-only
    rule: >-
      `CardCellDrillOverlay` is applied on the compile of its target drill slot only; an overlay
      without a target slot (legacy form) goes to every non-primary slot of the card
      (`presentation/card-click/sourced-clicks`).
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/card-click/bounded-interactions
    kind: extends
  - target: presentation/card/cell-drill-tabular-payload
    kind: complements
  - target: presentation/card-interior/multi-slot
    kind: complements
  - target: presentation/card-click/sourced-clicks
    kind: complements
  - target: presentation/card/chrome-contributor-family
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardClickRefreshPlanner.cs
        member: CardClickRefreshPlanner.Plan
      role: enforces
      invariants: [card-refresh.kind-decided-by-core-planner]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/DashboardRefreshCoordinator.cs
        member: DashboardRefreshCoordinator.RefreshCardInteriorSlotsAsync
      role: enforces
      invariants: [card-refresh.interior-slots-without-loading]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
        member: DashboardPageController.ApplyCardClickNavigationAsync
      role: subject
      invariants:
        - card-refresh.kind-decided-by-core-planner
        - card-refresh.drill-overlay-on-drill-slot-only
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Rendering/CardRenderService.cs
        member: CardRenderService.RenderInteriorSlotsAsync
      role: subject
      invariants: [card-refresh.interior-slots-without-loading]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardClickRefreshPlannerTests.cs
        member: CardClickRefreshPlannerTests
      role: enforces
      invariants: [card-refresh.kind-decided-by-core-planner]
---

## Mapping Core refresh kinds to the coordinator

| `CardInteractionRefresh` (Core) | Coordinator | `Card.Loading` / `Busy` |
|---------------------------------|-------------|-------------------------|
| `Report` | `RefreshDashboardAsync` (through `ApplyFiltersAsync`) | yes |
| `CardLocal` | `RefreshCardLocalAsync` | yes |
| `CardInteriorSlots` | `RefreshCardInteriorSlotsAsync` | **no** |
| `None` | — | no |

## Host-only scopes

These do not come from `on click`:

| Trigger | Coordinator |
|---------|-------------|
| Local filter apply on card | `RefreshCardLocalAsync` |
| Plugin action `RefreshCard` | `RefreshSingleCardAsync` (**CardFull**) |
| Command directive that switches a card view (`DashboardPageController.ApplyCommandDirectivesAsync`) | `RefreshSingleCardAsync` |
| Viewer preference change (`DashboardRefreshCoordinator.OnViewerPreferencesChanged`, `presentation/viewer/local-overrides`) | `RefreshCardsAsync` for the affected cards |

## Execution

- `CardInteriorSlots`: `ICardRenderer.RenderInteriorSlotsAsync` + `CardCellDrillOverlay` on the
  compile of its target drill slot; an overlay without a target slot (legacy form) goes to every
  non-primary slot of the card (`CardRenderService.RenderSecondarySlotsAsync`,
  `presentation/card-click/sourced-clicks`).

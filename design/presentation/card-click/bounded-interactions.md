---
type: ADR
schema_version: 2
title: "Bounded `on click` interactions"
description: >-
  Click interactivity on a card is a fixed whitelist of effects (`show`, `set`, `drill table`,
  `goto`) declared inline as `on click { … }`, instead of a behaviour file, CSX or a widget
  registry.
status: accepted
implementation: >-
  v1 implemented; amended by `language/card/display-vocabulary-no-as` (`show below list data
  from tooltip` instead of `show below as list from tooltip`). Since v1 the effect union in
  code (`CardClickEffect`) has grown: `goto page`, `goto entry` with `preserving filters`,
  `focus <phase>`, `invoke <handler>`; sourced click handlers (`CardClickHandler`) were added.
  No validation that a `goto tab` target exists was found: `DashboardPageController` assigns
  the active tab directly. An unknown `set` filter fails document validation
  (`ClickBindingAnalyzer`).
language: en-US
tags: [dashspec, adr, presentation]

dod:
  domain: presentation
  object: card-click
  decision: bounded-interactions

boundaries:
  why: >-
    Interactivity in DashSpec pulls in different directions: inspect (hover tooltip) is
    read-only; select + present (click → list / kv to copy) is a sticky detail zone; act (click →
    set filter, goto tab) is navigation. `.dashbehaviour`, CSX and `widgets { }` carry the risk
    of a mini-language, so a whitelist of effects on the card is needed.
  when: >-
    Applies to the `on click` block of a card. Hover stays inspect / tooltip
    (`presentation/tooltip/inspect-tooltip-presentation-split`); a separate `on hover` is not
    introduced. v1 ships the `below` placement only; `above`, `left`, `right` and an explicit
    `on cell click` for multi-handler cases are follow-ups, and new placements are added only
    by amending this decision.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Card/CardClickParser.fs
      - src/DashSpec.Modeling.Parse/Card/CardTypes.fs
      - src/DashSpec.Execution.Runtime/CardClickRefreshPlanner.cs
      - src/DashSpec.Execution.Runtime/ClickBindingAnalyzer.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/CardSelectionDetail.razor
      - src/DashSpec.Host/Plugins/Builtins/OnClickInteractionService.cs
      - tests/DashSpec.Core.Tests/CardClickBehaviourTests.cs
      - tests/DashSpec.Core.Tests/CardClickRefreshPlannerTests.cs
    exclude: []

decision:
  what: >-
    Pointer intents (v1): inspect — hover — `presentation.inspect`; select + show — click —
    `on click { show … }`; navigate — click — `on click { set …; goto tab … }`. Only
    whitelisted effects: `show <placement> <variant> data from <source> [copy]` updates only
    the sticky detail in the card body, without a second SQL query; `set <filter> from
    x|y|value` writes the report FilterState → every card bound to these filters (like «Apply»);
    `drill table from cell` plus at least one `set <filter> from x|y|value` re-queries only the
    non-primary diagram slots of that card (`data for …`) — the primary diagram and the toolbar
    do not change; `goto tab <id>` / `page` / `entry` navigates, filters follow the
    `goto entry preserving` rules. `set` inside `drill table` binds the cell to the SQL drill
    slot; it is not a toolbar write. `data from` is the explicit source binding of `show` and is
    not to be confused with `set … from x|y|value` (filter write) or with the placement (where
    to show). Host implements the effect table through `CardClickRefreshPlanner`: one scope per
    click; authors do not set the scope with a separate keyword. Placement is anchored to the
    card body, relative to the viz slot (diagram + legend): v1 — `below`, a selection strip
    under the viz inside the card; not a tab-level side panel and not an offset from the
    clicked pixel. Host infers cell / point / bar from the diagram kind (heatmap → cell).
    Validation: a `set` filter must exist in the resolved filter index; a `goto tab` target
    must exist on the dashboard; the `from` field whitelist is `x`, `y`, `value` (`data from`
    belongs to `show` only); a duplicate `on click` on a card is an error.
  trade_off: >-
    Instead of a general behaviour language the card gets a fixed list of effects: there is no
    multi-column table widget in v1 (use a detail tab), and a new placement requires amending
    this decision.

alternatives:
  - id: dashbehaviour-file
    option: ".dashbehaviour file."
    why: The inline form is sufficient.
  - id: csx-expressions
    option: CSX / expressions.
    why: Security and a mini-PL.
  - id: widgets-registry
    option: "`widgets { }` registry."
    why: Declarations smell.
  - id: on-hover-actions
    option: "`on hover` actions."
    why: Hover is the inspect layer.
  - id: multi-column-table-widget
    option: Multi-column table widget.
    why: Use a detail tab / v2.

invariants:
  - id: card-click.effects-whitelisted
    rule: >-
      Only `show`, `set`, `drill table` and `goto` effects exist on a card; there is no
      `on hover`, no behaviour file, no CSX and no widget registry.
    enforcement: manual
  - id: card-click.show-no-requery
    rule: >-
      `show` updates only the sticky detail in the card body and triggers no SQL re-query.
    enforcement: test
  - id: card-click.set-writes-report-filter-state
    rule: >-
      `set` writes the report FilterState and refreshes every card bound to those filters; `set`
      inside `drill table` binds the cell to the drill slot and re-queries only the non-primary
      diagram slots of this card.
    enforcement: test
  - id: card-click.set-filter-must-exist
    rule: >-
      Every `set` names a filter that exists in the resolved filter index.
    enforcement: test
  - id: card-click.set-from-field-whitelist
    rule: >-
      The `from` field of `set` is `x`, `y` or `value`; `data from` belongs to `show` only.
    enforcement: manual
  - id: card-click.goto-target-must-exist
    rule: >-
      The tab named by `goto tab` exists on the dashboard.
    enforcement: manual
  - id: card-click.single-handler-per-card
    rule: >-
      A second `on click` block on the same card is a parse error.
    enforcement: manual
  - id: card-click.placement-below-v1
    rule: >-
      `show` placement is anchored to the card body relative to the viz slot; v1 supports
      `below` only, and new placements are added only by amending this decision.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/tooltip/inspect-tooltip-presentation-split
    kind: complements
  - target: presentation/layout/single-declaration-and-layout-ids
    kind: complements
  - target: language/document/authoring-layers
    kind: complements
  - target: language/card/display-vocabulary-no-as
    kind: constrains

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardTypes.fs
        member: CardClickBehaviour
      role: subject
      invariants: [card-click.effects-whitelisted]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardTypes.fs
        member: CardDefinition.ClickBehaviour
      role: subject
      invariants: [card-click.single-handler-per-card]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardClickParser.fs
        member: CardClickParser.parseClickBlock
      role: enforces
      invariants:
        - card-click.effects-whitelisted
        - card-click.set-from-field-whitelist
        - card-click.single-handler-per-card
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardClickRefreshPlanner.cs
        member: CardClickRefreshPlanner.Plan
      role: enforces
      invariants:
        - card-click.show-no-requery
        - card-click.set-writes-report-filter-state
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ClickBindingAnalyzer.cs
        member: ClickBindingAnalyzer.Validate
      role: enforces
      invariants: [card-click.set-filter-must-exist]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
        member: DashboardPageController.ApplyCardClickNavigationAsync
      role: enforces
      invariants:
        - card-click.set-writes-report-filter-state
        - card-click.goto-target-must-exist
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/CardSelectionPresenter.cs
        member: CardSelectionPresenter
      role: enforces
      invariants: [card-click.show-no-requery]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Dashboard/CardSelectionDetail.razor
        member: CardSelectionDetail
      role: subject
      invariants: [card-click.placement-below-v1]
    - anchor:
        family: code
        file: src/DashSpec.Host/Plugins/Builtins/OnClickInteractionService.cs
        member: OnClickInteractionService
      role: subject
      invariants: [card-click.goto-target-must-exist]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardClickBehaviourTests.cs
        member: Parse_on_click_unknown_bind_filter_fails_validation_loudly
      role: enforces
      invariants: [card-click.set-filter-must-exist]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardClickBehaviourTests.cs
        member: Parse_on_click_drill_table_from_cell_binds_filters
      role: enforces
      invariants: [card-click.set-writes-report-filter-state]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardClickRefreshPlannerTests.cs
        member: CardClickRefreshPlannerTests
      role: enforces
      invariants:
        - card-click.show-no-requery
        - card-click.set-writes-report-filter-state
---

## Syntax (inline on card)

```text
card peak_apps {
  title = "№2 …"
  on click {
    show below list data from tooltip copy
  }
  diagram demo_stakeholder_peak_apps_heatmap
  …
}
```

```text
on click {
  show below kv data from cell copy
  set usage_date from x
  set user_name from y
  goto tab detail
}
```

## Whitelist effects (v1)

| Effect | Grammar | What it updates (spec semantics) |
|--------|---------|-----------------------------------|
| **show** | `show <placement> <variant> data from <source> [copy]` | Only the sticky detail in the card body; **no** second SQL query |
| **set** | `set <filter> from x\|y\|value` | **FilterState** of the report → all cards with `bind` on these filters (like «Apply») |
| **drill table** | `drill table from cell` + `set <filter> from x\|y\|value` (≥1) | Only the **non-primary** diagram slots of this card (`data for …`); the primary diagram and the toolbar **do not** change |
| **goto** | `goto tab <id>` / `page` / `entry` | Navigation; filters follow the `goto entry preserving` rules |

Host implements the table through `CardClickRefreshPlanner` (Core); authors **do not** set the
scope with a separate keyword.

```text
on click
  drill table from cell
  set usage_date from x
  set app_name from y
end click
```

`set` inside `drill table` binds the cell to the SQL **drill slot**; it is not a toolbar write.

### `show` slots

```text
show <placement> <variant> data from <source> [copy]
```

| Slot | v1 parse | v1 host | follow-up |
|------|----------|---------|-----------|
| **placement** | `below` | strip under viz | `above`, `left`, `right` |
| **variant** | `list`, `kv`, `plain` | list / kv | — |
| **source** | `tooltip`, `cell` | yes | — |

**`data from`** — the explicit binding of the source (what to show). Not to be confused with:

- **`set … from x|y|value`** — a filter write;
- **placement** — where to show (card body / viz).

**`from cell`** without `data` — a deprecated alias for one release.

Legacy forms: `show below as list` / `show below list from tooltip` →
`show below list data from tooltip`. For `show list from tooltip` the list is split by
`tooltip_split`; **copy** → selectable UI. Effects are applied top-down; the re-query scope is
`CardInteractionRefresh` from Core (one scope per click).

### Placement anchor — relative to what?

**Card** (spec `card { }`) = host `<article class="card">`:

```text
┌─ card (layout slot on tab board) ─────────────┐
│  card-head: title, local filters, chips       │
│  ┌─ viz slot (diagram + legend) ───────────┐  │
│  │  heatmap / chart / table                │  │
│  └─────────────────────────────────────────┘  │
│  selection strip (show below, v1)             │
└───────────────────────────────────────────────┘
```

- **Card ≠ diagram.** The diagram is the visualization inside the card. Title, filters, legend
  and selection are parts of the card.
- **`from cell`** is a **data source** (`data from cell`), **not** a placement anchor.
- A **hover popover at a cell** is inspect
  (`presentation/tooltip/inspect-tooltip-presentation-split`), not `show left|right`.

**Placement** is anchored to the **card body**, relative to the **viz slot** (the diagram area +
legend):

| placement | Meaning |
|-----------|---------|
| `below` | selection strip **under the viz** (inside card, v1) |
| `above` | selection strip **between card-head and viz** |
| `left` | card body **split**: `[ selection \| viz ]` |
| `right` | card body **split**: `[ viz \| selection ]` |

Not a tab-level side panel, not an offset from the clicked pixel. A split needs min-width /
interior layout headroom — the host may downgrade to `below` on a narrow viewport (follow-up).

New placements only via an amendment of this decision.

### Diagram kind → click target

The host infers cell / point / bar from the diagram kind (heatmap → cell). An explicit
`on cell click` is a follow-up if a multi-handler is needed.

## Examples

### demo stakeholder — copy list

```text
card stakeholder_peak_apps ref E {
  on click {
    show below list data from tooltip copy
  }
  diagram demo_stakeholder_peak_apps_heatmap
  …
}
```

### Drill-down (parse v1, host applies set + goto)

```text
on click {
  set usage_date from x
  set user_name from y
  goto tab detail
}
```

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
  Current state. Effects parsed by `CardClickParser.parseClickBlock`: `show below as
  list|plain|kv from tooltip|cell [copy] [split = "…"]`, `set` / `add <filter> from x|y|value`,
  `drill table <slot>[.<payload>]` with at least one `set`, `goto section <id>` | `page <id>` |
  `entry <id> [preserving filters <list>]`, `focus <phase>`, `invoke` / `run <handler>(args)`,
  and phrase lines (`language/phrase/templates-and-scopes`); `on cell click …` parses as a
  sourced handler with the source `cell` (`presentation/card-click/sourced-clicks`). Not in the
  code: the `as`-less `show … data from …` form of
  `language/card/display-vocabulary-no-as` (the parser rejects it; the tests use the `as` form),
  placements other than `below`, and any check that a `goto section` target exists
  (`DashboardPageController.ApplyCardClickNavigationAsync` assigns `ActiveSectionId` directly; no
  test). An unknown `set` filter fails document validation
  (`ClickBindingAnalyzer`; test `Parse_on_click_unknown_bind_filter_fails_validation_loudly`);
  a duplicate `on click` is a parse error (CardParser; no test found). The `set` scope follows
  `presentation/filter/click-set-target-scope` (tests CardClickRefreshPlannerTests,
  CardClickFilterScopeTests).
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
    `on click { show … }`; navigate — click — `on click { set …; goto … }`. Only whitelisted
    effects: `show <placement> <variant> data from <source> [copy]` updates only the sticky
    detail in the card body, without a second SQL query; `set <filter> from x|y|value` writes
    the filter in the scope resolved from the source card
    (`presentation/filter/click-set-target-scope`): the report FilterState → every card bound to
    these filters (like «Apply»), or the card-local state when the filter is declared inside the
    card; `drill table <slot>` plus at least one `set <filter> from x|y|value` re-queries only
    the non-primary diagram slots of that card (`data for …`) — the primary diagram and the
    toolbar do not change (the slot is required since
    `presentation/card-click/sourced-clicks`); `goto section <id>` / `page` / `entry` navigates,
    filters follow the `goto entry preserving` rules. `set` inside `drill table` binds the cell
    to the SQL drill slot; it is not a toolbar write. `data from` is the explicit source binding
    of `show` and is not to be confused with `set … from x|y|value` (filter write) or with the
    placement (where to show). Host implements the effect table through
    `CardClickRefreshPlanner`: one scope per click; authors do not set the scope with a separate
    keyword. Placement is anchored to the card body, relative to the viz slot (diagram +
    legend): v1 — `below`, a selection strip under the viz inside the card; not a tab-level side
    panel and not an offset from the clicked pixel. Host infers cell / point / bar from the
    diagram kind (heatmap → cell). Validation: a `set` filter must exist in the resolved filter
    index; a `goto section` target must exist on the dashboard; the `from` field whitelist is
    `x`, `y`, `value` (`data from` belongs to `show` only); a duplicate `on click` on a card is
    an error.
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
      Only the whitelisted effects exist on a card: `show`, `set`, `drill table`, `goto`
      (`section` / `page` / `entry`), `focus` (`language/report/scale-pages-gates-and-suites`),
      `invoke` / `run` and phrase lines (`language/phrase/templates-and-scopes`); there is no
      `on hover`, no behaviour file, no CSX and no widget registry.
    enforcement: manual
  - id: card-click.show-no-requery
    rule: >-
      `show` updates only the sticky detail in the card body and triggers no SQL re-query.
    enforcement: test
  - id: card-click.set-writes-report-filter-state
    rule: >-
      `set` writes the filter in its declared scope (`presentation/filter/click-set-target-scope`):
      the report FilterState with a refresh of every card bound to those filters, or the
      card-local state of the source card; `set` inside `drill table` binds the cell to the drill
      slot and re-queries only the non-primary diagram slots of this card.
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
      The section named by `goto section` exists on the dashboard.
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
  - target: presentation/card-click/sourced-clicks
    kind: complements
  - target: presentation/filter/click-set-target-scope
    kind: constrains
  - target: language/phrase/templates-and-scopes
    kind: complements
  - target: language/report/author-navigation-surface
    kind: complements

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

The examples below use the syntax at decision time; the current form — see
`language/card/structured-card-and-report-composition` and
`presentation/card-click/sourced-clicks`. Now: the card block closes with `end card`, the click
block is `on click … end click`, and `goto tab <id>` is written `goto section <id>` (tests
`Parse_on_click_goto_and_set_filters`, `Parse_on_click_drill_table_from_cell_binds_filters`,
tests/DashSpec.Core.Tests/CardClickBehaviourTests.cs).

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
| **set** | `set <filter> from x\|y\|value` | **FilterState** of the report → all cards with `bind` on these filters (like «Apply»); a filter local to the card → the card's own state (`presentation/filter/click-set-target-scope`) |
| **drill table** | `drill table <slot>` + `set <filter> from x\|y\|value` (≥1); v1 form — `drill table from cell`; the slot is required since `presentation/card-click/sourced-clicks` | Only the **non-primary** diagram slots of this card (`data for …`); the primary diagram and the toolbar **do not** change |
| **goto** | `goto section <id>` (written `goto tab <id>` at decision time) / `page` / `entry` | Navigation; filters follow the `goto entry preserving` rules |

Host implements the table through `CardClickRefreshPlanner` (Core); authors **do not** set the
scope with a separate keyword.

Now (`CardClickParser.parseClickBlock`, src/DashSpec.Modeling.Parse/Card/CardClickParser.fs).
The parsed grammar of `show` is `show below as list|plain|kv from tooltip|cell [copy]
[split = "…"]` — the `data from` form is not implemented
(`language/card/display-vocabulary-no-as`; the "Legacy forms" paragraph below describes its
target). Since v1 the block also parses `focus <phase>`
(`language/report/author-navigation-surface`), `invoke` / `run <handler>(name = value, …)` and
phrase lines (`language/phrase/templates-and-scopes`), and `goto entry <id> preserving filters
<list>`; `add` is accepted as a synonym of `set`. The refresh kinds are `None`, `CardLocal`,
`CardInteriorSlots`, `Report` (`host/host/card-refresh-scopes`).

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

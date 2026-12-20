---
type: ADR
schema_version: 2
title: "Cell drill via table + tabular payload sources"
description: >-
  Canonical cell drill is a table diagram fed by selection state, not a Host-parsed tooltip string; diagram
  families consume tabular rows, and a string tooltip is a hover transport, not a drill database.
status: accepted
implementation: >-
  Current state (pilot). In the code: the click → filter resolution in Execution
  (`HeatmapCellFilterResolver.BuildOverlay`, `ApplyToUi`; the filter scope follows
  `presentation/filter/click-set-target-scope`), the per-card overlay `CardCellDrillOverlay`,
  session state `CardCellDrillState` (`ICardCellDrillState`), and the table payload builder
  `TablePayloadBuilder` (called from `ChartDataBuilder`; no test found for it). Tests:
  CardClickFilterScopeTests (`Local_set_updates_card_state_without_changing_session_state`,
  `Session_set_updates_session_state_for_non_local_filter`). `CardSelectionPresenter` and
  `CardSelectionDetail.razor` still exist in DashSpec.Surface.Blazor and keep the list / kv
  strip; `show below as list|plain|kv from tooltip|cell [copy]` still parses (the `data from`
  form does not); phases `browse` / `detail` and `focus <phase>` are parsed
  (CardVisibilityAndPhaseTests). Not in the code: a `CellDrillContext` type, a test of click →
  filter state → table row count, a golden table payload from a JSON fixture, and the carrier of
  the draft `language/data-source/structured-sources` (`datasource file`, `format json|csv`,
  `ITabularSource` are not found). Not checked here: the demo SQL views for cell drill and the
  phases of the overview spec (another repository).
language: en-US
tags: [dashspec, adr, presentation]

dod:
  domain: presentation
  object: card
  decision: cell-drill-tabular-payload

boundaries:
  why: >-
    Heatmap drill-down often uses SQL `STRING_AGG` columns on the heatmap row, a `@tooltip` entity rendering a
    string for hover, and the Host parsing that string (`split`, newline → «пик в …»), building Russian
    headlines (`CardSelectionPresenter`) and rendering `<ul>` outside the viz plugin stack. This duplicates
    what table diagrams already do (detail tab, stakeholder phases) and keeps product semantics in the Host
    instead of spec + Execution.
  when: >-
    Applies to cell drill of heatmap / matrix cards («список пар host:user (и метаданные ячейки)») and to what
    diagram families consume.
  where:
    include:
      - src/DashSpec.Execution.Runtime/HeatmapCellFilterResolver.cs
      - src/DashSpec.Execution.Runtime/CardCellDrillOverlay.cs
      - src/DashSpec.Execution.Runtime/TablePayloadBuilder.cs
      - src/DashSpec.Execution.Runtime/ChartDataBuilder.cs
      - src/DashSpec.Modeling.Parse/Card/CardTypes.fs
      - src/DashSpec.Surface.Blazor/Services/Presentation/CardCellDrillState.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/CardSelectionPresenter.cs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/CardSelectionDetail.razor
      - tests/DashSpec.Core.Tests/CardClickFilterScopeTests.cs
    exclude: []

decision:
  what: >-
    Canonical drill UX = table diagram + selection state. Spec: `phase browse` (heatmap) + `phase detail`
    (table), or `nest` child table card. Click: `on click { set <filter> from x|y; focus detail }` — no
    domain headlines in the Host. SQL / carrier: row-oriented view or payload (`host_name`, `user_sam`,
    optional `peak_bucket_hhmm`). Title: card `title` / display bindings, not `CardSelectionPresenter`. Hover:
    keep `@tooltip` for compact inspect; SQL may slim once table drill exists. Execution SSOT: diagram families
    consume tabular rows; string tooltips are a hover transport, not a drill database. Pilot (demo):
    `peak_concurrent_proxy` and `activity_*` heatmaps get drill views + phase/table and drop `show below as
    list from tooltip`. Soft deprecation: `show below as list|plain|kv from tooltip` remains for copy-only
    strips; new demo cards should not add Host-formatted list drill. Over time remove from the Host the
    `CardSelectionPresenter` headline/split logic for migrated cards; keep thin `CardSelectionDetail` only
    until list-from-tooltip is retired.
  trade_off: ""

alternatives: []

invariants:
  - id: cell-drill.click-set-filter-no-host-headlines
    rule: >-
      Cell drill is `on click { set <filter> from x|y; focus detail }` resolved into filter state; the Host
      builds no domain headlines for it.
    enforcement: test
  - id: cell-drill.tabular-rows-not-strings
    rule: >-
      Diagram families consume tabular rows; string tooltips are a hover transport, not a drill database.
    enforcement: manual
  - id: cell-drill.wire-keys-over-display-labels
    rule: >-
      `set filter from x` must not use formatted `date.short` / `time.short` labels: a click carries wire
      keys (UTC bucket, `DateOnly`, raw dimension ids), not only display `XLabel`/`YLabel`.
    enforcement: manual
  - id: cell-drill.title-from-card-title-or-display-bindings
    rule: >-
      Drill title comes from card `title` / display bindings, not from `CardSelectionPresenter`.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/card-click/bounded-interactions
    kind: complements
  - target: presentation/tooltip/inspect-tooltip-presentation-split
    kind: complements
  - target: language/report/scale-pages-gates-and-suites
    kind: complements
  - target: host/host/presentation-layering
    kind: complements
  - target: language/data-source/sql-datasource-carriers
    kind: complements
  - target: presentation/layout/board-nest
    kind: complements
  - target: presentation/display/bindings
    kind: complements
  - target: language/data-source/structured-sources
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/HeatmapCellFilterResolver.cs
        member: HeatmapCellFilterResolver.BuildOverlay
      role: enforces
      invariants: [cell-drill.click-set-filter-no-host-headlines]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/HeatmapCellFilterResolver.cs
        member: HeatmapCellFilterResolver.ApplyToUi
      role: enforces
      invariants: [cell-drill.wire-keys-over-display-labels]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardCellDrillOverlay.cs
        member: CardCellDrillOverlay
      role: enforces
      invariants: [cell-drill.click-set-filter-no-host-headlines]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/CardCellDrillState.cs
        member: CardCellDrillState
      role: enforces
      invariants: [cell-drill.click-set-filter-no-host-headlines]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardTypes.fs
        member: CardClickBehaviour
      role: subject
      invariants: [cell-drill.click-set-filter-no-host-headlines]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/TablePayloadBuilder.cs
        member: TablePayloadBuilder
      role: enforces
      invariants: [cell-drill.tabular-rows-not-strings]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/CardSelectionPresenter.cs
        member: CardSelectionPresenter
      role: exception
      invariants: [cell-drill.title-from-card-title-or-display-bindings]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Dashboard/CardSelectionDetail.razor
        member: CardSelectionDetail
      role: exception
      invariants: [cell-drill.title-from-card-title-or-display-bindings]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardClickFilterScopeTests.cs
        member: Local_set_updates_card_state_without_changing_session_state
      role: enforces
      invariants: [cell-drill.click-set-filter-no-host-headlines]
---

## How the drill looked before the decision (example)

```text
Product A · 08:00 · 17 однов. · пик в 05:55

WS-001: user01
…
```

## Canonical drill — layers and responsibility

The `on click { … }` snippets below use the syntax at decision time; the current form — see
`language/card/structured-card-and-report-composition`. Now: the block is `on click … end click`
with the effects `set <filter> from x|y|value` and `focus <phase>` (tests CardClickBehaviourTests,
CardVisibilityAndPhaseTests); a tooltip is a unit `module tooltip <id>` or an inline `tooltip <id>`
block on the card, bound by `inspect` (`use tooltip <id>`); the card gets its rows from
`data flow`, there is no `datasource` key in the card grammar.

For «список пар host:user (и метаданные ячейки)» this is the canonical v2 pattern:

| Layer | Responsibility |
|-------|----------------|
| **Spec** | `phase browse` (heatmap) + `phase detail` (table), or `nest` child table card (`presentation/layout/board-nest`) |
| **Click** | `on click { set <filter> from x\|y; focus detail }` (`presentation/card-click/bounded-interactions`) — no domain headlines in Host |
| **SQL / carrier** | Row-oriented view or payload: `host_name`, `user_sam`, optional `peak_bucket_hhmm` |
| **Title** | Card `title` / display bindings (`presentation/display/bindings`) — not `CardSelectionPresenter` |
| **Hover** | Keep `@tooltip` for compact inspect; may slim SQL once table drill exists |

Layering (`host/host/presentation-layering`):

```text
Spec (phase, table columns, bind filters)
  → Execution (compile bind + selection → query or payload resolve)
  → Connector / payload decoder (rows)
  → TablePayloadBuilder
  → Viz plugin (table)
```

## Pilot checklist

- [ ] ADR linked from demo `DATASOURCES_WARM_RU.md` drill section
- [ ] `demo.v_*_cell_drill` (or equivalent) row views
- [ ] `peak_concurrent_proxy` — `phase detail` + table card
- [ ] `activity_*` — same pattern (+ `activity_slot` / bucket wire keys)
- [ ] Host: document `XLabel` limitation; add wire keys if filters fail on pilot
- [ ] Optional: JSON file carrier spike behind feature flag

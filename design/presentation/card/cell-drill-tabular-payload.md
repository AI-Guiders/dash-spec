---
type: ADR
schema_version: 2
title: "Cell drill via table + tabular payload sources"
description: >-
  Canonical cell drill is a table diagram fed by selection state, not a Host-parsed tooltip string; diagram
  families consume tabular rows, and a string tooltip is a hover transport, not a drill database.
status: accepted
implementation: >-
  Pilot. The structured carrier (section “Structured sources”) is proposed, not accepted; it is a second
  decision kept in the body of this document. In the tree: cell click → filter state is resolved in
  Execution (`HeatmapCellFilterResolver`, `CardCellDrillOverlay`), session state in `CardCellDrillState`;
  `CardSelectionPresenter` and `CardSelectionDetail.razor` still exist in the Host. The follow-up named
  `CellDrillContext` is not found by that name. The structured carrier is not found under `src/`
  (`datasource file`, `format json|csv`, `ITabularSource`). `show below` still parses and additionally
  accepts `from cell`. Planned in the source and not checked here: demo SQL views for cell drill and phases
  in the overview spec (another repository); parser/lint for `datasource file` + `format` after the pilot;
  tests click → filter state → table row count and a golden table payload from a JSON fixture.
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
    instead of spec + Execution. Separately, authors asked whether drill/detail could be fed from prepared
    structured data (JSON, CSV) so the Host only decodes and hands rows to a diagram — same as SQL, without
    a second presentation path.
  when: >-
    Applies to cell drill of heatmap / matrix cards («список пар host:user (и метаданные ячейки)») and to what
    diagram families consume. Non-goals of the structured-source extension (v1): arbitrary nested JSON →
    multiple diagrams without schema; Host interpreting demo-specific `host:user` text formats.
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

## Structured sources (extension) — Proposed v1

A second decision inside this document; its status is proposed. It introduces a **tabular carrier** parallel
to the SQL view/file (`language/data-source/sql-datasource-carriers`):

| Carrier | Authoring (sketch) | Host / connector |
|---------|-------------------|------------------|
| **sql view / query** | today | connector SQL → rows |
| **file csv / json** | `datasource file "drill/peaks.json" format json` | read + schema map → rows |
| **inline column** | parent row column `drill_json` | parse JSON array → rows for child card (selection-scoped) |
| **static inline** | rare demos / tests | embedded in spec or resource |

**Host duty:** decode → validate column names → pass rows to the **same** `BuildTable` / viz path. **No**
CSV/JSON-specific UI in Host — only connector + Execution.

JSON shape (illustrative, not final grammar):

```json
[
  { "host_name": "WS-001", "user_sam": "user01" }
]
```

Column names must match `table` diagram bindings.

## Pilot checklist

- [ ] ADR linked from demo `DATASOURCES_WARM_RU.md` drill section
- [ ] `demo.v_*_cell_drill` (or equivalent) row views
- [ ] `peak_concurrent_proxy` — `phase detail` + table card
- [ ] `activity_*` — same pattern (+ `activity_slot` / bucket wire keys)
- [ ] Host: document `XLabel` limitation; add wire keys if filters fail on pilot
- [ ] Optional: JSON file carrier spike behind feature flag

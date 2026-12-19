---
type: ADR
schema_version: 2
title: "Report-scope routing and events"
description: >-
  Report-level wiring (dashboard toolbar, card filter chrome, host browse routes, derived
  filters, click events) is written with the same link-line grammar as cards; edges are
  classified by ports into route and event, and legacy blocks are lowered into them.
status: accepted
implementation: >-
  Steps P3a–P3d of the original are in code: `report` / `page` / `card` `flow` blocks are parsed
  (`ReportScopeFlowParser`) and lowered (`ReportScopeFlowApplicator` — toolbar routes, card
  chrome, host routes; `DocumentWiringGraphBuilder.lowerPageDerive` and `lowerCardClicks`);
  `DashboardDocument.WiringGraph` is built by `DocumentWiringGraphBuilder.build`. Edge kinds are
  `WiringEdgeKind.Route` and `WiringEdgeKind.Event` (`src/DashSpec.Modeling.Core/WiringGraph.fs`).
  Test: `tests/DashSpec.Modeling.Parse.Tests/ReportScopeWiringGraphTests.fs`. Studio export and
  runtime binders reading the Graph IR were follow-ups in the original; their state was not
  checked.
language: en-US
tags: [dashspec, adr, dataflow]

dod:
  domain: data
  object: dataflow
  decision: report-scope-routing-and-events

boundaries:
  why: >-
    `data/dataflow/unified-graph-flow-and-routing` unifies card and module wiring as link lines.
    Report-level behaviour still used parallel notations (table below). Authors and Studio need
    the same Graph IR and `producer -> consumer` syntax at report scope.
  when: >-
    Applies to report-level wiring: dashboard toolbar, card filter chrome, browse → detail,
    derived filters, drill / navigation. Link lines use the grammar of
    `data/dataflow/unified-graph-flow-and-routing`; there is no `route … end route` container —
    only `flow … end flow` (the name is historical; edges are classified by ports). Not covered:
    a second wire syntax at report scope; route edges that execute SQL or transform row batches;
    replacing `toolbar chrome` presentation properties with links; product-specific report ids
    in this decision (`samples/demo` names in examples only).
  where:
    include:
      - src/DashSpec.Modeling.Parse/Document/ReportScopeFlowParser.fs
      - src/DashSpec.Modeling.Parse/Document/ReportScopeFlowApplicator.fs
      - src/DashSpec.Modeling.Parse/Document/DocumentWiringGraphBuilder.fs
      - src/DashSpec.Modeling.Parse/DataFlow/FlowLinkParser.fs
      - src/DashSpec.Modeling.Core/WiringGraph.fs
      - tests/DashSpec.Modeling.Parse.Tests/ReportScopeWiringGraphTests.fs
    exclude: []

decision:
  what: >-
    Same wire shape, wider scope. Containers (`report … flow`, `page` / `tab` `flow`,
    `card … flow`) merge into one document Graph at compile time. Node kinds at report scope:
    `filter` (definition block, participates as endpoint), `chrome` (toolbar or card filter
    panel: `dashboard`, `card <id>`, optional `host <id>`), `card` (layout target; host browse
    cards export filter values), `slot` (diagram slot on a card, for cross-card references in a
    later lint), `phase` / `page` (navigation targets for drill). Edges are classified by ports
    into `route` and `event`; row-moving flow edges at report scope are rare — report `flow` is
    mostly route and event. Port names on chrome: `[toolbar]` on `chrome.dashboard`,
    `chrome.page.*` or `chrome.card.*`; optional `[card.<filterId>]` on `chrome.card.*`;
    `[panel]` on card chrome is a deprecated alias of `[toolbar]`. Definitions stay blocks, not
    link lines: `filter …`, `toolbar chrome …`, `derive …` (until migrated to links), `on click`
    effect bodies (until migrated to event edges), `diagram`, `views`, `layout`, `limits`, `when`.
    Compile / runtime: the parser accepts an optional `flow` on `report`, `page` / `tab` and
    `card`; a lowering pass materializes legacy blocks into route / event edges when links are
    absent (backward compatible); Studio renders one graph filtered by `edgeKind` and scope
    (`report:`, `page:`, `card:`); execution semantics stay unchanged until binders read the
    Graph IR instead of parallel lists (phased). `DashboardDocument.WiringGraph` is populated on
    parse; explicit scope links may set `FilterHostCardId` when targeting `host.chrome.card.<id>`.
    The exact host port syntax is resolved at implementation; the IR stores host card id, filter
    id and consumer card id.
  trade_off: >-
    Explicit link lines and legacy blocks coexist: until the binders read the Graph IR, execution
    semantics do not change, and legacy blocks (`toolbar`, `filters { }`, `filters host`,
    `derive`, `on click`) are lowered into edges on the fly; layout/order may stay on `toolbar`
    and click behaviour details in `on click` until lowered.

alternatives: []

invariants:
  - id: report-routing.wiring-graph-populated-on-parse
    rule: >-
      Parsing fills `DashboardDocument.WiringGraph`: the containers `report`, `page` / `tab` and
      `card` `flow` merge into one document graph.
    enforcement: test
  - id: report-routing.single-wire-syntax
    rule: >-
      Report scope uses the same link-line grammar as cards; there is no second wire syntax and
      no `route … end route` container — only `flow … end flow`.
    enforcement: manual
  - id: report-routing.edges-classified-by-ports
    rule: >-
      Report-level edges are classified by producer, consumer and ports into `route` and `event`.
    enforcement: manual
  - id: report-routing.legacy-lowered-when-links-absent
    rule: >-
      A lowering pass materializes legacy blocks (`toolbar`, `filters { }`, `filters host`,
      `derive`, `on click` set / focus / goto) into route / event edges when explicit links are
      absent — backward compatible.
    enforcement: manual
  - id: report-routing.definitions-stay-blocks
    rule: >-
      `filter …`, `toolbar chrome …`, `derive …`, `on click` effect bodies, `diagram`, `views`,
      `layout`, `limits`, `when` remain blocks and are not written as link lines.
    enforcement: manual
  - id: report-routing.route-edges-move-no-rows
    rule: >-
      Route edges do not execute SQL and do not transform row batches.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on:
  - data/dataflow/unified-graph-flow-and-routing
related:
  - target: data/dataflow/unified-graph-flow-and-routing
    kind: complements
  - target: presentation/card-interior/flow
    kind: complements
  - target: language/card/bind-only-filters
    kind: complements
  - target: language/report/author-navigation-surface
    kind: complements
  - target: language/document/tab-modules
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportScopeFlowParser.fs
        member: ReportScopeFlowParser.tryAddQualifiedBlock
      role: enforces
      invariants: [report-routing.wiring-graph-populated-on-parse]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportScopeFlowApplicator.fs
        member: ReportScopeFlowApplicator.apply
      role: enforces
      invariants: [report-routing.legacy-lowered-when-links-absent]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentWiringGraphBuilder.fs
        member: DocumentWiringGraphBuilder.build
      role: enforces
      invariants:
        - report-routing.wiring-graph-populated-on-parse
        - report-routing.edges-classified-by-ports
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentWiringGraphBuilder.fs
        member: lowerPageDerive
      role: enforces
      invariants: [report-routing.legacy-lowered-when-links-absent]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentWiringGraphBuilder.fs
        member: lowerCardClicks
      role: enforces
      invariants: [report-routing.legacy-lowered-when-links-absent]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/FlowLinkParser.fs
        member: FlowLinkParser.tryParseLink
      role: enforces
      invariants: [report-routing.single-wire-syntax]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/WiringGraph.fs
        member: WiringEdgeKind
      role: subject
      invariants: [report-routing.edges-classified-by-ports]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/ReportScopeWiringGraphTests.fs
        member: parse exposes wiring graph with report scope flow and card interior links
      role: enforces
      invariants: [report-routing.wiring-graph-populated-on-parse]
---

## Containers (merge into one document Graph at compile time)

| Concern | Legacy authoring |
|---------|------------------|
| Dashboard toolbar | `toolbar` + `filter` defs |
| Card filter chrome | `filters { … }` on card |
| Browse → detail | `filters host <host_card>` |
| Derived filters | `derive usage_date from period_start …` |
| Drill / navigation | `on click` (`set`, `focus`, `goto`) |

| Container | Typical edges |
|-----------|---------------|
| `report … flow` | Dashboard chrome, cross-card defaults |
| `page` / `tab` `flow` | Page-local host and navigation |
| `card … flow` | Module rows + slot filters (`presentation/card-interior/flow`) |

Row-moving **flow** edges at report scope are rare (the module graph stays in `.dashflow`).
Report `flow` is mostly **route** and **event**.

## Node kinds (report scope)

| Node | Role |
|------|------|
| `filter` | Definition block; participates as endpoint |
| `chrome` | Toolbar or card filter panel (`dashboard`, `card <id>`, optional `host <id>`) |
| `card` | Layout target; host browse cards export filter values |
| `slot` | Diagram slot on a card (for cross-card references in later lint) |
| `phase` / `page` | Navigation targets for drill |

## Edge classification

| Producer | Consumer | `edgeKind` |
|----------|----------|------------|
| `filter` id | `chrome dashboard` or `[toolbar]` chrome | **route** |
| `filter` id | `chrome card <card_id>` | **route** |
| Host `card` filter value (browse) | Child card chrome / slot port | **route** |
| `filter` id | `filter` id (derive) | **route** |
| Slot / diagram click source | `filter` id (`set` target) | **event** |
| Slot / diagram click source | `phase` / `page` (`focus`, `goto`) | **event** |

Port names on chrome: `[toolbar]` on `chrome.dashboard`, `chrome.page.*`, or **`chrome.card.*`**
(card-local filter toolbar); optional `[card.<filterId>]` on `chrome.card.*`; `[panel]` on card
chrome is deprecated alias of `[toolbar]`.

## Authoring examples (target)

Dashboard toolbar (replaces the implicit `toolbar` list for **wiring**; layout/order may stay on
`toolbar` until lowered):

```text
report
  filter date usage_date on …
  filter field app_name on …

  flow
    usage_date -> [toolbar] chrome dashboard
    app_name -> [toolbar] chrome dashboard
  end flow

  toolbar
    usage_date
    app_name
  end toolbar
```

Card toolbar (local filters):

```text
card activity_5min as "Activity 5-min" {
  filter date activity_slot on …

  flow
    activity_slot -> [toolbar] chrome.card.activity_5min
  end flow

  filters
    layout [ activity_slot ]
  end filters
  …
}
```

Host browse (detail cards consume host chrome):

```text
page analytics_drill {
  flow
    events_browse.user_name -> host chrome card events_detail
    events_browse.app_name -> host chrome card events_detail
  end flow

  card events_browse …
  card events_detail …
    filters host events_browse
  end card
}
```

Derive as filter-to-filter route (metadata on `filter` blocks stays for grain/column):

```text
flow
  period_start -> usage_date
end flow
```

`derive … from … grain …` lowers to the same edge plus edge attributes copied from the legacy
block.

Click / drill (event edges; behaviour details stay in `on click` until lowered):

```text
card peak_concurrent_proxy {
  flow
    heatmap [click.app_name] -> [value] app_name
    heatmap [click] -> focus phase detail
  end flow

  on click
    set app_name from heatmap
    focus phase detail
  end click
}
```

## Legacy → links (migration)

| Legacy | Link form (report/page `flow`) |
|--------|--------------------------------|
| `toolbar` names only | `f -> [toolbar] chrome dashboard` per filter |
| `filters { f }` on card | `f -> [toolbar] chrome.card.<id>` |
| `filters host H` | host routes from card `H` to consumer card |
| `derive A from B …` | `B -> A` (+ attrs) |
| `on click set A from slot` | `slot [click…] -> [value] A` |
| `focus` / `goto entry` | event edge to `phase` / `page` node |

Card interior legacy (`bind`, `input from`) remains in `presentation/card-interior/flow`.

## Follow-up

- Tab embed filter inheritance (`language/document/tab-modules`): optional explicit route edges
  from the parent tab instead of implicit soak only.
- Authoring guide section pointing here.

---
type: ADR
schema_version: 2
title: "Unified Graph — one wire syntax"
description: >-
  One authoring syntax for all wiring — link lines `producer [outPort] -> [inPort] consumer` —
  over a graph whose edges are flow, route or event by port type; legacy notations parse only.
status: accepted
implementation: >-
  Phase P1 is in the tree: card `data flow` accepts link lines only
  (`CardInteriorFlowParser.tryAddQualifiedBlock`, `QualifiedFlowBlockParser` —
  src/DashSpec.Modeling.Parse/Card/CardInteriorFlowParser.fs,
  src/DashSpec.Modeling.Parse/DataFlow/QualifiedFlowBlockParser.fs; `bind` and `slot` are rejected
  inside a flow block by `FlowLinkBlockParser`), link endpoints are read by `FlowLinkParser`, `ports`
  blocks are projected by `FlowPortsParser.projectPortsFromAst`, card links are classified by
  `CardInteriorFlowResolver.classifyLink`, and the document graph is built by
  `DocumentWiringGraphBuilder.build` with edge kinds `Flow`, `Route`, `Event` and `TypeBind`
  (src/DashSpec.Modeling.Core/WiringGraph.fs). Legacy `input … from` is removed from cards by
  `language/document/one-language`: `CardParser.fs` has no handling for it, and
  `CardFlowInputParser.parse` is called only from the reference scan
  (src/DashSpec.Modeling.Parse/Document/ReferenceScanSkip.fs). The graph IR lives on
  `DashboardDocument.WiringGraph` (phase `BuildWiringGraph` of `DocumentCompilePipeline`); a Studio
  export was not found. Phase P4 did not happen: the module IR is still `FlowGraph` /
  `FlowGraphKindRegistry`, there is no `Graph` subgraph rename. The P3 scope (report/page chrome,
  host, derive, events) is implemented as described in
  `data/dataflow/report-scope-routing-and-events`. The inline card filters list is removed
  (`CardParser.fs`: "inline filters list removed; use flow: filter -> [toolbar] chrome.card.<id>").
language: en-US
tags: [dashspec, adr, dataflow]

dod:
  domain: data
  object: dataflow
  decision: unified-graph-flow-and-routing

boundaries:
  why: >-
    DashSpec had multiple wiring notations (`input from`, `bind`, `data for bind`, dashflow links).
    That is split brain for authors and Studio.
  when: >-
    Applies wherever connections are declared: module (the flow unit `module flow <id>` in `.ds`,
    selected by `connect` / `use flow <alias>`), card, report / page (qualified `{kind} flow`
    blocks). It is not a second notation: no `bind` lists for wiring and no `input … from` in
    new specs — the `input … from` form is removed from cards (`language/document/one-language`).
    Not in scope:
    multiple equivalent wire notations in new authoring; route edges that run SQL or row
    transforms.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Card/CardInteriorFlowParser.fs
      - src/DashSpec.Modeling.Parse/Card/CardInteriorFlowResolver.fs
      - src/DashSpec.Modeling.Parse/Card/CardFlowInputParser.fs
      - src/DashSpec.Modeling.Parse/DataFlow/FlowLinkParser.fs
      - src/DashSpec.Modeling.Parse/DataFlow/FlowPortsParser.fs
      - src/DashSpec.Modeling.Parse/Document/DocumentWiringGraphBuilder.fs
      - src/DashSpec.Modeling.Core/WiringGraph.fs
      - tests/DashSpec.Modeling.Parse.Tests/CardInteriorFlowParseTests.fs
      - tests/DashSpec.Modeling.Parse.Tests/ReportScopeWiringGraphTests.fs
    exclude: []

decision:
  what: >-
    Graph (IR): nodes (source, transformer, filter, slot, chrome, …); edges
    `producer [out] -> [in] consumer`; `edgeKind`: flow | route | event, inferred from the producer,
    consumer and ports, plus `TypeBind` for row type → node
    (`data/row-types/modular-typed-rows-in-wiring-graph`).
    Flow edges move `TypedRowBatch`; route edges attach filter identity to a slot query, chrome, or
    wire — not rowsets. One authoring syntax for all wiring: only link lines
    `producer [outPort] -> [inPort] consumer` wherever connections are declared. Definitions
    (`filter`, `source`, `slot` + `ports`) are blocks; wiring is always links. Slot ports are the
    authoring target — a `ports` block declares `in` ports, and link endpoints must match the
    declared `in` ports when a `ports` block is present. Legacy migrates to links: `input heatmap
    from node.rows` → `node [rows] -> [rows] heatmap`; `bind heatmap f1, f2` → `f1 -> [f1] heatmap`,
    `f2 -> [f2] heatmap`; card filter chrome is written as `placement flow` (`f1 -> card.<id>`) or
    `show flow` (`f1 -> [toolbar] chrome.card.<id>`) — `presentation/placement/flow`,
    `data/dataflow/report-scope-routing-and-events`; `on click set X from y` is lowered to an event
    edge of the wiring graph or keeps the `on click` block. Studio: one matrix / canvas with the same
    edge shape, filter views by `edgeKind`. Phasing as planned: P1 — card `flow` = links only,
    flow/route inference, legacy `input` parse (landed; the `input` form is since removed by
    `language/document/one-language`); P2 — `slot` + `ports`, Graph IR export; P3 — report/page
    chrome, host, derive, events (`data/dataflow/report-scope-routing-and-events`); P4 — rename
    module IR `FlowGraph` → `Graph` subgraph.
  trade_off: ""

alternatives:
  - id: multiple-wiring-notations
    option: >-
      Keep the parallel notations (`input from`, `bind`, `data for bind`) next to links.
    why: >-
      Split brain for authors and Studio; the decision forbids a second notation in new authoring.

invariants:
  - id: unified-graph.links-only-for-wiring
    rule: >-
      Wiring is always written as link lines (`producer [outPort] -> [inPort] consumer`); no
      `bind` lists and no `input … from` in new specs.
    enforcement: manual
  - id: unified-graph.edge-kind-from-port-types
    rule: >-
      Every edge has a kind — `Flow`, `Route` or `Event` (plus `TypeBind` for row type → node) —
      inferred from the producer, consumer and ports (`DocumentWiringGraphBuilder.classifyScopeLink`,
      `CardInteriorFlowResolver.classifyLink`); flow edges move `TypedRowBatch`, route edges attach
      filter identity to a slot query, chrome or wire.
    enforcement: manual
  - id: unified-graph.link-endpoints-match-declared-ports
    rule: >-
      Link endpoints must match declared `in` ports when a `ports` block is present.
    enforcement: manual
  - id: unified-graph.definitions-blocks-wiring-links
    rule: >-
      Definitions (`filter`, `source`, `slot` + `ports`) are blocks; wiring is always links.
    enforcement: test
  - id: unified-graph.no-sql-in-route-edges
    rule: >-
      Route edges never run SQL or row transforms.
    enforcement: manual
  - id: unified-graph.legacy-notations-parse-only
    rule: >-
      `input … from` is removed from cards (`language/document/one-language`); `bind` is rejected
      inside a flow block (`FlowLinkBlockParser`); wiring in specs is link lines only.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/dataflow/data-plane
    kind: complements
  - target: data/dataflow/flow-composition-subprocess
    kind: complements
  - target: presentation/card-interior/flow
    kind: complements
  - target: language/card/bind-only-filters
    kind: complements
  - target: data/dataflow/report-scope-routing-and-events
    kind: complements
  - target: language/document/one-language
    kind: complements
  - target: data/row-types/modular-typed-rows-in-wiring-graph
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardInteriorFlowParser.fs
        member: CardInteriorFlowParser.tryAddQualifiedBlock
      role: enforces
      invariants:
        - unified-graph.links-only-for-wiring
        - unified-graph.definitions-blocks-wiring-links
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/FlowLinkParser.fs
        member: FlowLinkParser.tryParseLink
      role: enforces
      invariants:
        - unified-graph.links-only-for-wiring
        - unified-graph.definitions-blocks-wiring-links
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/FlowPortsParser.fs
        member: FlowPortsParser.projectPortsFromAst
      role: enforces
      invariants: [unified-graph.link-endpoints-match-declared-ports]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardInteriorFlowResolver.fs
        member: CardInteriorFlowResolver.classifyLink
      role: enforces
      invariants:
        - unified-graph.edge-kind-from-port-types
        - unified-graph.no-sql-in-route-edges
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardFlowInputParser.fs
        member: CardFlowInputParser.parse
      role: subject
      invariants:
        - unified-graph.legacy-notations-parse-only
        - unified-graph.links-only-for-wiring
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentWiringGraphBuilder.fs
        member: DocumentWiringGraphBuilder
      role: enforces
      invariants: [unified-graph.edge-kind-from-port-types]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/WiringGraph.fs
        member: WiringEdgeKind
      role: subject
      invariants: [unified-graph.edge-kind-from-port-types]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/CardInteriorFlowParseTests.fs
        member: card flow links module ports and filters to slots
      role: enforces
      invariants: [unified-graph.definitions-blocks-wiring-links]
---

## Graph (IR)

```text
Graph
├── nodes (source, transformer, filter, slot, chrome, …)
├── edges: producer [out] -> [in] consumer
└── edgeKind: flow | route | event (inferred from port types)
```

**Flow** edges move `TypedRowBatch`. **Route** edges attach filter identity to slot query, chrome,
or wire — not rowsets.

## Where links are written

| Scope | Container | Example |
|-------|-----------|---------|
| Module | `@flow` / `connect { flow … }` | `raw [raw] -> [raw] peak_tz` |
| Card | `card … flow … end flow` | `presentation/card-interior/flow` |
| Report / page | `report` / `page` `flow` | `data/dataflow/report-scope-routing-and-events` |

Now: the module graph is the flow unit `module flow <id>` in `.ds`, selected by `import flows … as
<alias>` and `connect` / `use flow <alias>`; report, page and card use the qualified blocks `data
flow`, `placement flow`, `show flow`, `wire flow`, `action flow` (`language/syntax/single-unit-file-type`,
`data/dataflow/qualified-flow-graph-kinds`).

## Slot ports (authoring target)

The example below uses the syntax at decision time; the current form — see
`data/types/dashflow-type-system` and `data/transform/port-type-inference`.

```text
slot heatmap
  diagram …
  ports
    in rows
    in usage_date
    in app_name
  end ports
end slot
```

Link endpoints must match declared `in` ports when `ports` block is present.

## Legacy → links (migration)

| Legacy | Link form |
|--------|-----------|
| `input heatmap from node.rows` | `node [rows] -> [rows] heatmap` |
| `bind heatmap f1, f2` | `f1 -> [f1] heatmap`, `f2 -> [f2] heatmap` |
| `filters { f1 }` on card (chrome) | unchanged until report route links land |
| `on click set X from y` | event edge (later) or keep `on click` block |

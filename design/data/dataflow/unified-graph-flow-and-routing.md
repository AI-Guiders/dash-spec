---
type: ADR
schema_version: 2
title: "Unified Graph — one wire syntax"
description: >-
  One authoring syntax for all wiring — link lines `producer [outPort] -> [inPort] consumer` —
  over a graph whose edges are flow, route or event by port type; legacy notations parse only.
status: accepted
implementation: >-
  Phase P1 is implemented and test-covered: card `flow` accepts links only, link endpoints are
  parsed by `FlowLinkParser`, slot `ports` blocks are projected by `FlowPortsParser`, and the
  wiring graph is built by `DocumentWiringGraphBuilder` with edge kinds `Flow`, `Route`, `Event`
  and `TypeBind`. Legacy `input … from` is still parsed by `CardFlowInputParser`, as the decision
  allows. Phase P4 did not happen: the module IR is still `FlowGraph` / `FlowGraphKindRegistry`,
  there is no `Graph` subgraph rename. The P2 deliverable "Graph IR export" was not found in the
  tree; the P3 deliverables (report/page chrome, host, derive, events) belong to
  `data/dataflow/report-scope-routing-and-events` and were not verified against that decision.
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
    Applies wherever connections are declared: module (`@flow` / `connect { flow … }`), card
    (`card … flow … end flow`), report / page (`flow`). It is not a second notation: no `bind`
    lists for wiring and no `input … from` in new specs — legacy parse only. Not in scope:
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
    `producer [out] -> [in] consumer`; `edgeKind`: flow | route | event, inferred from port types.
    Flow edges move `TypedRowBatch`; route edges attach filter identity to a slot query, chrome, or
    wire — not rowsets. One authoring syntax for all wiring: only link lines
    `producer [outPort] -> [inPort] consumer` wherever connections are declared. Definitions
    (`filter`, `source`, `slot` + `ports`) are blocks; wiring is always links. Slot ports are the
    authoring target — a `ports` block declares `in` ports, and link endpoints must match the
    declared `in` ports when a `ports` block is present. Legacy migrates to links: `input heatmap
    from node.rows` → `node [rows] -> [rows] heatmap`; `bind heatmap f1, f2` → `f1 -> [f1] heatmap`,
    `f2 -> [f2] heatmap`; `filters { f1 }` on card (chrome) stays unchanged until report route
    links land; `on click set X from y` becomes an event edge (later) or keeps the `on click`
    block. Studio: one matrix / canvas with the same edge shape, filter views by `edgeKind`.
    Phasing: P1 (current) — card `flow` = links only, flow/route inference, legacy `input` parse;
    P2 — `slot` + `ports`, Graph IR export; P3 — report/page chrome, host, derive, events
    (`data/dataflow/report-scope-routing-and-events`); P4 — rename module IR `FlowGraph` →
    `Graph` subgraph.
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
      Every edge has a kind — flow, route or event — inferred from port types; flow edges move
      `TypedRowBatch`, route edges attach filter identity to a slot query, chrome or wire.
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
      Legacy `input … from` and `bind` are parsed for old specs only; new authoring uses links.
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
      role: exception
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

## Slot ports (authoring target)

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

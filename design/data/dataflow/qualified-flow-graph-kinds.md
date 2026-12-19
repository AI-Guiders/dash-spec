---
type: ADR
schema_version: 2
title: "Qualified flow graph kinds"
description: >-
  The single `flow` block is split into qualified containers with the same edge grammar —
  `data flow`, `show flow`, `wire flow`, `action flow`, plus `placement flow` added later by
  `presentation/placement/flow` — so intent is visible from the block, a bare `flow` does not
  parse, and the IR stores links per kind.
status: accepted
implementation: >-
  Verified in the tree. `FlowGraphKindRegistry` (`allKinds`: Data, Placement, Show, Wire, Action;
  `allowedKinds` returns every kind for both scopes `ReportOrPage` and `CardInterior`) in
  src/DashSpec.Modeling.Core/FlowGraphKind.fs; `FlowGraphSections`, `FlowGraphLinkRules` in
  src/DashSpec.Modeling.Parse/DataFlow. The blocks are parsed by `QualifiedFlowBlockParser`
  (src/DashSpec.Modeling.Parse/DataFlow/QualifiedFlowBlockParser.fs — `tryParseAndAdd`,
  `parseBlock`): `ReportScopeFlowParser.tryAddQualifiedBlock` for report and page,
  `CardInteriorFlowParser.tryAddQualifiedBlock` for card. `ScopeFlowDefinition`
  (src/DashSpec.Modeling.Parse/Document/DocumentTypes.fs) and `CardInteriorFlowDefinition`
  (src/DashSpec.Modeling.Parse/Card/CardTypes.fs) hold `FlowGraphSections`; the order
  data → placement → route (show / wire / action) is `DocumentCompilePipeline.ScopeFlows`
  (src/DashSpec.Modeling.Parse/Document/DocumentCompilePipeline.fs). Migration scripts:
  `scripts/split-qualified-flow-blocks.py`, `scripts/migrate-show-to-placement-flow.py`. Tests:
  tests/DashSpec.Modeling.Parse.Tests/CardInteriorFlowParseTests.fs, ReportScopePlacementTests.fs,
  ReportScopeWiringGraphTests.fs, ReportScopeDataFlowTests.fs. Not tested: the wrong-block lint
  (`FlowGraphLinkRules.validateLink` raises `DashSpecScopeMismatchException` "… belongs in <role>
  flow, not <kind> flow" — no test references it) and a bare `flow` block inside a card, page or
  report (the test `rejects dataflow and bare flow roots` covers unit roots `dataflow x` / `flow x`
  without `module`; a bare block is simply not a qualified start for
  `QualifiedFlowBlockParser.tryPeekQualifiedStart`). Filter placement with the anchors `report` /
  `page.<id>` / `card.<id>` is implemented in `placement flow` (`presentation/placement/flow`);
  `chrome.*` targets remain the syntax of `show flow`.
language: en-US
tags: [dashspec, adr, data, dataflow, dashflow]

dod:
  domain: data
  object: dataflow
  decision: qualified-flow-graph-kinds

boundaries:
  why: >-
    A single `flow … end flow` block mixed data, show (filter chrome), wire (host routes) and
    action edges. Authors and linters could not tell intent from ports alone without reading
    every line.
  when: >-
    Applies to flow blocks in card, page and report scopes. Existing specs must use the
    qualified blocks (migration scripts `scripts/split-qualified-flow-blocks.py` and
    `scripts/migrate-show-to-placement-flow.py`); there is no legacy bare container. Filter
    placement is written with the anchors `report` / `page.<id>` / `card.<id>` in `placement flow`
    (`presentation/placement/flow`); `chrome.*` targets remain the syntax of `show flow`.
  where:
    include:
      - src/DashSpec.Modeling.Core/FlowGraphKind.fs
      - src/DashSpec.Modeling.Parse/DataFlow/QualifiedFlowBlockParser.fs
      - src/DashSpec.Modeling.Parse/DataFlow/FlowGraphSections.fs
      - src/DashSpec.Modeling.Parse/DataFlow/FlowGraphLinkRules.fs
      - src/DashSpec.Modeling.Parse/Document/DocumentTypes.fs
      - src/DashSpec.Modeling.Parse/Card/CardTypes.fs
      - scripts/split-qualified-flow-blocks.py
      - tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs
      - tests/DashSpec.Modeling.Parse.Tests/CardInteriorFlowParseTests.fs
    exclude: []

decision:
  what: >-
    Same edge grammar (`producer [out] -> [in] consumer`), qualified containers declared in
    `FlowGraphKindRegistry` (src/DashSpec.Modeling.Core/FlowGraphKind.fs): `data flow` (module rows +
    filter → diagram slot; at report / page scope the consumer is `card.<cardId>.<slotRef>`),
    `placement flow` (filter → where the widget appears: `report` / `page.<id>` / `card.<id>`;
    `presentation/placement/flow`), `show flow` (filter → toolbar chrome `chrome.dashboard` /
    `chrome.page.<id>` / `chrome.card.<id>` with `[toolbar]`; legacy chrome syntax), `wire flow`
    (host browse → child card), `action flow` (event edges in flow form, v1 often empty; `on click`
    remains). A bare `flow` does not parse — no legacy container. Adding or renaming a kind is a
    registry + validation update, and the edge shape stays the same; both scopes of the registry
    (`ReportOrPage`, `CardInterior`) allow every kind. `FlowGraphLinkRules.validateLink` infers each
    link's role from its target and port and rejects a line in the wrong qualified block
    (`DashSpecScopeMismatchException`). In the IR, `ScopeFlowDefinition` and
    `CardInteriorFlowDefinition` store `FlowGraphSections` (map `FlowGraphKind` → links);
    applicators read each kind from sections, not from mixed lists, and
    `DocumentCompilePipeline.ScopeFlows` applies them in the order data → placement → route
    (show / wire / action) — `language/document/dashboard-shell-wiring-pipeline`. Studio can
    render the layers from `FlowGraphKindRegistry.allKinds`.
  trade_off: ""

alternatives: []

invariants:
  - id: qualified-flow.bare-flow-is-parse-error
    rule: >-
      A bare `flow` block does not parse; only the qualified containers exist
      (`data`, `placement`, `show`, `wire`, `action`).
    enforcement: manual
  - id: qualified-flow.edge-grammar-unchanged
    rule: >-
      Link lines are the same in every container: `producer [out] -> [in] consumer`.
    enforcement: manual
  - id: qualified-flow.kinds-declared-in-registry
    rule: >-
      Flow kinds are declared in `FlowGraphKindRegistry`; adding or renaming a kind is a
      registry + validation update and does not change the edge shape.
    enforcement: manual
  - id: qualified-flow.lint-rejects-wrong-block
    rule: >-
      `FlowGraphLinkRules.validateLink` infers each link's role from its target and port and
      rejects lines placed in the wrong qualified block (`DashSpecScopeMismatchException`).
    enforcement: manual
  - id: qualified-flow.ir-reads-links-from-sections
    rule: >-
      `ScopeFlowDefinition` and `CardInteriorFlowDefinition` store links in
      `FlowGraphSections` per kind; applicators and wiring read show / wire / action vs data from
      sections, not from mixed lists.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/dataflow/unified-graph-flow-and-routing
    kind: complements
  - target: data/dataflow/report-scope-routing-and-events
    kind: complements
  - target: presentation/card-interior/flow
    kind: complements
  - target: presentation/placement/flow
    kind: complements
  - target: language/document/dashboard-shell-wiring-pipeline
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/FlowGraphKind.fs
        member: FlowGraphKindRegistry
      role: enforces
      invariants: [qualified-flow.kinds-declared-in-registry]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/FlowGraphKind.fs
        member: FlowGraphKindRegistry.allKinds
      role: subject
      invariants: [qualified-flow.kinds-declared-in-registry]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/QualifiedFlowBlockParser.fs
        member: QualifiedFlowBlockParser.tryPeekQualifiedStart
      role: subject
      invariants: [qualified-flow.bare-flow-is-parse-error]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/FlowGraphSections.fs
        member: FlowGraphSections
      role: enforces
      invariants: [qualified-flow.ir-reads-links-from-sections]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/FlowGraphLinkRules.fs
        member: FlowGraphLinkRules
      role: enforces
      invariants: [qualified-flow.lint-rejects-wrong-block]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentTypes.fs
        member: ScopeFlowDefinition
      role: subject
      invariants: [qualified-flow.ir-reads-links-from-sections]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardTypes.fs
        member: CardInteriorFlowDefinition
      role: subject
      invariants: [qualified-flow.ir-reads-links-from-sections]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs
        member: "rejects dataflow and bare flow roots"
      role: subject
      invariants: [qualified-flow.bare-flow-is-parse-error]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/CardInteriorFlowParseTests.fs
        member: "card flow links module ports and filters to slots"
      role: subject
      invariants: [qualified-flow.edge-grammar-unchanged]
---

## Containers

| Keyword block | Role | Typical scope |
|---------------|------|---------------|
| `data flow` | Module rows + filter → diagram slot | card |
| `show flow` | Filter → toolbar chrome (`report` / `page` / `card`) | report, page, card |
| `placement flow` | Filter → where the widget appears (`report` / `page.<id>` / `card.<id>`) — `presentation/placement/flow` | report, page, card |
| `wire flow` | Host browse → child card | page, card |
| `action flow` | Event edges in flow form (v1 often empty; `on click` remains) | page, card |

Now: filter placement is written in `placement flow` with the anchors `report` / `page.<id>` /
`card.<id>` (`presentation/placement/flow`); `show flow` keeps the chrome targets `chrome.dashboard` /
`chrome.page.<id>` / `chrome.card.<id>`. In the registry every kind is allowed in both scopes
(`FlowGraphKindRegistry.allowedKinds`); the table column is the typical use at decision time.

## Syntax

The example below uses the syntax at decision time; the current form — see
`presentation/placement/flow` (placement anchors) and `data/dataflow/report-scope-routing-and-events`
(chrome routes).

```text
show flow
  usage_date -> [toolbar] chrome.dashboard
end show flow
```

---
type: ADR
schema_version: 2
title: "Qualified flow graph kinds"
description: >-
  The single `flow` block is split into four qualified containers with the same edge grammar —
  `data flow`, `show flow`, `wire flow`, `action flow` — so intent is visible from the block,
  a bare `flow` is a parse error, and the IR stores links per kind.
status: accepted
implementation: >-
  Verified at migration. Present: FlowGraphKindRegistry (`allKinds`) in
  DashSpec.Modeling.Core; FlowGraphSections, FlowGraphLinkRules, ScopeFlowDefinition and
  CardInteriorFlowDefinition in DashSpec.Modeling.Parse; the migration script
  `scripts/split-qualified-flow-blocks.py`; parse tests (CardInteriorFlowParseTests;
  DataFlowModuleParserTests rejects the dataflow and bare flow roots). Not found: a test for
  the parse-time lint that rejects a link in the wrong qualified block. The author-facing
  `report` / `page.*` / `card.*` anchors are still a follow-up to replace `chrome.*` targets.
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
    qualified blocks (migration script `scripts/split-qualified-flow-blocks.py`); there is no
    legacy bare container. The author-facing `report` / `page.*` / `card.*` anchors remain a
    follow-up.
  where:
    include:
      - src/DashSpec.Modeling.Core/FlowGraphKind.fs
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
    Same edge grammar (`producer [out] -> [in] consumer`), four qualified containers:
    `data flow` (module rows + filter → diagram slot; scope card), `show flow` (filter →
    toolbar chrome `report` / `page` / `card`), `wire flow` (host browse → child card; scope
    page, card), `action flow` (event edges in flow form, v1 often empty; `on click` remains;
    scope page, card). Bare `flow` is a parse error — no legacy container. Kinds are declared in
    `FlowGraphKindRegistry` (`DashSpec.Modeling.Core`): adding or renaming a kind is a registry
    + validation update, and the edge shape stays the same. `FlowGraphLinkRules` infers each
    link's role and rejects lines in the wrong qualified block. In the IR, `ScopeFlowDefinition`
    and `CardInteriorFlowDefinition` store `FlowGraphSections` (map `FlowGraphKind` → links);
    applicators and wiring read show / wire / action vs data from sections, not from mixed
    lists. Studio can render four layers from `FlowGraphKindRegistry.allKinds`.
  trade_off: ""

alternatives: []

invariants:
  - id: qualified-flow.bare-flow-is-parse-error
    rule: >-
      A bare `flow` block does not parse; only the qualified containers exist.
    enforcement: test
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
      `FlowGraphLinkRules` infers each link's role and rejects lines placed in the wrong
      qualified block.
    enforcement: manual
  - id: qualified-flow.ir-reads-links-from-sections
    rule: >-
      `ScopeFlowDefinition` and `CardInteriorFlowDefinition` store links in
      `FlowGraphSections` per kind; applicators and wiring read show / wire / action vs data
      from sections, not from mixed lists.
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
      role: enforces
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
| `wire flow` | Host browse → child card | page, card |
| `action flow` | Event edges in flow form (v1 often empty; `on click` remains) | page, card |

## Syntax

```text
show flow
  usage_date -> [toolbar] chrome.dashboard
end show flow
```

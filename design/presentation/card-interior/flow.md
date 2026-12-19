---
type: ADR
schema_version: 2
title: "Card wiring (links only)"
description: >-
  Inside the card flow block only link lines are written (`producer [outPort] -> [inPort] consumer`);
  the parser classifies each link as a module flow or a report-filter route, and card links stay
  out of the module flow IR.
status: accepted
implementation: >-
  Implemented in `CardInteriorFlowParser`, `CardInteriorFlowResolver` and `CardDiagramSlotBuilder`;
  parse is covered by `CardInteriorFlowParseTests`. Observed at migration: the parse test writes the
  block as `data flow … end data flow`; `CardInteriorFlowResolver` also carries
  `autoWireMatchingInputs` and payload links (`-> [rows] slot.payload`), which this decision does
  not describe. Follow-up recorded by the decision: `slot … ports in …` parse + lint (edge must
  target a declared port) — not checked in code.
language: en-US
tags: [dashspec, adr, card-interior]

dod:
  domain: presentation
  object: card-interior
  decision: flow

boundaries:
  why: >-
    Multi-slot cards need module row streams and per-slot filter participation without merging card
    layout into module dashflow. The unified Graph model is
    `data/dataflow/unified-graph-flow-and-routing`.
  when: >-
    Applies to wiring inside a multi-slot card (the `flow` block on the card). Not covered: merging
    card links into the module `Dashflow` IR; chrome/host route links in card `flow` (report
    scope — `data/dataflow/report-scope-routing-and-events`).
  where:
    include:
      - src/DashSpec.Modeling.Parse/Card/CardInteriorFlowParser.fs
      - src/DashSpec.Modeling.Parse/Card/CardInteriorFlowResolver.fs
      - src/DashSpec.Modeling.Parse/Card/CardDiagramSlotBuilder.fs
      - src/DashSpec.Modeling.Parse/Card/CardTypes.fs
      - src/DashSpec.Execution.Runtime/DocumentFlowBinder.cs
      - tests/DashSpec.Modeling.Parse.Tests/CardInteriorFlowParseTests.fs
    exclude: []

decision:
  what: >-
    One wiring syntax on the card: inside `card … flow … end flow`, only link lines
    `producer [outPort] -> [inPort] consumer`. The parser classifies each link: a module node id
    linked to a diagram slot id is a Flow (`CardDiagramSlot.FlowInput`); a report `filter` id linked
    to a slot + `[filter]` port is a Route (`BoundFilters`); a card `input` alias (legacy) linked to
    a slot is a Flow, with the module link preferred. `bind` inside `flow` is a parse error.
    Definitions stay blocks: `filter …` (column, widget, label — `language/card/bind-only-filters`);
    `slot … ports …` (target grammar, not required for parse v1; ports validated when present);
    `diagram`, `views`, `filters { }` (chrome), `on click` — presentation / behaviour. Legacy forms
    are still accepted but must not be used in new specs. Parse resolves links onto
    `CardDiagramSlot` (`FlowInput`, `BoundFilters`); `DocumentFlowBinder` is unchanged.
  trade_off: ""

alternatives: []

invariants:
  - id: card-flow.links-only-in-flow
    rule: >-
      Inside the card `flow` block only link lines are written; `bind` inside `flow` is a parse
      error.
    enforcement: manual
  - id: card-flow.link-classification
    rule: >-
      Each link is classified by producer and consumer: module node → slot is a Flow
      (`CardDiagramSlot.FlowInput`); report filter → slot `[filter]` port is a Route (`BoundFilters`);
      the legacy card `input` alias is a Flow, with the module link preferred.
    enforcement: test
  - id: card-flow.card-links-not-merged-into-module-flow
    rule: >-
      Card links are not merged into the module flow IR; `DocumentFlowBinder` stays unchanged.
    enforcement: manual
  - id: card-flow.definitions-stay-blocks
    rule: >-
      `filter`, `slot … ports …`, `diagram`, `views`, `filters { }` and `on click` remain blocks;
      `flow` carries links only.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/dataflow/unified-graph-flow-and-routing
    kind: extends
  - target: data/dataflow/data-plane
    kind: complements
  - target: language/card/bind-only-filters
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardInteriorFlowParser.fs
        member: CardInteriorFlowParser.tryAddQualifiedBlock
      role: subject
      invariants:
        - card-flow.links-only-in-flow
        - card-flow.definitions-stay-blocks
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardInteriorFlowResolver.fs
        member: CardInteriorFlowResolver.applyToBuilder
      role: enforces
      invariants: [card-flow.link-classification]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardDiagramSlotBuilder.fs
        member: CardDiagramSlotBuilder.applyFlowInput
      role: enforces
      invariants: [card-flow.link-classification]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/CardInteriorFlowParseTests.fs
        member: CardInteriorFlowParseTests
      role: enforces
      invariants: [card-flow.link-classification]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DocumentFlowBinder.cs
        member: DocumentFlowBinder.MaterializeFlowCards
      role: subject
      invariants: [card-flow.card-links-not-merged-into-module-flow]
---

## Link classification

Parser classifies each link (`CardInteriorFlowResolver`):

| Producer | Consumer | Kind |
|----------|----------|------|
| Module node id (`*_tz`) | Diagram slot id | **Flow** → `CardDiagramSlot.FlowInput` |
| Report `filter` id | Slot + `[filter]` port | **Route** → `BoundFilters` |
| Card `input` alias (legacy) | Slot | **Flow** (prefer module link) |

Example (multi-slot card):

```text
flow
  report_heatmap_tz [rows] -> [rows] heatmap
  report_drill_tz [rows] -> [rows] drill
  usage_date -> [usage_date] heatmap
  usage_date -> [usage_date] drill
  app_name -> [app_name] heatmap
  app_name -> [app_name] drill
  bucket_time -> [bucket_time] drill
end flow
```

## Legacy (parse still accepts; do not use in new specs)

| Legacy | Replace with |
|--------|--------------|
| `input <slot> from node.port` | `node [port] -> [rows] <slot>` |
| `flow bind <slot> f1, f2` | `f1 -> [f1] <slot>`, `f2 -> [f2] <slot>` |
| `data for <slot> bind …` | route links in `flow` |
| `input for <slot> from …` | module flow link |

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
  Implemented. Links are parsed by `CardInteriorFlowParser.tryAddQualifiedBlock` (a qualified
  `<kind> flow … end <kind> flow` block — data/dataflow/qualified-flow-graph-kinds; a bare `flow`
  block on a card is not parsed) and applied by `CardInteriorFlowResolver.applyToBuilder` to
  `CardDiagramSlot.FlowInput` / `BoundFilters`. Tests: `card flow links module ports and filters to
  slots` (CardInteriorFlowParseTests), `route link binds app_name into the app_drill slot bound
  filters` (SourcedClickParseTests). Not in the code: `slot … ports …` on a card (no such block;
  `bind` and `slot` are rejected inside a flow block by `FlowLinkBlockParser` — no test) and the
  card `input` alias (`CardParser` no longer parses it, `cardInputs` stays empty, so the
  `InputAlias` branch and `autoWireMatchingInputs` are not reached). Added by later decisions and
  present in the code: links to `chrome.*` / `host.*` targets are skipped by the card resolver
  (report scope), `slot.payload` targets (presentation/card-interior/switch-slot-payloads), and
  the producer port defaults to `rows`.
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
    Applies to wiring inside a multi-slot card (the `data flow` block on the card). Not covered:
    merging card links into the module `Dashflow` IR; chrome/host route links in card flow blocks
    (report scope — `data/dataflow/report-scope-routing-and-events`).
  where:
    include:
      - src/DashSpec.Modeling.Parse/Card/CardInteriorFlowParser.fs
      - src/DashSpec.Modeling.Parse/Card/CardInteriorFlowResolver.fs
      - src/DashSpec.Modeling.Parse/Card/CardDiagramSlotBuilder.fs
      - src/DashSpec.Modeling.Parse/Card/CardTypes.fs
      - src/DashSpec.Modeling.Parse/DataFlow/QualifiedFlowBlockParser.fs
      - src/DashSpec.Modeling.Parse/DataFlow/FlowLinkBlockParser.fs
      - src/DashSpec.Execution.Runtime/DocumentFlowBinder.cs
      - tests/DashSpec.Modeling.Parse.Tests/CardInteriorFlowParseTests.fs
      - tests/DashSpec.Modeling.Parse.Tests/SourcedClickParseTests.fs
    exclude: []

decision:
  what: >-
    One wiring syntax on the card: inside the card's `data flow … end data flow` block (a qualified
    flow block, `data/dataflow/qualified-flow-graph-kinds`; a bare `flow` block on a card is not
    parsed), only link lines `producer [outPort] -> [inPort] consumer`. The parser classifies each
    link (`CardInteriorFlowResolver`): a module node id linked to a diagram slot id is a Flow
    (`CardDiagramSlot.FlowInput`; the producer port defaults to `rows`); a report `filter` id linked
    to a slot + `[filter]` port is a Route (`BoundFilters`); a link to a `chrome.*` / `host.*`
    target is a report-scope route and is skipped by the card resolver. `bind` (and `slot`) inside
    a flow block is a parse error. Definitions stay blocks of their own: `filter …` at report scope
    (column, widget, label — `language/card/bind-only-filters`), `diagram`, `view`, `layout`,
    `filters` (apply and chrome layout only), `bind`, `on click` — presentation / behaviour
    (`language/card/structured-card-and-report-composition`). `slot … ports …` remains the target
    grammar, not implemented (see `implementation`). Parse resolves links onto `CardDiagramSlot`
    (`FlowInput`, `BoundFilters`); `DocumentFlowBinder` is unchanged.
  trade_off: ""

alternatives: []

invariants:
  - id: card-flow.links-only-in-flow
    rule: >-
      Inside the card `data flow` block only link lines are written; `bind` (and `slot`) inside a
      flow block is a parse error.
    enforcement: manual
  - id: card-flow.link-classification
    rule: >-
      Each link is classified by producer and consumer: module node → slot is a Flow
      (`CardDiagramSlot.FlowInput`); report filter → slot `[filter]` port is a Route (`BoundFilters`);
      the legacy card `input` alias is a Flow, with the module link preferred (the alias is no longer
      parsed on a card, so this branch is not reached).
    enforcement: test
  - id: card-flow.card-links-not-merged-into-module-flow
    rule: >-
      Card links are not merged into the module flow IR; `DocumentFlowBinder` stays unchanged.
    enforcement: manual
  - id: card-flow.definitions-stay-blocks
    rule: >-
      `diagram`, `view`, `layout`, `filters` (apply and chrome layout only), `bind` and `on click`
      stay blocks of their own; `data flow` carries links only.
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
  - target: data/dataflow/qualified-flow-graph-kinds
    kind: extends
  - target: language/card/structured-card-and-report-composition
    kind: complements
  - target: presentation/card-interior/switch-slot-payloads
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
        file: src/DashSpec.Modeling.Parse/DataFlow/FlowLinkBlockParser.fs
        member: FlowLinkBlockParser.parseFlowBlock
      role: subject
      invariants: [card-flow.links-only-in-flow]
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
        file: tests/DashSpec.Modeling.Parse.Tests/SourcedClickParseTests.fs
        member: "route link binds app_name into the app_drill slot bound filters"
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

The block on the card is `data flow … end data flow`; the header lines of the example follow the
parser test `card flow links module ports and filters to slots`
(tests/DashSpec.Modeling.Parse.Tests/CardInteriorFlowParseTests.fs).

Example (multi-slot card):

```text
data flow
  report_heatmap_tz [rows] -> [rows] heatmap
  report_drill_tz [rows] -> [rows] drill
  usage_date -> [usage_date] heatmap
  usage_date -> [usage_date] drill
  app_name -> [app_name] heatmap
  app_name -> [app_name] drill
  bucket_time -> [bucket_time] drill
end data flow
```

## Legacy (parse still accepts; do not use in new specs)

Now: none of these forms is parsed — `CardParser` has no `input`, `data for` or `flow bind` member
(language/card/structured-card-and-report-composition).

| Legacy | Replace with |
|--------|--------------|
| `input <slot> from node.port` | `node [port] -> [rows] <slot>` |
| `flow bind <slot> f1, f2` | `f1 -> [f1] <slot>`, `f2 -> [f2] <slot>` |
| `data for <slot> bind …` | route links in `flow` |
| `input for <slot> from …` | module flow link |

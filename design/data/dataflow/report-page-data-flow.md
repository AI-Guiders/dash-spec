---
type: ADR
schema_version: 2
title: "Report/page data flow"
description: >-
  Report and page may declare `data flow` with the same link grammar as cards; data-flow
  consumers on report/page address card slots as `card.<cardId>.<slotRef>`, while `source` /
  `transformer` stay in the flow module.
status: accepted
implementation: >-
  Implemented by `ReportScopeDataFlowApplicator` (apply), targets are checked in
  `CardDataFlowTargets` (the diagnostic "must be card.<cardId>.<slotRef>"), link rules in
  `FlowGraphLinkRules`. Test: `tests/DashSpec.Modeling.Parse.Tests/ReportScopeDataFlowTests.fs`
  (`report data flow wires module node to card slot`). Which of the removed card forms
  (`data { }`, `data for`, `datasource`, `input` / `input for`) raise a parse error today was
  not checked; the current list of card forms is in `language/document/one-language`.
language: en-US
tags: [dashspec, adr, dataflow]

dod:
  domain: data
  object: dataflow
  decision: report-page-data-flow

boundaries:
  why: >-
    The original decision has no context section; it fixes only the split. `source` /
    `transformer` live in the flow module, so report, page and card need one place-agnostic way
    to declare data flow, and consumers outside a card must address slots unambiguously.
  when: >-
    Applies to the `data flow` declarations of a report, a page and a card. The module graph
    itself stays in `connect { flow "…" }` of `.dashflow`.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Document/ReportScopeDataFlowApplicator.fs
      - src/DashSpec.Modeling.Parse/Document/CardDataFlowTargets.fs
      - src/DashSpec.Modeling.Parse/DataFlow/FlowGraphLinkRules.fs
      - src/DashSpec.Modeling.Parse/Card/CardParser.fs
      - tests/DashSpec.Modeling.Parse.Tests/ReportScopeDataFlowTests.fs
    exclude: []

decision:
  what: >-
    `source` / `transformer` live only in the module `@flow` (`.dashflow` via `connect`). Report
    and page may declare `data flow` with the same link grammar as cards. Data-flow consumers on
    report/page use `card.<cardId>.<slotRef>` (not bare slot names). A card may still use
    `data flow` with bare slot ids for filter → slot and optional local module → slot links;
    report/page is preferred for module → card fan-out. Removed from cards (parse error):
    `data { }`, `data for`, `datasource`, `input` / `input for`. The module graph remains in
    `connect { flow "…" }`.
  trade_off: >-
    Breaking for card-local wiring: the removed forms stop parsing. Flow can be declared on the
    card and on the report/page — the choice of place stays with the author, and fan-out from a
    module to cards is spread over report/page declarations.

alternatives: []

invariants:
  - id: report-data-flow.sources-in-flow-module
    rule: >-
      `source` / `transformer` are declared only in the module `@flow` (`.dashflow` via
      `connect`); `data flow` of report, page and card carries only link lines.
    enforcement: manual
  - id: report-data-flow.report-page-same-grammar
    rule: >-
      Report and page may declare `data flow` with the same link grammar as cards.
    enforcement: test
  - id: report-data-flow.report-consumers-card-qualified
    rule: >-
      Data-flow consumers on report/page use `card.<cardId>.<slotRef>`, not bare slot names.
    enforcement: test
  - id: report-data-flow.legacy-card-forms-removed
    rule: >-
      `data { }`, `data for`, `datasource`, `input` / `input for` are removed from cards and
      raise a parse error.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/dataflow/qualified-flow-graph-kinds
    kind: complements
  - target: data/dataflow/data-plane
    kind: complements
  - target: presentation/card-interior/flow
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportScopeDataFlowApplicator.fs
        member: ReportScopeDataFlowApplicator.apply
      role: enforces
      invariants: [report-data-flow.report-page-same-grammar]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/CardDataFlowTargets.fs
        member: CardDataFlowTargets.expectCardSlot
      role: enforces
      invariants: [report-data-flow.report-consumers-card-qualified]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/FlowGraphLinkRules.fs
        member: FlowGraphLinkRules.validateLinks
      role: enforces
      invariants: [report-data-flow.report-page-same-grammar]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardParser.fs
      role: subject
      invariants: [report-data-flow.legacy-card-forms-removed]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/ReportScopeDataFlowTests.fs
        member: report data flow wires module node to card slot
      role: enforces
      invariants:
        - report-data-flow.report-page-same-grammar
        - report-data-flow.report-consumers-card-qualified
---

## Example

```text
report
  data flow
    peak_tz [rows] -> [rows] card.kpi.diagram
    usage_date -> [usage_date] card.kpi.diagram
  end data flow
end report
```

Module graph remains in `connect { flow "…" }`.

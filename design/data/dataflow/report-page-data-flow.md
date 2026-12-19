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
  Implemented. Report and page `data flow` blocks are parsed by
  `ReportScopeFlowParser.tryAddQualifiedBlock`
  (src/DashSpec.Modeling.Parse/Document/ReportScopeFlowParser.fs) and applied by
  `ReportScopeDataFlowApplicator.apply` (src/DashSpec.Modeling.Parse/Document/ReportScopeDataFlowApplicator.fs)
  in the `ScopeDataFlow` phase of `DocumentCompilePipeline.ScopeFlows`; a consumer must be
  `card.<cardId>.<slotRef>` (`CardDataFlowTargets.expectCardSlot`,
  src/DashSpec.Modeling.Parse/Document/CardDataFlowTargets.fs — "data-flow target '…' must be
  card.<cardId>.<slotRef>"); link lines are checked by `FlowGraphLinkRules.validateLinks`. Test:
  tests/DashSpec.Modeling.Parse.Tests/ReportScopeDataFlowTests.fs (`report data flow wires module
  node to card slot`). The flow unit is `module flow <id>` in `.ds`, connected by
  `import flows from <Namespace> as <alias>` and `connect` / `use flow <alias>`
  (src/DashSpec.Modeling.Parse/Document/DataFlowDocumentResolver.fs). Card forms today: `data flow`
  … `end data flow` (there is no `datasource` keyword in the card grammar — `DataSourceParser.fs`
  exists but is called only by its own tests); `CardParser.fs` has no handling for
  `data { }`, `data for`, `input` / `input for` — by `language/document/one-language` an unknown
  keyword gives one generic error with its position; no test asserts their rejection (not run).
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
    Applies to the `data flow` declarations of a report, a page and a card. The flow unit itself
    (`module flow <id>` in `.ds`) stays outside the report; the report selects it with
    `connect` / `use flow <alias>` after `import flows from <Namespace> as <alias>`.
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
    `source` / `transformer` live only in the flow unit (`module flow <id>` in `.ds`, connected by
    `import flows … as <alias>` and `connect` / `use flow <alias>`). Report
    and page may declare `data flow` with the same link grammar as cards. Data-flow consumers on
    report/page use `card.<cardId>.<slotRef>` (not bare slot names). A card may still use
    `data flow` with bare slot ids for filter → slot and optional local module → slot links;
    report/page is preferred for module → card fan-out. Removed from cards: `data { }`, `data for`,
    `input` / `input for` (`language/document/one-language`); `datasource` is not a card keyword —
    rows come from the flow or from a card preset (`use <card-preset>`).
    The module graph stays in the imported flow unit.
  trade_off: >-
    Breaking for card-local wiring: the removed forms stop parsing. Flow can be declared on the
    card and on the report/page — the choice of place stays with the author, and fan-out from a
    module to cards is spread over report/page declarations.

alternatives: []

invariants:
  - id: report-data-flow.sources-in-flow-module
    rule: >-
      `source` / `transformer` are declared only in the flow unit (`module flow <id>` in `.ds`,
      selected by `connect` / `use flow <alias>`); `data flow` of report, page and card carries
      only link lines.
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
      `data { }`, `data for`, `input` / `input for` are removed from cards and do not parse
      (`language/document/one-language`); `datasource` is not a card keyword either — a card takes
      rows from the flow or from a card preset (`use <card-preset>`).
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
  - target: language/document/one-language
    kind: complements
  - target: language/data-source/sql-datasource-carriers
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

Module graph remains in the imported flow unit. Now: `connect` / `use flow <alias>` / `end connect`
after `import flows from <Namespace> as <alias>` (`language/document/import-namespaces`).

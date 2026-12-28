---
type: ADR
schema_version: 2
title: "Dashboard shell wiring pipeline (SSOT)"
description: >-
  Qualified scope flows of the report shell (data, placement, route) are applied in one fixed order
  by a single pipeline module, once after the report body is parsed, instead of scattered applicator
  calls from parsers.
status: accepted
implementation: >-
  Implemented in F# under `src/DashSpec.Modeling.Parse/Document/`: `DocumentCompilePipeline`
  (`ScopeFlows`, `compileScopeFlows`; `compileReportModule` runs `resolveImports` and then the scope
  flows) and the facade module `ReportScopeFlowPipeline`. The scope flows are covered by parse tests
  (see code_correspondence). Names from the original that are not in the tree:
  `DashboardShellWiringPipeline`, `DocumentModuleParser`, `SectionModuleParser`, and the include expander
  with its linking entry point (tab and report bodies are parsed by `SectionParser` and `ReportBodyParser`;
  imports are resolved by `ModuleImportResolver.resolve`).
language: en-US
tags: [dashspec, adr, document]

dod:
  domain: language
  object: document
  decision: dashboard-shell-wiring-pipeline

boundaries:
  why: >-
    Qualified scope flows (`data` / `show` / `wire` / `action`) were applied by calling separate
    applicators from the document and tab module parsers. That duplicated order, was easy to forget
    on new entry points, and forced card parse-time validation before the report `data flow` could
    wire slots (workarounds in the slot builder).
  when: >-
    Applies after the report body is parsed, on every entry point that builds a report: scope flows
    are applied once, through the pipeline. Not covered (v1): single-pass parse interleaving cards
    and report `data flow` (still two-phase — parse the shell, then wire); merging import
    resolution and the wiring pipeline into one type (same pattern, separate concerns).
  where:
    include:
      - src/DashSpec.Modeling.Parse/Document/DocumentCompilePipeline.fs
      - src/DashSpec.Modeling.Parse/Document/ReportScopeFlowPipeline.fs
      - src/DashSpec.Modeling.Parse/Document/ReportBodyParser.fs
      - src/DashSpec.Modeling.Parse/Document/SectionParser.fs
      - src/DashSpec.Modeling.Parse/Document/DocumentFlowMaterializer.fs
      - src/DashSpec.Modeling.Parse/Document/DocumentWiringGraphBuilder.fs
      - src/DashSpec.Modeling.Core/FlowGraphKind.fs
      - tests/DashSpec.Modeling.Parse.Tests/ReportScopeDataFlowTests.fs
      - tests/DashSpec.Modeling.Parse.Tests/ReportScopePlacementTests.fs
      - tests/DashSpec.Modeling.Parse.Tests/ReportScopeWiringGraphTests.fs
    exclude: []

decision:
  what: >-
    `DocumentCompilePipeline.ScopeFlows` (alias `ReportScopeFlowPipeline`) is the only place that
    defines the post-parse scope flow order on the report compile context: `ScopeDataFlow` (report /
    page `data flow` → `card.<id>.<slot>`, plus validation that every slot is wired), then
    `ScopePlacementFlow` (`placement flow` → report / page / card toolbars), then `ScopeRouteFlow`
    (show / wire / action → chrome, host, events). Entry points call
    `DocumentCompilePipeline.compileScopeFlows` once after the report body is parsed — one
    orchestrator, not scattered calls, the same lifecycle idea as import binding
    (language/document/document-compile-pipeline). New applicators for scope flows register a phase
    in `DocumentCompilePipeline.ScopeFlows.definitions`; parsers do not call them.
  trade_off: >-
    Parsing stays two-phase — parse the shell, then wire; in exchange there is exactly one place that
    owns the order.

alternatives: []

invariants:
  - id: scope-flows.pipeline-is-single-owner
    rule: >-
      `DocumentCompilePipeline.ScopeFlows` is the only place that defines the post-parse order of
      scope flows on the report compile context.
    enforcement: manual
  - id: scope-flows.fixed-order
    rule: >-
      Order: data flow → placement flow → route flow (show / wire / action).
    enforcement: manual
  - id: scope-flows.every-slot-wired
    rule: >-
      `ScopeDataFlow` wires `card.<id>.<slot>` from the report / page `data flow` and validates that
      every slot is wired.
    enforcement: test
  - id: scope-flows.placement-flow-wires-toolbars
    rule: >-
      `ScopePlacementFlow` applies `placement flow` to report / page / card toolbars.
    enforcement: test
  - id: scope-flows.applicators-register-phase
    rule: >-
      New applicators for scope flows register a phase in `ScopeFlows.definitions`; parsers do not
      call them.
    enforcement: manual
  - id: scope-flows.called-once-after-body-parse
    rule: >-
      Entry points call `compileScopeFlows` once after the report body is parsed.
    enforcement: manual
  - id: scope-flows.registry-is-keywords-pipeline-is-order
    rule: >-
      The flow graph kind registry holds the author-facing qualified block keywords; the pipeline is
      the order in which those partitions are applied to the compile context.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/dataflow/qualified-flow-graph-kinds
    kind: complements
  - target: data/dataflow/report-page-data-flow
    kind: complements
  - target: language/document/file-includes-and-stdlib
    kind: complements
  - target: language/document/document-compile-pipeline
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentCompilePipeline.fs
        member: DocumentCompilePipeline.compileScopeFlows
      role: enforces
      invariants:
        - scope-flows.pipeline-is-single-owner
        - scope-flows.called-once-after-body-parse
        - scope-flows.fixed-order
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentCompilePipeline.fs
        member: DocumentCompilePipeline.ScopeFlows.apply
      role: enforces
      invariants:
        - scope-flows.fixed-order
        - scope-flows.every-slot-wired
        - scope-flows.placement-flow-wires-toolbars
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentCompilePipeline.fs
        member: DocumentCompilePipeline.ScopeFlows.definitions
      role: subject
      invariants: [scope-flows.applicators-register-phase]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportScopeFlowPipeline.fs
        member: ReportScopeFlowPipeline
      role: enforces
      invariants: [scope-flows.pipeline-is-single-owner]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/FlowGraphKind.fs
        member: FlowGraphKindRegistry
      role: subject
      invariants: [scope-flows.registry-is-keywords-pipeline-is-order]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/ReportScopeDataFlowTests.fs
        member: "report data flow wires module node to card slot"
      role: enforces
      invariants: [scope-flows.every-slot-wired]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/ReportScopePlacementTests.fs
        member: "placement flow wires filters to report and card"
      role: enforces
      invariants: [scope-flows.placement-flow-wires-toolbars]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DefaultFlowWiringTests.fs
        member: card without wiring and without a connected flow stays loud
      role: enforces
      invariants: [scope-flows.every-slot-wired]
---

## Parse vs wire

| Stage | Responsibility |
|-------|----------------|
| Token parse (`CardParser`, `parseReportBlock`, …) | Collect AST; card slots may use **deferred** data placeholders until wiring runs. |
| `IncludeExpander` / `connect` | Register external units (diagram, dashflow, layout, …). Now: `DocumentCompilePipeline.resolveImports` (`ModuleImportResolver.resolve`) / `connect`. |
| **`DocumentCompilePipeline.compileScopeFlows`** | Resolve all scope **flow** sections onto cards. |
| `DocumentFlowMaterializer.materialize` | Resolve dashflow node → `DataSource` on cards (document level). |
| `DocumentWiringGraphBuilder.build` | Export unified graph for Studio. |

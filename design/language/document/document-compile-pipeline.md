---
type: ADR
schema_version: 2
title: "Document compile pipeline (phase registry)"
description: >-
  DocumentCompilePipeline is the single orchestrator of post-parse compile: behaviour is added by
  registering a phase in one of two registries, while applicators stay separate modules and
  parsers never call them directly.
status: accepted
implementation: >-
  Implemented in src/DashSpec.Modeling.Parse/Document/DocumentCompilePipeline.fs: the registries
  `ScopeFlows` (data → placement → route) and `Document` (materialize → filter_flow → wiring_graph →
  validate) and the entry points `compileReportModule` (imports, then scope flows), `resolveImports`
  (`ModuleImportResolver.resolve`), `compileScopeFlows`, `attachWiringGraph`,
  `attachWiringGraphAndValidate`, `attachFilterFlowWiringAndValidate` and `completeDocument`;
  DashboardComposer finishes the merged document via `completeDocument`. ReportScopeFlowPipeline.fs is
  a facade over `ScopeFlows` (the old name kept for cross-references). `IncludeExpander` is not in the
  tree — import resolution is a separate bind stage. No test that references the pipeline directly
  was found under tests/.
language: en-US
tags: [dashspec, adr, document]

dod:
  domain: language
  object: document
  decision: document-compile-pipeline

boundaries:
  why: >-
    Post-parse compile has two targets — the report scope flows that end in `ReportCompileContext`
    and the assembled `DashboardDocument` — and it needs one place where phases are registered and
    ordered instead of parsers wiring applicators by hand. Terminology: `ReportCompileContext` is
    the mutable parse-time state for the `report` / `@tab` body (it replaces the legacy name
    *dashboard shell context*); `compileScopeFlows` applies the `ScopeFlows` registry and is not a
    terminal *shell*.
  when: >-
    Applies to post-parse compile of a document, from the parsed report body to the validated
    document. Not in scope: nested classes with implementations (F# modules and registries are
    used); merging import resolution into the phase registries — imports are a separate bind stage.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Document/DocumentCompilePipeline.fs
      - src/DashSpec.Modeling.Parse/Document/ReportScopeFlowPipeline.fs
      - src/DashSpec.Modeling.Parse/Document/ReportScopeDataFlowApplicator.fs
      - src/DashSpec.Modeling.Parse/Document/ReportScopeFlowApplicator.fs
      - src/DashSpec.Modeling.Parse/Document/ReportScopePlacementApplicator.fs
      - src/DashSpec.Modeling.Parse/Document/DocumentFlowMaterializer.fs
      - src/DashSpec.Modeling.Parse/Document/DocumentWiringGraphBuilder.fs
      - src/DashSpec.Modeling.Parse/Document/DashboardValidator.fs
      - src/DashSpec.Modeling.Parse/Document/DashboardComposer.fs
    exclude:
      - src/DashSpec.Modeling.Parse/Document/ModuleImportResolver.fs

decision:
  what: >-
    `DocumentCompilePipeline` is the single orchestrator for post-parse compile with two phase
    registries: `ScopeFlows` — data → placement → route, targeting `ReportCompileContext`; and
    `Document` — materialize → filter_flow → wiring_graph → validate, targeting `DashboardDocument`. Applicators
    (`ReportScopeDataFlowApplicator`, …), `DocumentFlowMaterializer`, `DocumentWiringGraphBuilder`
    and `DashboardValidator` stay separate modules; new behaviour registers a phase, and parsers do
    not call applicators directly. `ReportScopeFlowPipeline` remains a thin alias for references to
    the dashboard shell wiring pipeline (`language/document/dashboard-shell-wiring-pipeline`).
  trade_off: ""

alternatives: []

invariants:
  - id: compile-pipeline.single-orchestrator
    rule: >-
      `DocumentCompilePipeline` is the single orchestrator of post-parse compile: new behaviour
      registers a phase, and parsers do not call applicators directly.
    enforcement: manual
  - id: compile-pipeline.applicators-stay-separate
    rule: >-
      Applicators, `DocumentFlowMaterializer`, `DocumentWiringGraphBuilder` and
      `DashboardValidator` remain separate modules; the pipeline only orders them.
    enforcement: manual
  - id: compile-pipeline.include-is-a-separate-stage
    rule: >-
      Import resolution is not merged into the phase registries: it is a separate bind stage
      (`resolveImports` → `ModuleImportResolver.resolve`) that runs before the scope flows
      (`language/document/import-namespaces`).
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/document/dashboard-shell-wiring-pipeline
    kind: complements
  - target: presentation/placement/flow
    kind: complements
  - target: language/document/import-namespaces
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentCompilePipeline.fs
        member: DocumentCompilePipeline.compileScopeFlows
      role: enforces
      invariants: [compile-pipeline.single-orchestrator]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentCompilePipeline.fs
        member: DocumentCompilePipeline.attachWiringGraphAndValidate
      role: enforces
      invariants: [compile-pipeline.single-orchestrator]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentCompilePipeline.fs
        member: DocumentCompilePipeline.completeDocument
      role: enforces
      invariants: [compile-pipeline.single-orchestrator]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DashboardComposer.fs
        member: completeDocument
      role: subject
      invariants: [compile-pipeline.single-orchestrator]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportScopeFlowPipeline.fs
        member: ReportScopeFlowPipeline
      role: exception
      invariants: [compile-pipeline.single-orchestrator]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportScopeDataFlowApplicator.fs
        member: ReportScopeDataFlowApplicator
      role: subject
      invariants: [compile-pipeline.applicators-stay-separate]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentFlowMaterializer.fs
        member: DocumentFlowMaterializer
      role: subject
      invariants: [compile-pipeline.applicators-stay-separate]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentWiringGraphBuilder.fs
        member: DocumentWiringGraphBuilder
      role: subject
      invariants: [compile-pipeline.applicators-stay-separate]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DashboardValidator.fs
        member: DashboardValidator
      role: subject
      invariants: [compile-pipeline.applicators-stay-separate]
---

## Registries

| Registry | Phases | Target |
|----------|--------|--------|
| **`ScopeFlows`** | data → placement → route | `ReportCompileContext` |
| **`Document`** | materialize → filter_flow → wiring_graph → validate | `DashboardDocument` |

## Public API

- `compileReportModule` — after the module header is parsed: `resolveImports` (bind phase,
  `ModuleImportResolver`), then `compileScopeFlows`.
- `compileScopeFlows` — after the report body is parsed; runs the `ScopeFlows` registry.
- `attachWiringGraphAndValidate` — the document is assembled from `ReportCompileContext`; dashflow
  is not materialized yet.
- `attachFilterFlowWiringAndValidate` — dashboard parse-time finish: filter flow synthesis + wiring +
  validation.
- `completeDocument` — full document registry (used by `DashboardComposer` and a standalone
  `module section`).

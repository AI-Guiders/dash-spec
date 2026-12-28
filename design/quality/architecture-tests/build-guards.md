---
type: ADR
schema_version: 2
title: "Architecture build guards — analyzers + source rules"
description: >-
  Architecture rules fail the build instead of living in review notes: Roslyn analyzers at Error
  severity, legacy regex source guards validated by architecture tests, and assembly dependency
  tests.
status: accepted
implementation: >-
  In code. Analyzer ids: DSCHOST001–003 (`HostShellLayerAnalyzer`), DSPEC020 and DSPEC021
  (`DataAcquisitionIoBoundaryAnalyzer`), DSPEC030 (`UntypedRowBagAnalyzer`), DSPEC031–034
  (`TypedRowWireAnalyzer`), all at severity Error; `TextBoundaryInvariantAnalyzer` adds
  DSPEC040–042, which are not part of this decision. The analyzers are referenced as `Analyzer`
  from `DashSpec.Host`, `DashSpec.Surface.Blazor`, `DashSpec.Execution.Core` (the project
  `DashSpec.Core` no longer exists), `DashSpec.Execution.Runtime`, `DashSpec.Execution.Compilation`,
  `connectors/*` and `publishing/DashSpec.Publishing.SqlServer`. Layer paths are normalized by the
  internal `LogicalPathCompat` struct of the analyzer project (aligned with the platform
  `LogicalPath` type); no project references the platform paths package.
  `architecture/host-source-guards.json` has three scopes on the viewer UI paths —
  `src/DashSpec.Surface.Blazor` (components and `Services/Presentation`), Host-owned components
  and the Admin plugin — wider than the `src/DashSpec.Host` paths named at decision time: the
  scopes followed the viewer UI when it moved to Surface.Blazor
  (`host/surface-blazor/separation-and-contract-testing`, phase B3). The Cyrillic scope
  (`ARCH-0077-CYRILLIC-INLINE`) was added by `host/host/ui-copy-ssot` and raised the allowlist
  from 3 to 16 entries. Allowlist entries carry only `file` and `rule`; a link to a composer/view
  migration task is not recorded in the file. No test runs the Roslyn analyzers themselves. In
  `LayerDependencyTests` the Host rule is `Host_must_not_parse_or_compile_dashspec` (a list of
  Modeling.Parse namespaces and types per
  `quality/architecture-tests/surfaces-read-ir-must-not-parse`), not a whole-assembly ban;
  `Execution_Runtime_must_not_reference_Host`, `Viz_must_not_reference_Host` and
  `Filters_must_not_reference_Host` are present as written.
language: en-US
tags: [dashspec, adr, architecture-tests]

dod:
  domain: quality
  object: architecture-tests
  decision: build-guards

boundaries:
  why: >-
    `host/host/shell-composed-view` defines Host as a shell over a composed view. Regressions
    (navigation `Count > 1`, date sort/format in UI, payload builders in Blazor) are easy to
    reintroduce in pull requests because nothing failed the build.
  when: >-
    Applies on every `dotnet build` and CI run to the Host / viewer sources and to the layer
    boundaries between assemblies. Not covered: full ArchUnit for every namespace (rules are
    added incrementally); Razor semantic analysis in Roslyn (source guards are used for
    `.razor`).
  where:
    include:
      - src/DashSpec.Analyzers/HostShellLayerAnalyzer.cs
      - src/DashSpec.Analyzers/DataAcquisitionIoBoundaryAnalyzer.cs
      - src/DashSpec.Analyzers/UntypedRowBagAnalyzer.cs
      - src/DashSpec.Analyzers/TypedRowWireAnalyzer.cs
      - architecture/host-source-guards.json
      - tests/DashSpec.Architecture.Tests/HostSourceGuardTests.cs
      - tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
    exclude: []

decision:
  what: >-
    Three enforcement layers, all run on `dotnet build` / CI. 1. Roslyn analyzers
    (`DashSpec.Analyzers`), referenced as `Analyzer` from `DashSpec.Host`,
    `DashSpec.Execution.Core`, `DashSpec.Execution.Runtime`, `DashSpec.Execution.Compilation`,
    `DashSpec.Surface.Blazor`, `connectors/*` and `publishing/DashSpec.Publishing.SqlServer`; layer
    paths via `LogicalPath` normalization (`LogicalPathCompat` in the analyzer project, aligned
    with the platform `LogicalPath`); severity Error — blocks compile (rule table below). 2.
    Source guards (`architecture/host-source-guards.json`, legacy): regex rules on the viewer UI
    paths — `src/DashSpec.Host`, `src/DashSpec.Surface.Blazor` and the Admin plugin; at decision
    time only `src/DashSpec.Host` — validated by `DashSpec.Architecture.Tests`; new architecture
    rules use Roslyn or NetArchTest, not JSON; the file shrinks as the Host shell migration
    (`host/host/shell-composed-view`) completes. Rules: report navigation heuristics
    (`Tabs.Count > 1`, `Pages.Count > 1`, `ActiveSectionPages().Count > 1`) — ARCH-0074-*; payload
    APIs in UI/presentation folders; inline Cyrillic in viewer UI `.razor` — ARCH-0077-*
    (`host/host/ui-copy-ssot`, `host-ui-cyrillic-baseline.json`). Allowlist entries are technical
    debt: each line must link to a composer/view migration task; the list must shrink, never
    grow without an ADR note. 3. Assembly dependency tests (NetArchTest) in
    `DashSpec.Architecture.Tests`: `DashSpec.Host` must not call the F# parse and compile points
    (the list of forbidden `DashSpec.Modeling.Parse` namespaces and types kept in the test;
    reading IR types is allowed — refined by
    `quality/architecture-tests/surfaces-read-ir-must-not-parse`); `DashSpec.Execution.Runtime`,
    `DashSpec.Viz`, `DashSpec.Filters` must not depend on `DashSpec.Host`. New Host business
    logic in a wrong folder breaks CI immediately; Composer P2 (remove `Count > 1`) is: delete
    allowlist rows and fix sources.
  trade_off: >-
    Three layers instead of one: the JSON source guards are regex heuristics over paths (there
    is no Razor semantic analysis in Roslyn), and their allowlist is technical debt that may only
    shrink. Full ArchUnit for every namespace is not introduced — rules are added one by one.

alternatives: []

invariants:
  - id: build-guards.analyzers-are-errors
    rule: >-
      The analyzer rules (DSCHOST001–003, DSPEC020, DSPEC021, DSPEC030–034) have severity Error:
      a violation blocks compile.
    enforcement: static-analysis
  - id: build-guards.new-rules-not-json
    rule: >-
      New architecture rules are written as Roslyn analyzers or NetArchTest rules, not as JSON
      source guards.
    enforcement: manual
  - id: build-guards.allowlist-only-shrinks
    rule: >-
      Allowlist entries of the source guards are technical debt: each line links to a
      composer/view migration task; the list shrinks and never grows without an ADR note.
    enforcement: manual
  - id: build-guards.source-guards-validated-by-tests
    rule: >-
      The regex rules of `architecture/host-source-guards.json` are validated by
      `DashSpec.Architecture.Tests` (`HostSourceGuardTests`) on `dotnet build` / CI.
    enforcement: test
  - id: build-guards.host-not-on-parser
    rule: >-
      `DashSpec.Host` must not call the F# parse and compile points: the list of forbidden
      `DashSpec.Modeling.Parse` namespaces and types kept in
      `LayerDependencyTests.Host_must_not_parse_or_compile_dashspec`. Reading IR types is
      allowed (refined by `quality/architecture-tests/surfaces-read-ir-must-not-parse`).
    enforcement: test
  - id: build-guards.runtime-viz-filters-not-on-host
    rule: >-
      `DashSpec.Execution.Runtime`, `DashSpec.Viz`, `DashSpec.Filters` must not depend on
      `DashSpec.Host`.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: compiler/modeling-execution/split-fsharp
    kind: complements
  - target: host/host/shell-composed-view
    kind: complements
  - target: quality/analyzers/data-acquisition-boundary
    kind: complements
  - target: data/row-types/batch-analyzers
    kind: complements
  - target: host/host/ui-copy-ssot
    kind: complements
  - target: quality/architecture-tests/surfaces-read-ir-must-not-parse
    kind: constrains

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Analyzers/HostShellLayerAnalyzer.cs
        member: HostShellLayerAnalyzer
      role: enforces
      invariants: [build-guards.analyzers-are-errors]
    - anchor:
        family: code
        file: src/DashSpec.Analyzers/DataAcquisitionIoBoundaryAnalyzer.cs
        member: DataAcquisitionIoBoundaryAnalyzer
      role: enforces
      invariants: [build-guards.analyzers-are-errors]
    - anchor:
        family: code
        file: src/DashSpec.Analyzers/UntypedRowBagAnalyzer.cs
        member: UntypedRowBagAnalyzer
      role: enforces
      invariants: [build-guards.analyzers-are-errors]
    - anchor:
        family: code
        file: src/DashSpec.Analyzers/TypedRowWireAnalyzer.cs
        member: TypedRowWireAnalyzer
      role: enforces
      invariants: [build-guards.analyzers-are-errors]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/HostSourceGuardTests.cs
        member: Host_sources_respect_architecture_guard_config
      role: enforces
      invariants:
        - build-guards.source-guards-validated-by-tests
        - build-guards.allowlist-only-shrinks
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
        member: Host_must_not_parse_or_compile_dashspec
      role: enforces
      invariants: [build-guards.host-not-on-parser]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
        member: Execution_Runtime_must_not_reference_Host
      role: enforces
      invariants: [build-guards.runtime-viz-filters-not-on-host]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
        member: Viz_must_not_reference_Host
      role: enforces
      invariants: [build-guards.runtime-viz-filters-not-on-host]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
        member: Filters_must_not_reference_Host
      role: enforces
      invariants: [build-guards.runtime-viz-filters-not-on-host]
---

## 1. Roslyn analyzers (`DashSpec.Analyzers`)

| Id | Rule |
|----|------|
| **DSCHOST001** | `ChartDataBuilder`, `MatrixPayloadBuilder`, `AxisLabelSort` only under `Services/Rendering/` |
| **DSCHOST002** | `LabelFormat` only under `Services/Rendering/`, `Program.cs`, `Configuration/`, `Services/Diagnostics/` |
| **DSCHOST003** | `DateValueCodec` forbidden under `Components/` and `Services/Presentation/` |
| **DSPEC020** | SQL client types only in the acquisition layer (`connectors/**`, `publishing/**`) |
| **DSPEC021** | External I/O (`File`, `Directory`, `FileInfo`, `DirectoryInfo`, `Process`, `HttpClient`) forbidden in `Execution.Runtime` |
| **DSPEC030** | Untyped row dictionaries forbidden in the data plane and `DashSpec.Abstractions`, except acquisition materialization |
| **DSPEC031–034** | Typed row wire — see `data/row-types/batch-analyzers` |

Layer paths: `LogicalPath` normalization (`LogicalPathCompat` in the analyzer project; see
`quality/analyzers/data-acquisition-boundary`).

## 2. Source guards (`architecture/host-source-guards.json`) — legacy

Scopes follow the viewer UI: `src/DashSpec.Surface.Blazor` (components and
`Services/Presentation`), Host-owned components and the Admin plugin.

- Report nav heuristics (`Tabs.Count > 1`, `Pages.Count > 1`, `ActiveSectionPages().Count > 1`) —
  **ARCH-0074-\***.
- Payload APIs in UI/presentation folders.
- Inline Cyrillic in viewer UI `.razor` — **ARCH-0077-\***; see `host/host/ui-copy-ssot` and
  `architecture/host-ui-cyrillic-baseline.json`.

## 3. Assembly dependency tests (NetArchTest)

`DashSpec.Architecture.Tests`:

- `DashSpec.Host` must not call the F# parse and compile points — the forbidden list is kept in
  `Host_must_not_parse_or_compile_dashspec`; reading IR types is allowed
  (`quality/architecture-tests/surfaces-read-ir-must-not-parse`).
- `DashSpec.Execution.Runtime`, `DashSpec.Viz`, `DashSpec.Filters` must not depend on
  `DashSpec.Host`.

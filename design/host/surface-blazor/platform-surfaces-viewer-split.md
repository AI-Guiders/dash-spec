---
type: ADR
schema_version: 2
title: "DashSpec Platform vs surfaces (Web Host = viewer)"
description: >-
  DashSpec is a headless-capable BI platform (engine, contracts, shared report session); the
  web Host and the desktop Studio are deployable surfaces that host a platform session and do
  not own DSL semantics.
status: accepted
implementation: >-
  In code: `DashSpec.Presentation` (shared Razor library) is extracted from Host;
  `IReportPreviewSession` (`src/DashSpec.Abstractions/Session`) and `ReportPreviewSession`
  (`src/DashSpec.Execution.Core/Session`) exist, session contract tests live in
  `tests/DashSpec.Platform.Session.Tests`; no test compares payload hashes between Host and
  Studio Preview. `IReportSession` lives in `src/DashSpec.Viz/Platform`, not in
  `DashSpec.Abstractions` as the target package map lists; `DashSpec.Connectors.*`,
  `DashSpec.Catalog.*`, `DashSpec.Core` and `DashSpec.Platform.*` projects do not exist in `src/`
  (connectors ship as plugins; the platform layers are Modeling.Parse, Execution.Compilation,
  Execution.Runtime). Next to the web Host there is the CLI `dsc` (`src/DashSpec.Cli`, with a
  `validate` command). Studio is not a desktop app: it is the host plugin
  `plugins/DashSpec.Plugin.Studio` (page `/studio`; references Presentation and Surface.Blazor,
  not `DashSpec.Host`), see `plugins/studio/host-plugin`. Not in code: the headless API / BFF
  surface.
language: en-US
tags: [dashspec, adr, host]

dod:
  domain: host
  object: surface-blazor
  decision: platform-surfaces-viewer-split

boundaries:
  why: >-
    DashSpec reads as «Blazor host + DSL» — one deployable (`DashSpec.Host`) and product
    `.dashspec` in planet repos (for example the demo sample); that worked for v0/v1 pilots.
    Pressure builds from three directions: Host overload — viewer, dev `/dev/spec`,
    admin/control center, consumption commands and authoring affordances compete on one web
    surface; a second surface — DashSpec Studio (desktop authoring + Report Preview) needs the
    same session/runtime as Host, not a forked renderer; the platform thesis — evolve DashSpec
    into a git-native BI platform (engine + contracts + semantic layer), where web is one
    viewer, not the product definition.
  when: >-
    Applies to the horizontal split between the platform (engine and contracts) and its
    deployable surfaces: web Host, Studio, future BFF / partner surfaces
    (`host/surface-blazor/as-plugins-bff`). Not goals of this decision: implementing the Studio
    repo or the Presentation extract (follow-up work); merging Host and Studio into one
    executable; replacing the guiders-platform federation patterns; committing to embed or
    mobile viewers before Studio proves the shared session.
  where:
    include:
      - src/DashSpec.Presentation/**
      - src/DashSpec.Abstractions/Session/**
      - src/DashSpec.Execution.Core/Session/**
      - src/DashSpec.Host/**
      - tests/DashSpec.Platform.Session.Tests/**
    exclude: []

decision:
  what: >-
    DashSpec Platform — a headless-capable BI engine and contracts: DSL parse / resolve /
    effective model; connectors (plugin families), query budget, parameterized SQL; catalog,
    access, runtime manifest, git catalog push (`host/git-catalog/push-sync`); viz/diagram
    plugin registry (`host/host/solid-ports-viz-registry`,
    `plugins/plugin-kernel/families-and-microkernel-host`); report session — filter state,
    bind, refresh pipeline, payload builders, shared by all surfaces; CommandPlane adapter for
    consumption commands (`presentation/commands/filter-command-palette`); optional
    Presentation package — shared UI components extracted from Host for Studio parity.
    Surfaces are deployable apps that host a platform session and do not own DSL semantics:
    `DashSpec.Host` (web) is the consumption viewer — browser deploy with filters, drill and
    the slash palette; DashSpec Studio is the authoring viewer — spec tree, layout
    board, Data Lab, Script Pad, Report Preview (in code it is a host plugin page,
    `plugins/studio/host-plugin`, not a desktop app); a Surface.Bff / partner surface (future)
    serves SPA, partner portal and iframe over the same session. One `.dashspec`, many
    projections. Host slimming: Host keeps rendering of the resolved report, consumption
    command surfaces that mutate the session only, catalog runtime with API key / access gate,
    the git catalog sync webhook consumer, and the ops/admin that must be server-side
    (`host/control-center/witdb-settings`) kept minimal on the viewer deploy; the authoring
    command catalog, the Data Lab SQL REPL with view promotion, Script Pad and the `/dev/spec`
    effective tree as product UX move out to Studio or a platform CLI — Host may retain
    read-only dev endpoints behind a flag until Studio v1 ships. Planet never forks
    parse/resolve; surfaces never embed ETL.
  trade_off: >-
    Platform grade is proven by the second surface: v1 ships only the shared Presentation
    package and session between Host and Studio Preview, while `dashspec validate` CLI,
    semantic catalog, headless render / export API, multi-tenant registry and embed SDK are
    deferred to later phases; every new surface requires session parity tests.

alternatives: []

invariants:
  - id: platform.surfaces-do-not-own-dsl-semantics
    rule: >-
      A surface hosts a platform session and never owns DSL semantics.
    enforcement: manual
  - id: platform.report-session-shared-by-surfaces
    rule: >-
      Filter state, bind, refresh pipeline and payload builders live in the platform report
      session shared by all surfaces, not in a surface.
    enforcement: manual
  - id: platform.consumption-commands-mutate-session-only
    rule: >-
      Consumption command surfaces (toolbar, slash palette, command line) mutate the session
      only.
    enforcement: manual
  - id: platform.planet-never-forks-parser
    rule: >-
      Planet never forks parse/resolve; surfaces never embed ETL.
    enforcement: manual
  - id: platform.studio-references-platform-not-host
    rule: >-
      Studio references platform packages and Presentation; it does not reference the
      `DashSpec.Host` web project.
    enforcement: manual
  - id: platform.new-surface-needs-session-parity-tests
    rule: >-
      A new surface comes with session parity tests: the same spec gives the same payload hash
      in Host and in Studio Preview.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: host/host/solid-ports-viz-registry
    kind: complements
  - target: host/dev-spec/resolve-and-dashboard-palette
    kind: complements
  - target: plugins/plugin-kernel/families-and-microkernel-host
    kind: complements
  - target: host/git-catalog/push-sync
    kind: complements
  - target: host/control-center/witdb-settings
    kind: complements
  - target: presentation/commands/filter-command-palette
    kind: complements
  - target: plugins/studio/host-plugin
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Presentation/DashSpec.Presentation.csproj
      role: subject
      invariants: [platform.studio-references-platform-not-host]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Session/IReportPreviewSession.cs
        member: IReportPreviewSession
      role: enforces
      invariants: [platform.report-session-shared-by-surfaces]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/Session/ReportPreviewSession.cs
        member: ReportPreviewSession
      role: enforces
      invariants: [platform.report-session-shared-by-surfaces]
    - anchor:
        family: code
        file: src/DashSpec.Viz/Platform/IReportSession.cs
        member: IReportSession
      role: enforces
      invariants: [platform.report-session-shared-by-surfaces]
    - anchor:
        family: code
        file: tests/DashSpec.Platform.Session.Tests/ReportSessionContractTests.cs
        member: ReportSession_and_preview_session_are_platform_distinct_types
      role: enforces
      invariants: [platform.report-session-shared-by-surfaces]
---

## Layer diagram

```text
┌──────────────── DashSpec Platform (dash-spec repo) ────────────────┐
│  Core · Connectors · Catalog · Session · Viz registry            │
│  CommandPlane adapter · Presentation (shared RCL, extract)       │
│  Authoring hooks (dev resolve, validate CLI roadmap)             │
└────────────────────────────┬─────────────────────────────────────┘
                             │ IReportSession / same builders
         ┌───────────────────┼───────────────────┬─────────────────┐
         ▼                   ▼                   ▼                 ▼
   DashSpec.Host        DashSpec Studio      Embed (TBD)      Headless API (TBD)
   Blazor Server        WPF + WebView2       partner          export/schedule
   (viewer)             (authoring viewer)
```

Now: Studio is a host plugin page (`plugins/DashSpec.Plugin.Studio`, `plugins/studio/host-plugin`),
not a WPF app; Embed and Headless API are not in code.

## Planet vs platform (federation alignment)

Per [GUIDERS-ADR-0053](https://github.com/AI-Guiders/guiders-platform/blob/main/docs/adr/GUIDERS-ADR-0053-planet-responsibilities.md):

| Owner | Owns |
|-------|------|
| **DashSpec Platform** | DSL grammar, Core, connectors, session contracts, Presentation primitives |
| **Planet** (demo, …) | `.dashspec` content, SQL/ETL, warm views, runtime TOML, domain catalogs |
| **Studio planet** | Desktop chrome, Data Lab, deck (`.deck`), authoring `.catalog` Execute bodies |
| **guiders-platform** | CommandPlane, Authoring quarry (`.catalog`), Cockpit — **not** dashspec grammar |

Planet **never** forks parse/resolve; surfaces **never** embed ETL.

## BI platform roadmap (not v1 scope)

Platform-grade capabilities — incremental, proof by **second surface** (Studio):

| Phase | Capability | Proof |
|-------|------------|-------|
| **v1** | Shared `Presentation` + session between Host and Studio Preview | Studio bootstrap |
| **v1.1** | `dashspec validate` CLI, catalog CI hooks | Planet repos |
| **v2** | Semantic catalog (metric names without view names in every card) | product-level roadmap |
| **v2.1** | Headless render / export API (PDF, PNG, scheduled) | Third surface ADR |
| **v3** | Multi-tenant catalog registry, embed SDK | External consumer |

**Not platform:** full ETL designer, SSMS-class DBA (dba-studio), proprietary binary report
project format.

## Package map (target)

```text
DashSpec.Core                    parse, resolve, bind, query planning
DashSpec.Connectors.*            SqlServer, …
DashSpec.Catalog.*               dashcatalog, git push sync
DashSpec.Presentation            shared Blazor/Hybrid components (extract from Host)
DashSpec.Host                    web viewer shell (thin)
DashSpec.Abstractions            IReportSession, ports for Studio/embed

dash-spec-studio (planet repo)   WPF app, Data Lab, Script Pad, .deck
```

Studio references **platform NuGet** + **Presentation**; does not reference `DashSpec.Host`
web project.

Now: `DashSpec.Core`, `DashSpec.Connectors.*` and `DashSpec.Catalog.*` do not exist in `src/`
(connectors ship as plugins); `IReportSession` is declared in `DashSpec.Viz/Platform`, not in
`DashSpec.Abstractions`.

## Solo vs team value prop

| Persona | Sees | Platform affordance |
|---------|------|---------------------|
| Stakeholder (consumer) | **Web viewer** — open URL, filters, tables | None required |
| Engineer | Studio + git `.dashspec` | SSOT, diff, CI, agents |
| demo fleet | Agent + API + **same reports in browser** | Deploy once, many viewers later |

Text SSOT pays off when the **second editor** or **audit** appears; the viewer-first on-ramp
stays valid.

## Open questions

1. **Presentation package:** Blazor RCL only v1, or shared primitives + Studio-specific WPF
   chrome ([GUIDERS-ADR-0055](https://github.com/AI-Guiders/guiders-platform/blob/main/docs/adr/GUIDERS-ADR-0055-surface-wpf-guild-deck-authoring.md))?
2. **Headless API:** same process as Host or sidecar worker?
3. **Admin/control center:** stay on Host viewer deploy or move to separate ops surface?
4. **Public 1.0:** does platform/surface split block semver, or only package boundaries?
5. **Rename:** keep product name «DashSpec» for platform + «Host» for web viewer, or
   «DashSpec Viewer» externally?

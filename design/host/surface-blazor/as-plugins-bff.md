---
type: ADR
schema_version: 2
title: "Surfaces as plugins — viewer-agnostic platform + BFF"
description: >-
  The viewer is a surface plugin, not part of the platform identity: the platform owns
  parse/resolve, connectors, catalog, report session, query compile and payloads, while a surface
  (Blazor, BFF, desktop, partner) only hosts the session and ships transport and presentation.
status: accepted
implementation: >-
  With this decision only the document landed; the implementation is filed under
  `host/surface-blazor/separation-and-contract-testing`. In code: `IReportSession` and
  `IDashboardSession : IReportSession` are in `src/DashSpec.Viz/Platform`, hosted by
  `DashboardSessionService` (Blazor surface) and `HeadlessReportSession` (contract test
  `HeadlessReportSessionContractTests`); `IViewerPluginHost` is in `src/DashSpec.Abstractions/Viewer`;
  the surface registers itself through `ViewerSurfaceServiceCollectionExtensions`. Not
  implemented: `ISurfaceHost`, a `DashSpec.Surface.Bff` package and any BFF HTTP API,
  `Surface.Partner`; interactions are dispatched in-process through `IDashSpecActionHandler`
  (`DashSpecActionDispatcher`) — there is no HTTP interaction endpoint. Studio landed not as a
  desktop surface but as a host plugin page (`plugins/DashSpec.Plugin.Studio`,
  `plugins/studio/host-plugin`). Phases: S0 — document + package boundaries (in code — the layer
  tests `LayerDependencyTests`); S1 — session façade extracted from `DashSpec.Host` (in code);
  S2 — minimal BFF API (filters + refresh + one dashboard) and S3 — OpenAPI + auth parity,
  optional `Surface.Partner` sample — not in code.
language: en-US
tags: [dashspec, adr, surface-blazor]

dod:
  domain: host
  object: surface-blazor
  decision: as-plugins-bff

boundaries:
  why: >-
    `host/surface-blazor/platform-surfaces-viewer-split` names Platform vs Surfaces and lists Web
    Host, Studio, embed/headless as future consumers. In practice `DashSpec.Host` (Blazor Server)
    still reads as the product deploy. Product pressure: stakeholders need a browser viewer;
    engineers may need a desktop Studio; partners may ship their own UI (Angular, embedded
    analytics shell, vendor stacks comparable to agent-driven BI demos). From a platform
    perspective, who renders pixels is irrelevant: the contract is resolved report + session + data
    payloads, not Razor or SignalR. Connectors are already plugins (`data/connectors/as-plugins`);
    surfaces should follow the same microkernel rule
    (`plugins/plugin-kernel/families-and-microkernel-host`): platform owns semantics; deployables
    plug in.
  when: >-
    Applies to every consumer of the platform that renders or transmits a report: the Blazor
    viewer, a BFF for SPA and mobile shells, a desktop studio, a partner shell or embed. Not
    covered: implementing Angular or a partner UI in the dash-spec repo; replacing the Blazor Host
    as the default demo deploy in S0–S1; mandating a single UI framework for all products;
    exposing raw SQL or connector strings on a BFF (acquisition stays server-side).
  where:
    include:
      - src/DashSpec.Viz/Platform/IReportSession.cs
      - src/DashSpec.Viz/Platform/IDashboardSession.cs
      - src/DashSpec.Viz/Platform/HeadlessReportSession.cs
      - src/DashSpec.Abstractions/Viewer/IViewerPluginHost.cs
      - src/DashSpec.Surface.Blazor/Configuration/ViewerSurfaceServiceCollectionExtensions.cs
      - src/DashSpec.Surface.Blazor/Services/Rendering/CardRenderService.cs
      - tests/DashSpec.Platform.Session.Tests/HeadlessReportSessionContractTests.cs
    exclude: []

decision:
  what: >-
    Normative split: DashSpec Platform owns parse/resolve, connectors, catalog, report session,
    query compile, DataFlow execution (`data/dataflow/data-plane`), payload construction (until
    typed ports land), filter bind and access policy — not UI framework, routing chrome or partner
    branding. A surface plugin owns transport + presentation (HTTP BFF, Blazor circuit, WPF window,
    embed SDK) — not DSL grammar, SQL acquisition or ETL. The viewer is not part of platform
    identity: the Blazor Host is the reference surface for demo and dogfood, not a hard dependency.
    Surface is a plugin family alongside Connector and Viz (`ISurfaceHost`: session lifecycle + wire
    API); new surfaces do not fork parse/resolve or connectors — they host the same
    `IReportSession` (or successor) and call the same render pipeline as `CardRenderService`. A BFF
    surface exposes a stable HTTP (or gRPC) API over the in-process platform session. The BFF is
    thin: no `SqlConnection`, no duplicate `QueryCompiler`; DTOs are surface-facing — internal
    `Dictionary<string, object?>` rows are not the long-term wire format; OpenAPI (or equivalent)
    is the integration doc for third-party frontends, while `.dashspec` remains the git SSOT for
    report definition. A SPA surface ships its own viz as long as it consumes platform payload
    JSON. DataFlow stays below surfaces; Cockpit is optional — a BI BFF does not require it.
    Products deploy a surface + connectors + runtime TOML, not «fork Host».
  trade_off: ""

alternatives: []

invariants:
  - id: surfaces.viewer-not-platform-identity
    rule: >-
      The viewer is not part of platform identity: no surface is a hard dependency of the platform,
      and the Blazor Host is the reference surface.
    enforcement: manual
  - id: surfaces.surface-owns-transport-and-presentation-only
    rule: >-
      A surface owns transport + presentation only; DSL grammar, SQL acquisition and ETL stay in
      the platform.
    enforcement: manual
  - id: surfaces.no-fork-of-parse-or-connectors
    rule: >-
      New surfaces do not fork parse/resolve or connectors; they host the same report session and
      call the same render pipeline.
    enforcement: manual
  - id: surfaces.session-hostable-without-blazor
    rule: >-
      The report session is hostable without the Blazor surface: a headless session implements the
      same `IReportSession` contract.
    enforcement: test
  - id: surfaces.bff-is-thin
    rule: >-
      A BFF is thin — no `SqlConnection`, no duplicate `QueryCompiler` — and does not bypass the
      acquisition policy.
    enforcement: manual
  - id: surfaces.no-raw-sql-on-bff
    rule: >-
      Raw SQL and connector strings are never exposed on a BFF; acquisition stays server-side.
    enforcement: manual
  - id: surfaces.spec-remains-git-ssot
    rule: >-
      `.dashspec` remains the git SSOT for report definition; OpenAPI (or equivalent) is the
      integration doc for third-party frontends.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: host/surface-blazor/platform-surfaces-viewer-split
    kind: extends
  - target: plugins/plugin-kernel/families-and-microkernel-host
    kind: extends
  - target: host/host/solid-ports-viz-registry
    kind: complements
  - target: data/dataflow/data-plane
    kind: complements
  - target: data/dataflow/cockpit-separation
    kind: complements
  - target: quality/analyzers/data-acquisition-boundary
    kind: constrains
  - target: plugins/studio/host-plugin
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Viz/Platform/IReportSession.cs
        member: IReportSession
      role: subject
      invariants:
        - surfaces.no-fork-of-parse-or-connectors
        - surfaces.session-hostable-without-blazor
    - anchor:
        family: code
        file: src/DashSpec.Viz/Platform/HeadlessReportSession.cs
        member: HeadlessReportSession
      role: enforces
      invariants: [surfaces.session-hostable-without-blazor]
    - anchor:
        family: code
        file: tests/DashSpec.Platform.Session.Tests/HeadlessReportSessionContractTests.cs
        member: HeadlessReportSessionContractTests
      role: enforces
      invariants: [surfaces.session-hostable-without-blazor]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Rendering/CardRenderService.cs
        member: CardRenderService.RenderAsync
      role: subject
      invariants: [surfaces.no-fork-of-parse-or-connectors]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Viewer/IViewerPluginHost.cs
        member: IViewerPluginHost
      role: subject
      invariants: [surfaces.surface-owns-transport-and-presentation-only]
---

## Normative split

| Layer | Owns | Does **not** own |
|-------|------|------------------|
| **DashSpec Platform** | Parse/resolve, connectors, catalog, **report session**, query compile, DataFlow execution (`data/dataflow/data-plane`), payload construction (until typed ports land), filter bind, access policy | UI framework, routing chrome, partner branding |
| **Surface plugin** | Transport + presentation: HTTP BFF, Blazor circuit, WPF window, embed SDK | DSL grammar, SQL acquisition, ETL |

## Surface plugin family

Surface is a plugin family alongside Connector and Viz
(`plugins/plugin-kernel/families-and-microkernel-host`):

```text
DashSpec.Platform (Execution + Modeling + Abstractions)
        │
        ├── Connectors.*     IDataSourceConnector  (SQL, …)
        ├── Viz.*            IVizPlugin            (chart/table/matrix render)
        └── Surfaces.*       ISurfaceHost          (session lifecycle + wire API)
```

| Surface (examples) | Deploy shape | Consumer |
|--------------------|--------------|----------|
| **Surface.Blazor** | `DashSpec.Surface.Blazor` + `DashSpec.Host` deploy entry | Browser, SSR/circuit |
| **Surface.Bff** | ASP.NET (minimal API) or reverse-proxy + same session in-process | SPA (Angular, React, Vue), mobile shell |
| **Surface.Studio** | Desktop host (WPF/WebView2 per `host/surface-blazor/platform-surfaces-viewer-split`) | Authoring + preview |
| **Surface.Partner** | Partner-owned BFF calling platform packages | Vendor-style shells, partner portals, iframe embed |

Now: in code only `Surface.Blazor` exists; Studio is a host plugin page (`plugins/studio/host-plugin`),
not a desktop surface; `Surface.Bff` and `Surface.Partner` are not implemented.

## BFF contract (wire, not Blazor)

| Concern | Platform (in-proc) | BFF exposes (v1 direction) |
|---------|--------------------|----------------------------|
| Bootstrap | Load spec + runtime manifest | `GET /dashboards/{id}` — metadata, tabs, filter defs |
| Filter state | Session mutation | `PATCH /session/filters` |
| Refresh | Connector + builders | `POST /session/refresh` → card payloads |
| Card body | `ChartPayload` / `TablePayload` / `MatrixPayload` / scalar DTO | JSON schema documented; version field |
| Drill / interaction | Session + filter wire (`presentation/card-click/bounded-interactions`) | `POST /cards/{id}/interactions` |
| Auth / catalog | Host gates today | Same policy hooks; BFF does not bypass acquisition |

Blazor Host may **also** call the same abstractions internally (no requirement for Host to
HTTP-call itself in v1); extracting a shared **session façade** is incremental.

Internal `Dictionary<string, object?>` rows are **not** the long-term wire format — typed batches
come later (`data/types/dashflow-type-system`).

## Viz plugins vs surface plugins

| Plugin | Boundary |
|--------|----------|
| **Viz** (`host/host/solid-ports-viz-registry`) | Maps **payload DTO** → UI component (Blazor today) |
| **Surface** | Maps **HTTP/UI shell** → **session** + dispatches refresh |

A SPA surface ships **its own viz** (e.g. ECharts, vendor widgets) as long as it consumes
**platform payload JSON**. Optional: reuse viz semantics via documented payload schema, not via
Blazor RCL.

## Packaging target (names indicative)

```text
DashSpec.Abstractions          IReportSession, ISurfaceHost, wire DTOs (evolve)
DashSpec.Execution.*         session, bind, render pipeline (framework-agnostic)
DashSpec.Surface.Blazor      viewer RCL + session UI (Host references Surface + Presentation)
DashSpec.Surface.Bff         ASP.NET host template + OpenAPI (future package)
DashSpec.Connectors.*        unchanged
```

## Federation alignment

- **DataFlow** (`data/dataflow/cockpit-separation`) stays **below** surfaces: any viewer subscribes
  to the same executor/snapshots.
- **Cockpit** (IDE Health, attention) is **optional**; BI BFF does not require Cockpit.
- The external command platform's CommandPlane / consumption commands
  (`presentation/commands/filter-command-palette`) may be exposed on BFF as REST where slash/CCL
  is not available.

Host slimming (`host/host/shell-composed-view`, `quality/architecture-tests/build-guards`) applies
to the **Blazor surface only**, not to platform core. Second-surface parity tests from
`host/surface-blazor/platform-surfaces-viewer-split` extend to **BFF JSON** vs Blazor render.

## Open questions

1. **Session affinity:** Blazor circuit vs stateless BFF + server-side session store — one decision
   when S2 starts.
2. **Presentation RCL:** shared only for Blazor/Studio hybrid, or split DTO schema from any UI
   package?
3. **Semver:** is `Surface.Bff` API a separate versioned package from `DashSpec.Core`?

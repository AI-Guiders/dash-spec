---
type: ADR
schema_version: 2
title: "Host presentation layering"
description: >-
  The Host application is split into loading, rendering, session and presentation layers with a
  component-per-role Blazor UI, and Core payload builders are split by data family.
status: accepted
implementation: >-
  Implemented in DashSpec.Surface.Blazor (`Services/Rendering/`, `Services/Presentation/`,
  `Services/DashboardSessionService.cs`, `Components/`) and DashSpec.Host
  (`Services/Loading/DashboardSpecLoader.cs`). Names of the original that are absent from the tree:
  `CardVisualization` — card bodies are drawn by `CardInteriorSlotContent` with the component a viz
  plugin registers for `DashSpecPluginComponents.CardDiagram`; `DashboardHostOptions`.
  `CardRenderResult` lives in `src/DashSpec.Viz/CardRenderResult.cs`. Services are registered in the
  `Configuration/` extension methods of the Host and of the Blazor surface, not directly in
  `Program.cs`. The code-behind of the page shell grew with URL query sync — see "Changed by the
  code" below. No test covers the layering of services or the page shell; payload builders are
  covered by `ChartDataBuilderTests` and `DataFamilyBuilderTests`.
language: en-US
tags: [dashspec, adr, host]

dod:
  domain: host
  object: host
  decision: presentation-layering

boundaries:
  why: >-
    After the Core refactoring (`Parsing` / `Analysis` / `Resolution`) the Host remained a monolith:
    `Home.razor` was ~700 lines, and `DashboardSessionService` mixed load, query and render.
  when: >-
    Applies to the Host application's services and Blazor UI that turn a parsed spec into a
    rendered dashboard. A new viz kind is a payload builder in the execution runtime plus a renderer
    in the dashboard components.
  where:
    include:
      - src/DashSpec.Host/Services/Loading/**
      - src/DashSpec.Surface.Blazor/Services/**
      - src/DashSpec.Surface.Blazor/Components/Pages/Home.razor
      - src/DashSpec.Surface.Blazor/Components/Dashboard/**
      - src/DashSpec.Execution.Runtime/ChartDataBuilder.cs
      - src/DashSpec.Execution.Runtime/DataFamilyBuilders.cs
      - src/DashSpec.Viz/CardRenderResult.cs
    exclude: []

decision:
  what: >-
    Host services are layered by responsibility: Loading (`IDashboardSpecLoader` in
    `Services/Loading/` of DashSpec.Surface.Blazor, implemented by `DashboardSpecLoader` in
    `src/DashSpec.Host/Services/Loading/` — parse spec, resolve, field options), Rendering
    (`Services/Rendering/` — `CardRenderService`: connector query → payloads), Session
    (`Services/DashboardSessionService.cs` — runtime state, filter mutations, orchestration),
    Presentation (`Services/Presentation/` — UI helpers: layout, filter labels). The Blazor UI is
    one component per role: `DashboardToolbar` (upload spec), `DashboardSectionBar` (tabs),
    `DashboardFiltersSection` (toolbar filters), `DashboardCardView` (card + local filters); the card
    body is drawn by `CardInteriorSlotContent` with the component a viz plugin registers. The page
    shell is `Home.razor` + `Home.razor.cs` in DashSpec.Surface.Blazor, and `DashboardPageController`
    holds filter UI state and refresh orchestration (host/host/solid-ports-viz-registry). Core
    payloads: `ChartDataBuilder` is a facade over per-family builders (`ChartSeriesPayloadBuilder`,
    `CategoryChartPayloadBuilder`, `ScatterPayloadBuilder`, `HistogramPayloadBuilder`,
    `TablePayloadBuilder`, `MatrixPayloadBuilder`, `GanttPayloadBuilder`; shared
    `PayloadRowFormatters`), and `CardRenderService` picks the builder by data family through
    `DataFamilyBuilders` (`language/diagram/data-families-by-plugins`). `CardRenderResult` lives in
    DashSpec.Viz (`src/DashSpec.Viz/CardRenderResult.cs`); `DashboardHostOptions` is not in the tree.
  trade_off: >-
    A new viz kind is always two additions — a payload builder next to `ChartDataBuilder` and a
    renderer in the dashboard components — instead of one kind-specific component.

alternatives: []

invariants:
  - id: host-layering.services-by-layer
    rule: >-
      Host services are separated by layer — loading, rendering, session, presentation helpers —
      and the session service orchestrates without owning parsing or rendering.
    enforcement: manual
  - id: host-layering.payload-builders-by-family
    rule: >-
      `ChartDataBuilder` is a facade; payloads are built by family builders (series, category chart,
      scatter, histogram, table, matrix, gantt) with shared row formatters.
    enforcement: test
  - id: host-layering.thin-page-shell
    rule: >-
      `Home.razor` + code-behind stay a thin page shell: the code-behind only wires the page —
      initialisation, report / tab / page URL query sync with browser back/forward, detach; filter
      UI state and refresh orchestration live in `DashboardPageController`.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/document/tab-modules
    kind: complements
  - target: host/host/solid-ports-viz-registry
    kind: complements
  - target: language/diagram/data-families-by-plugins
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/Loading/DashboardSpecLoader.cs
        member: DashboardSpecLoader
      role: enforces
      invariants: [host-layering.services-by-layer]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Rendering/CardRenderService.cs
        member: CardRenderService
      role: enforces
      invariants: [host-layering.services-by-layer]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/DashboardSessionService.cs
        member: DashboardSessionService
      role: enforces
      invariants: [host-layering.services-by-layer]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
        member: DashboardPageController
      role: enforces
      invariants:
        - host-layering.services-by-layer
        - host-layering.thin-page-shell
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Pages/Home.razor
        member: Home
      role: enforces
      invariants: [host-layering.thin-page-shell]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartDataBuilder.cs
        member: ChartDataBuilder.BuildTable
      role: enforces
      invariants: [host-layering.payload-builders-by-family]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ChartDataBuilderTests.cs
        member: BuildHeatmap_pivots_rows_and_sorts_axes
      role: enforces
      invariants: [host-layering.payload-builders-by-family]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DataFamilyBuilderTests.cs
        member: Chart_is_declared_through_the_registry_and_carries_chart_and_presentation
      role: enforces
      invariants: [host-layering.payload-builders-by-family]
---

**Changed by the code (no separate decision).** Was: `Home.razor` + `Home.razor.cs` are a thin page
shell with ~20 lines of code-behind. Now: the code-behind
(`src/DashSpec.Surface.Blazor/Components/Pages/Home.razor.cs`) also syncs the report / tab / page URL
query and handles browser back/forward (`Home.OnInitializedAsync`, `Home.OnLocationChanged`,
`DashboardPageController.ApplyLocationQueryAsync`); it still holds no filter UI state or refresh
logic — those stay in `DashboardPageController`.

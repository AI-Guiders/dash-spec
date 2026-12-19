---
type: ADR
schema_version: 2
title: "Host presentation layering"
description: >-
  The Host application is split into loading, rendering, session and presentation layers with a
  component-per-role Blazor UI, and Core payload builders are split by data family.
status: accepted
implementation: >-
  Implemented; the Host application has since been split in two. Loading and bootstrap stay in
  DashSpec.Host (`Services/Loading/`); rendering, session, presentation helpers and all Razor
  components live in DashSpec.Surface.Blazor (`Services/Rendering/`, `Services/Presentation/`,
  `Components/`). Observed differences from the text: `CardVisualization` does not exist (card
  bodies are drawn through slot renderers, `LayoutSlotRendererRegistry`); `DashboardHostOptions` is
  not found in the tree; `Home.razor` is 146 lines of markup with a 59-line code-behind; services
  are registered in the `Configuration/` extension methods rather than directly in `Program.cs`.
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
      - src/DashSpec.Viz/CardRenderResult.cs
    exclude: []

decision:
  what: >-
    Host services are layered by responsibility: Loading (`Services/Loading/` — parse spec, resolve,
    field options), Rendering (`Services/Rendering/` — `CardRenderService`: connector query →
    payloads), Session (`Services/DashboardSessionService.cs` — runtime state, filter mutations,
    orchestration), Presentation (`Services/Presentation/` — UI helpers: layout, filter labels).
    The Blazor UI is one component per role: `DashboardToolbar` (upload spec), `DashboardTabBar`
    (tabs), `DashboardFiltersSection` (toolbar filters), `DashboardCardView` (card + local filters),
    `CardVisualization` (chart / table / scalar / heatmap body), `Home.razor` + `Home.razor.cs`
    (page shell, ~20 lines code-behind), `DashboardPageController` (filter UI state, refresh
    orchestration — host/host/solid-ports-viz-registry). Core payloads: `ChartDataBuilder` is a
    facade over per-family builders (`ChartSeriesPayloadBuilder`, `TablePayloadBuilder`,
    `MatrixPayloadBuilder`, `PayloadRowFormatters`). `CardRenderResult` and `DashboardHostOptions`
    live in `Services/Models/`.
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
      `ChartDataBuilder` is a facade; payloads are built by family builders (series, table, matrix)
      with shared row formatters.
    enforcement: test
  - id: host-layering.thin-page-shell
    rule: >-
      `Home.razor` + code-behind stay a thin page shell (~20 lines code-behind); filter UI state and
      refresh orchestration live in `DashboardPageController`.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/document/tab-modules
    kind: complements
  - target: host/host/solid-ports-viz-registry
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
---

---
type: ADR
schema_version: 2
title: "Host SOLID ports and viz plugin registry"
description: >-
  Host services are consumed through interfaces, page UI state moves to a page controller, and the
  renderer of a card is a viz plugin resolved by a registry and carried in the render result.
status: accepted
implementation: >-
  Implemented; locations and names have moved since. `IDashboardSpecLoader` (now extends
  `IReportSpecBootstrap`) is declared in `src/DashSpec.Surface.Blazor/Services/Loading/` and
  implemented by `DashboardSpecLoader` (`src/DashSpec.Host/Services/Loading/`); `ICardRenderer`
  and `IDashboardSession : IReportSession` in `src/DashSpec.Viz/Platform/`; `IVizPlugin` (`Id`,
  `Families`) in `src/DashSpec.Abstractions/Viz/`. Interfaces are registered by interface in the
  `Configuration/` extension methods of the Host and of the Blazor surface
  (`HostViewerServiceCollectionExtensions`, `BlazorViewerSessionServiceCollectionExtensions`), not
  in `Program.cs`. Not in code: `LoadedDashboard` (the load result is `ReportBootstrapResult`,
  `src/DashSpec.Execution.Runtime/Platform/`), `VizPluginIds`, the built-in ids `chartjs`,
  `css-grid`, `table-html`, `scalar-html`, the `CardVisualization` component and `[[viz.load]]`.
  Renderers are contributed by plugins on `VizDashSpecPluginBase` (`viz_radzen`, `viz_echarts`); the
  card component that dispatches by renderer id is `CardVizHost` (plugin `viz_host`,
  plugins/viz/DashSpec.Plugin.Viz.Builtins). `Home.razor.cs` is 72 lines (59 non-empty) of URL ↔ controller glue;
  it holds no filter state (see Changed by the code in the body). Not implemented: loading
  `[[viz.load]]` from TOML.
language: en-US
tags: [dashspec, adr, host]

dod:
  domain: host
  object: host
  decision: solid-ports-viz-registry

boundaries:
  why: >-
    After the layering (host/host/presentation-layering) Host services remained concrete classes;
    `Home.razor.cs` held ~340 lines of UI state; `CardVisualization` branched by `DataFamily`; the
    `render` field of the diagram preset was parsed but did not affect rendering.
  when: >-
    Applies to the Host application's service contracts, to the page controller and to the choice of
    renderer for a card. Loading `[[viz.load]]` from TOML is a later increment (like connector
    plugins).
  where:
    include:
      - src/DashSpec.Surface.Blazor/Services/Loading/IDashboardSpecLoader.cs
      - src/DashSpec.Viz/Platform/**
      - src/DashSpec.Abstractions/Viz/**
      - src/DashSpec.Composition/Plugins/VizPluginRegistry.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
      - src/DashSpec.Surface.Blazor/Components/Pages/Home.razor
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardCardView.razor
      - src/DashSpec.Host/Configuration/**
      - src/DashSpec.Surface.Blazor/Configuration/**
      - plugins/viz/DashSpec.Plugin.Viz.Builtins/Components/Hosting/CardVizHost.razor
    exclude: []

decision:
  what: >-
    Dependency inversion (Host ports): `IDashboardSpecLoader` (`DashboardSpecLoader`), `ICardRenderer`
    (`CardRenderService`), `IDashboardSession` (`DashboardSessionService`); the load result is
    `ReportBootstrapResult` (`src/DashSpec.Execution.Runtime/Platform/`); registration is by
    interface in the `Configuration/` extension methods of the Host and of the Blazor surface. Page
    controller (SRP): `DashboardPageController`
    (`src/DashSpec.Surface.Blazor/Services/Presentation/`) owns filter UI state, debounce, tab
    placement and card refresh. Viz plugins: `IVizPlugin` (`Id`, `Families`) in `DashSpec.Abstractions`;
    `VizPluginRegistry.Resolve(family)` maps a data family to the renderer that declared it
    (`presentation/render-stack/renderer-resolution`); renderers ship in-process as plugins, without
    DLL; `CardRenderResult.RenderPluginId` is passed to `CardVizHost`, which mounts the renderer's
    component by that id. `Home.razor` + `Home.razor.cs` are a thin shell whose code-behind only
    syncs the page URL with the controller. `CardRenderSkeletonFactory` removes the duplicated
    loading/error placeholders.
  trade_off: >-
    Each Host capability is reached through an interface, so a new rendering backend is a plugin type
    plus a DI registration rather than one component; in return integration tests can mock
    `IDashboardSession` / `ICardRenderer`.

alternatives: []

invariants:
  - id: host-ports.services-behind-interfaces
    rule: >-
      Host services are consumed through interfaces (`IDashboardSpecLoader`, `ICardRenderer`,
      `IDashboardSession`) and registered by interface.
    enforcement: manual
  - id: host-ports.page-state-in-controller
    rule: >-
      Filter UI state, debounce, tab placement and card refresh live in `DashboardPageController`;
      `Home.razor` + code-behind stay a thin shell: the code-behind only syncs the page URL with the
      controller and holds no filter UI state or refresh logic.
    enforcement: manual
  - id: host-ports.renderer-by-plugin-id
    rule: >-
      The renderer of a card is chosen by the plugin id carried in `CardRenderResult.RenderPluginId`;
      the card diagram host (`CardVizHost`) dispatches on it.
    enforcement: manual
  - id: host-ports.new-backend-is-viz-plugin
    rule: >-
      A new rendering backend implements `IVizPlugin` and registers in DI; built-ins are
      in-process, without DLL.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: plugins/viz/render-plugins
    kind: extends
  - target: presentation/render-stack/renderer-resolution
    kind: constrains
  - target: host/host/presentation-layering
    kind: extends

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Loading/IDashboardSpecLoader.cs
        member: IDashboardSpecLoader
      role: enforces
      invariants: [host-ports.services-behind-interfaces]
    - anchor:
        family: code
        file: src/DashSpec.Viz/Platform/ICardRenderer.cs
        member: ICardRenderer
      role: enforces
      invariants: [host-ports.services-behind-interfaces]
    - anchor:
        family: code
        file: src/DashSpec.Viz/Platform/IDashboardSession.cs
        member: IDashboardSession
      role: enforces
      invariants: [host-ports.services-behind-interfaces]
    - anchor:
        family: code
        file: src/DashSpec.Host/Configuration/HostViewerServiceCollectionExtensions.cs
        member: HostViewerServiceCollectionExtensions
      role: enforces
      invariants: [host-ports.services-behind-interfaces]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Configuration/BlazorViewerSessionServiceCollectionExtensions.cs
        member: BlazorViewerSessionServiceCollectionExtensions
      role: enforces
      invariants: [host-ports.services-behind-interfaces]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
        member: DashboardPageController
      role: enforces
      invariants:
        - host-ports.page-state-in-controller
        - host-ports.renderer-by-plugin-id
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Pages/Home.razor
        member: Home
      role: subject
      invariants: [host-ports.page-state-in-controller]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Viz/IVizPlugin.cs
        member: IVizPlugin
      role: enforces
      invariants:
        - host-ports.new-backend-is-viz-plugin
        - host-ports.renderer-by-plugin-id
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/VizPluginRegistry.cs
        member: VizPluginRegistry.Resolve
      role: enforces
      invariants: [host-ports.renderer-by-plugin-id]
    - anchor:
        family: code
        file: src/DashSpec.Viz/CardRenderResult.cs
        member: CardRenderResult.RenderPluginId
      role: enforces
      invariants: [host-ports.renderer-by-plugin-id]
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.Builtins/Components/Hosting/CardVizHost.razor
        member: CardVizHost
      role: enforces
      invariants: [host-ports.renderer-by-plugin-id]
---

**Changed by the code (no separate decision).** Was: `Home.razor` + `Home.razor.cs` are a thin page
shell with ~20 lines of code-behind. Now: the code-behind
(`src/DashSpec.Surface.Blazor/Components/Pages/Home.razor.cs`, 72 lines) also syncs the report / tab /
page URL query and handles browser back/forward (`Home.OnInitializedAsync`, `Home.OnLocationChanged`,
`DashboardPageController.ApplyLocationQueryAsync`); it still holds no filter UI state or refresh logic
— those stay in `DashboardPageController`. The same change is recorded in
`host/host/presentation-layering`.

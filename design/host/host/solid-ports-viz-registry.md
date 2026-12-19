---
type: ADR
schema_version: 2
title: "Host SOLID ports and viz plugin registry"
description: >-
  Host services are consumed through interfaces, page UI state moves to a page controller, and the
  renderer of a card is a viz plugin resolved by a registry and carried in the render result.
status: accepted
implementation: >-
  Implemented; locations have moved since. `IDashboardSpecLoader` is declared in
  `src/DashSpec.Surface.Blazor/Services/Loading/`, `ICardRenderer` and `IDashboardSession` in
  `src/DashSpec.Viz/Platform/`, `IVizPlugin` in `src/DashSpec.Abstractions/Viz/`; interfaces are
  registered in the `Configuration/` extension methods of the Host and of the Blazor surface, not
  directly in `Program.cs`. Observed differences from the text: `LoadedDashboard` and `VizPluginIds`
  are not found in the tree; `IDashboardSpecLoader` now extends the report bootstrap interface; the
  built-in ids `chartjs`, `css-grid`, `table-html`, `scalar-html` are not found (renderers are
  contributed as plugins on `VizDashSpecPluginBase`); `CardVisualization` with its `switch` by
  plugin id is gone — `DashboardCardView` reads `CardRenderResult.RenderPluginId`; `[[viz.load]]`
  from TOML is not found.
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
    exclude: []

decision:
  what: >-
    Dependency inversion (Host ports): `IDashboardSpecLoader` (`DashboardSpecLoader`), `ICardRenderer`
    (`CardRenderService`), `IDashboardSession` (`DashboardSessionService`); `LoadedDashboard` moved
    to `Services/Models/`; registration in `Program.cs` is by interface. Page controller (SRP):
    `DashboardPageController` (`Services/Presentation/`) owns filter UI state, debounce, tab
    placement and card refresh; `Home.razor` + `Home.razor.cs` are a thin shell (~20 lines
    code-behind). Viz plugins: `IVizPlugin` + `VizPluginIds` in `DashSpec.Abstractions`;
    `VizPluginRegistry` resolves `render` from the preset or falls back by `DataFamily`; built-ins
    `chartjs`, `css-grid`, `table-html`, `scalar-html` are in-process, without DLL;
    `CardRenderResult.RenderPluginId` is passed to `CardVisualization`, which `switch`es by plugin
    id. `CardRenderSkeletonFactory` removes the duplicated loading/error placeholders.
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
      `Home.razor` + code-behind stay a thin shell (~20 lines code-behind).
    enforcement: manual
  - id: host-ports.renderer-by-plugin-id
    rule: >-
      The renderer of a card is chosen by the plugin id carried in `CardRenderResult.RenderPluginId`;
      the card visualization dispatches on it.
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
---

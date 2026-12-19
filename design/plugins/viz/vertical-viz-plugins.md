---
type: ADR
schema_version: 2
title: "Vertical viz render plugins"
description: >-
  Built-in diagram renderers ship as vertical viz plugins under `plugins/viz/` with the
  host↔plugin contract in `DashSpec.Viz`; the web host keeps only the slot host component, and
  execution stays unchanged.
status: accepted
implementation: >-
  On record at conversion the slot component named in the decision, `CardVisualization`, no
  longer exists: the diagram host inside a card slot is `CardVizHost`, registered by
  `VizHostDashSpecPlugin` (`viz_host`) from `plugins/viz/DashSpec.Plugin.Viz.Builtins`. Render
  plugins present: `viz_echarts` (renderer `echarts`) and `viz_radzen` (renderer `radzen`); the
  render ids `viz_matrix_canvas` and `viz_chartjs` from the decision are not found. E2E captures
  `pageerror` and `console.error` (`BrowserConsoleCapture`); capture of failed script loads was
  not checked.
language: en-US
tags: [dashspec, adr, plugins]

dod:
  domain: plugins
  object: viz
  decision: vertical-viz-plugins

boundaries:
  why: >-
    Built-in diagram renderers (Chart.js, matrix-canvas, table, …) lived inside `DashSpec.Host`:
    Razor components, static JS/CSS and matrix toolbar toggles in `DashboardCardView`. That
    broke the microkernel model from `plugins/plugin-kernel/families-and-microkernel-host` and
    made heatmap fixes fragile (the host "knew" matrix UX).
  when: >-
    Applies to the presentation of diagrams: render plugins, their components and static
    assets. Not changed by this decision: execution — payloads are still built in
    `DashSpec.Execution.Runtime`; only presentation moves to plugins. Deferred: optional
    `[[viz.load]]` DLL staging for product-only renderers (the same pattern as extension
    plugins).
  where:
    include:
      - src/DashSpec.Viz/**
      - src/DashSpec.Abstractions/Viz/IVizPlugin.cs
      - src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
      - src/DashSpec.Abstractions/Plugins/VizDashSpecPluginBase.cs
      - plugins/viz/**
      - build/ValidateJavaScriptSyntax.targets
      - tests/DashSpec.Host.E2E/**
    exclude: []

decision:
  what: >-
    `DashSpec.Viz` — the host↔plugin contract: `CardRenderResult`, `CardVizRenderContext`,
    `CardActionRequest`, DOM id helpers, the chart height helper, `IOnClickInteractionService`.
    `plugins/viz/DashSpec.Plugin.Viz.Builtins` — a Razor class library with one
    `IDashSpecPlugin` per `render` id (`viz_matrix_canvas`, `viz_chartjs`, …); each plugin
    registers an `IVizPlugin` backend (data-family fallback), a `VizRendererDescriptor`, the
    card viz `IComponent` via `RegisterCardVizComponent` and an optional card toolbar via
    `RegisterVizCardToolbar` (viz display toggles — `presentation/viz-axis/axis-presentation`).
    Host: the card viz slot is rendered through `DynamicComponent` and registries built from
    the contributor registry after plugin load; the card chrome toolbar dispatches viz-owned
    toolbar components; static assets are served from `_content/DashSpec.Plugin.Viz.Builtins/`.
    Execution is unchanged. A new renderer is a vertical slice under `plugins/viz/` (or a
    product DLL later) with registered contributors — no host `switch`. Matrix UX (values /
    X labels) ships with the matrix render plugins, not with the host card view.
  trade_off: >-
    A renderer is a separate plugin with its own contributor registrations and assets instead
    of a branch in host code; the host keeps only the slot host component.

alternatives: []

invariants:
  - id: viz-renderers.contract-in-dashspec-viz
    rule: >-
      The host↔plugin contract types (`CardRenderResult`, `CardVizRenderContext`,
      `CardActionRequest`, `IOnClickInteractionService`, helpers) live in `DashSpec.Viz`.
    enforcement: manual
  - id: viz-renderers.one-plugin-per-render-id
    rule: >-
      There is one `IDashSpecPlugin` per `render` id; it registers the `IVizPlugin` backend, the
      `VizRendererDescriptor`, the card viz component and an optional card toolbar.
    enforcement: manual
  - id: viz-renderers.no-host-switch
    rule: >-
      A new renderer is a vertical slice under `plugins/viz/` with registered contributors; the
      host has no per-renderer `switch`.
    enforcement: manual
  - id: viz-renderers.matrix-ux-ships-with-render-plugin
    rule: >-
      Matrix UX (values / X labels) ships with the matrix render plugins, not with the host
      card view.
    enforcement: manual
  - id: viz-renderers.execution-unchanged
    rule: >-
      Payloads are still built in `DashSpec.Execution.Runtime`; only presentation lives in the
      plugins.
    enforcement: manual
  - id: viz-renderers.javascript-syntax-checked-at-build
    rule: >-
      `node --check` runs on `wwwroot/js/*.js` at build.
    enforcement: linter
  - id: viz-renderers.e2e-fails-on-console-errors
    rule: >-
      Playwright E2E (`tests/DashSpec.Host.E2E`) fails on `console.error`, `pageerror` and
      failed script loads.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: plugins/viz/render-plugins
    kind: complements
  - target: host/host/solid-ports-viz-registry
    kind: complements
  - target: plugins/plugin-kernel/families-and-microkernel-host
    kind: complements
  - target: presentation/viz-axis/axis-presentation
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Viz/CardRenderResult.cs
        member: CardRenderResult
      role: subject
      invariants: [viz-renderers.contract-in-dashspec-viz]
    - anchor:
        family: code
        file: src/DashSpec.Viz/CardVizRenderContext.cs
        member: CardVizRenderContext
      role: subject
      invariants: [viz-renderers.contract-in-dashspec-viz]
    - anchor:
        family: code
        file: src/DashSpec.Viz/CardActionRequest.cs
        member: CardActionRequest
      role: subject
      invariants: [viz-renderers.contract-in-dashspec-viz]
    - anchor:
        family: code
        file: src/DashSpec.Viz/IOnClickInteractionService.cs
        member: IOnClickInteractionService
      role: subject
      invariants: [viz-renderers.contract-in-dashspec-viz]
    - anchor:
        family: code
        file: src/DashSpec.Viz/ChartHeightStyle.cs
        member: ChartHeightStyle
      role: subject
      invariants: [viz-renderers.contract-in-dashspec-viz]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Viz/IVizPlugin.cs
        member: IVizPlugin
      role: subject
      invariants: [viz-renderers.one-plugin-per-render-id]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
        member: IDashSpecContributorRegistry.RegisterCardVizComponent
      role: enforces
      invariants: [viz-renderers.one-plugin-per-render-id]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
        member: IDashSpecContributorRegistry.RegisterVizCardToolbar
      role: enforces
      invariants: [viz-renderers.one-plugin-per-render-id]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
        member: VizRendererDescriptor
      role: subject
      invariants: [viz-renderers.one-plugin-per-render-id]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/VizDashSpecPluginBase.cs
        member: VizDashSpecPluginBase
      role: enforces
      invariants: [viz-renderers.one-plugin-per-render-id]
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.Builtins/Plugins/VizHostDashSpecPlugin.cs
        member: VizHostDashSpecPlugin
      role: subject
      invariants: [viz-renderers.no-host-switch]
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.ECharts/Plugins/EChartsVizDashSpecPlugin.cs
        member: EChartsVizDashSpecPlugin
      role: subject
      invariants: [viz-renderers.one-plugin-per-render-id]
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.Radzen/Plugins/RadzenVizDashSpecPlugin.cs
        member: RadzenVizDashSpecPlugin
      role: subject
      invariants: [viz-renderers.one-plugin-per-render-id]
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.Builtins/VizBuiltinsHead.razor
        member: VizBuiltinsHead
      role: enforces
      invariants: [viz-renderers.no-host-switch]
    - anchor:
        family: code
        file: tests/DashSpec.Host.E2E/Playwright/BrowserConsoleCapture.cs
        member: BrowserConsoleCapture
      role: enforces
      invariants: [viz-renderers.e2e-fails-on-console-errors]
---

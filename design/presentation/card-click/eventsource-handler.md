---
type: ADR
schema_version: 2
title: "EventSource + Handler — the interaction subsystem"
description: >-
  Interactions get one subsystem: plugins declare the event sources their renderers can emit,
  specs declare handlers for them, and one channel, one dispatch and one effect executor replace
  the logic smeared across six places.
status: accepted
implementation: >-
  Current state: only the seed is in the code. Present: the click-source registry
  (`IDashSpecContributorRegistry.AddClickSource`, `ClickSourceContributorDescriptor`,
  `MatrixClickSources`, `TableClickSources`, the parse-time `KnownClickSources` fed from the
  registry by `DashSpecParseOptionsProvider`), the per-source `ClickHandlers` on the card, and
  the dispatch that tries the source-specific handler first and the generic fallback second
  (`DashboardPageController.ResolveClickEffects`). The registry is fed by the renderer plugins:
  each lists the sources its component emits in `VizDashSpecPluginBase.ClickSources` (ECharts:
  `cell`, `category item`; Radzen: `row`) and the base registers them through `AddClickSource`
  (`ClickSourceDeclarationsTests`), so the parser rejects an unknown source. Not in the code: an
  `EventSource` descriptor, the `OnSurfaceEvent` channel, a context schema per source and an
  interaction subsystem service — the per-kind render callbacks (`OnHeatmapCellSelected`,
  `OnHeatmapCategoryItemSelected`) are wired in `CardInteriorSlotContent.razor`,
  `HeatmapCellContext` with its fixed `x|y|value` words is still the only click context, the
  cell overlay is applied in `CardRenderService`, and the effects are executed in
  `DashboardPageController.ApplyCardClickNavigationAsync` (no single effect executor). The
  handler model is covered by SourcedClickParseTests; no test found for the dispatch order.
language: en-US
tags: [dashspec, adr, card-click]

dod:
  domain: presentation
  object: card-click
  decision: eventsource-handler

boundaries:
  why: >-
    Making clicks source-explicit (presentation/card-click/sourced-clicks) exposed the smell: the
    interaction logic is smeared across six places — the page controller's dispatch, the resolver,
    a separate overlay state, the renderer's overlay gating, the refresh coordinator's two paths
    and the refresh planner. Every new interaction feature pays in all of them, and
    `HeatmapCellContext` with its fixed `x|y|value` bind words is a cell shape hardcoded into the
    platform.
  when: >-
    Applies to the interaction subsystem behind the click family (matrix `cell`, `category item`;
    chart `category`) — one real event kind — and to the kinds that will come (hover, selection,
    tick), each with its own context shape. Not events, by a different axis: `invoke` / action
    handlers are commands; phrase templates are sugar over `invoke`; `when` blocks are visibility
    state. Field binding from the source's declared context fields waits for the second event
    kind.
  where:
    include:
      - src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
      - src/DashSpec.Abstractions/Plugins/VizDashSpecPluginBase.cs
      - src/DashSpec.Abstractions/Viz/MatrixClickSources.cs
      - src/DashSpec.Abstractions/Viz/TableClickSources.cs
      - plugins/viz/DashSpec.Plugin.Viz.ECharts/Plugins/EChartsVizDashSpecPlugin.cs
      - plugins/viz/DashSpec.Plugin.Viz.Radzen/Plugins/RadzenVizDashSpecPlugin.cs
      - src/DashSpec.Modeling.Parse/Card/CardTypes.fs
      - src/DashSpec.Execution.Runtime/CardCellDrillOverlay.cs
      - src/DashSpec.Composition/Plugins/DashSpecParseOptionsProvider.cs
      - src/DashSpec.Execution.Runtime/HeatmapCellContext.cs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/CardInteriorSlotContent.razor
      - src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
      - src/DashSpec.Surface.Blazor/Services/Rendering/CardRenderService.cs
      - src/DashSpec.Viz/CardVizRenderContext.cs
      - tests/DashSpec.Architecture.Tests/ClickSourceDeclarationsTests.cs
      - tests/DashSpec.Modeling.Parse.Tests/SourcedClickParseTests.fs
    exclude: []

decision:
  what: >-
    An EventSource is plugin-declared, because the renderer knows what it can emit: an id in
    plugin-local vocabulary (like filter widget ids) plus a context schema of the fields its
    events carry — the platform does not know what a heatmap's axes are. A Handler is
    spec-declared through the model of the sourced-clicks decision, with `ClickHandlers`
    generalizing to event handlers: `on <source-id> { effects }`, effects staying platform
    vocabulary (`set` / `drill table` / `goto` / `focus` / `invoke` / `show`). One interaction
    subsystem in Core owns the runtime source of truth: dispatch (event → source-specific
    handler → generic fallback), the event channel (`OnSurfaceEvent(source, context)` replaces
    per-kind render callbacks), the effect executor, the refresh decision (interior slots vs full
    card), and the render integration (the renderer asks the subsystem for the effective filters
    of a slot and does not know about overlays). An EventSource is an entity of the registry — a
    descriptor (`PluginId`, `SourceId`, `ContextSchema`) registered by the plugin — not a spec-file
    module: events are properties of the renderer, which has one author, the plugin. The sourced-
    clicks registry is the seed; the rename rides the refactor, which is behaviour-neutral and
    gated by the test suite. `set <filter> from x|y|value` binds from the source's declared
    context fields; the fixed vocabulary stays until a real source needs its own fields.
  trade_off: ""

alternatives:
  - id: module-events-spec-kind
    option: A `module events` spec kind.
    why: >-
      Zero new information: events are properties of the renderer with one author — the plugin —
      so they live in the registry, like widgets, diagram kinds, action handlers and phrase
      templates.
  - id: typed-context-payloads-before-a-source-needs-them
    option: Typed context payloads before a source needs its own fields.
    why: >-
      Waits for a table `row_click` with row fields; the form earns its shape from real instances.
  - id: event-bus
    option: An event bus.
    why: >-
      No consumers.
  - id: multiple-handlers-per-event
    option: Multiple handlers per event.
    why: >-
      One specific handler plus the generic fallback is the proven shape.

invariants:
  - id: event-source.declared-by-renderer-plugin
    rule: >-
      An EventSource is declared by the plugin whose renderer can emit it — an id in plugin-local
      vocabulary plus a context schema — and registered in the registry, not declared in a spec
      module.
    enforcement: manual
  - id: event-source.handler-declared-in-spec
    rule: >-
      A handler is declared in the spec for its source, and effects stay platform vocabulary
      (`set` / `drill table` / `goto` / `focus` / `invoke` / `show`).
    enforcement: test
  - id: event-source.one-channel-one-dispatch
    rule: >-
      One event channel (`OnSurfaceEvent(source, context)`) replaces per-kind render callbacks;
      dispatch goes to the source-specific handler first and to the generic fallback second.
    enforcement: manual
  - id: event-source.renderer-asks-subsystem-for-filters
    rule: >-
      The renderer asks the subsystem for the effective filters of a slot; the renderer does not
      know about overlays.
    enforcement: manual
  - id: event-source.one-specific-handler-plus-fallback
    rule: >-
      There is one specific handler plus the generic fallback per event, and no event bus.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/card-click/sourced-clicks
    kind: extends
  - target: language/construct/multi-form-constructs
    kind: complements
  - target: plugins/plugin-kernel/families-and-microkernel-host
    kind: complements
  - target: host/host/card-refresh-scopes
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
        member: IDashSpecContributorRegistry.AddClickSource
      role: enforces
      invariants: [event-source.declared-by-renderer-plugin]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Viz/MatrixClickSources.cs
        member: MatrixClickSources
      role: enforces
      invariants: [event-source.declared-by-renderer-plugin]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/VizDashSpecPluginBase.cs
        member: VizDashSpecPluginBase.ClickSources
      role: enforces
      invariants: [event-source.declared-by-renderer-plugin]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/ClickSourceDeclarationsTests.cs
        member: ClickSourceDeclarationsTests.Each_renderer_plugin_declares_the_click_sources_its_component_emits
      role: enforces
      invariants: [event-source.declared-by-renderer-plugin]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardTypes.fs
        member: CardClickHandler
      role: subject
      invariants: [event-source.handler-declared-in-spec]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
        member: DashboardPageController.ResolveClickEffects
      role: enforces
      invariants: [event-source.one-channel-one-dispatch]
    - anchor:
        family: code
        file: src/DashSpec.Viz/CardVizRenderContext.cs
        member: CardVizRenderContext
      role: exception
      invariants: [event-source.one-channel-one-dispatch]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/SourcedClickParseTests.fs
        member: SourcedClickParseTests
      role: enforces
      invariants: [event-source.handler-declared-in-spec]
---

## The model

- **EventSource** — plugin-declared (the renderer knows what it can emit): an id (plugin-local
  vocabulary, like filter widget ids) + a context schema (the fields its events carry). The
  platform does not know what a heatmap's axes are.
- **Handler** — spec-declared, via the model of
  [presentation/card-click/sourced-clicks](sourced-clicks.md) (`ClickHandlers` generalizes to
  event handlers): `on <source-id> { effects }`. Effects stay platform vocabulary (`set` /
  `drill table` / `goto` / `focus` / `invoke` / `show`).
- **The interaction subsystem** (core, one service) owns the runtime source of truth:
  - dispatch: event(source, context) → source-specific handler → generic fallback;
  - the event channel: `OnSurfaceEvent(source, context)` replaces per-kind render callbacks;
  - the effect executor: set (session / card-local), drill (the overlay + slot targeting),
    goto / focus (navigation), invoke (plugin actions), show (selection display);
  - the refresh decision (interior slots vs full card,
    [host/host/card-refresh-scopes](../../host/host/card-refresh-scopes.md));
  - the render integration: the renderer asks the subsystem for the effective filters of a slot —
    the renderer does not know about overlays.

## Field binding generalization (waits for the second event kind)

`set <filter> from x|y|value` binds from the **source's declared context fields** (`from
y_label`). The fixed `x|y|value` vocabulary stays until a real source needs its own fields (a
table `row_click` with row fields) — the family rule: the form earns its shape from real
instances.

## Migration order

The sourced-clicks feature lands first (green baseline), then the subsystem refactor under this
decision — behavioural-neutral, gated by the test suite.

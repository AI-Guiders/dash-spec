---
type: ADR
schema_version: 2
title: "Vertical filter widget plugins"
description: >-
  Filter widget UI ships as a vertical plugin: the host renders widgets only through a registry
  slot, while filter grammar, SQL and state stay in Core.
status: accepted
implementation: >-
  Implemented. Current homes: FilterWidgetHost is a component of the plugin
  (plugins/filter/DashSpec.Plugin.Filter.Builtins/Components/FilterWidgetHost.razor, registered as
  the FilterWidget plugin component and rendered by DashSpec.Surface.Blazor); FilterWidgetRegistry
  lives in src/DashSpec.Composition/Plugins; FilterLargeListOptions is
  src/DashSpec.Presentation/Filters/FilterLargeListOptions.cs (namespace
  DashSpec.Presentation.Filters). The plugin registers combobox, select, chips, day, range and top
  under `filter_widgets_builtin` (FilterWidgetsBuiltinPlugin.RegisterContributors); the gate is
  LayerDependencyTests.Filters_must_not_reference_Host. Not implemented: product-specific widgets in
  external DLLs. Card filter boards exist without `.dashlayout`: the `filters` block with `layout`
  on a card, or a layout module with scope card (module layout <id>).
language: en-US
tags: [dashspec, adr, filter]

dod:
  domain: presentation
  object: filter
  decision: widget-plugins

boundaries:
  why: >-
    The `widget = …` grammar, SQL and bind stayed in Core, but the built-in widget UI lived in
    DashSpec.Host behind `IFilterWidgetRenderer` pointing at host Razor types — unlike viz, which
    already rendered through plugins. Toolbar and card placement were covered by `.dashlayout`
    with `scope toolbar|tab|card`; the gap was ownership of widget presentation.
  when: >-
    Applies to the UI of filter widgets. The decision does not change execution: filter state and
    queries stay in Core/Execution, and viz still receives the filtered `CardRenderResult` rather
    than live toolbar state (unless a future narrow snapshot is added). Plugins do not compile SQL.
  where:
    include:
      - src/DashSpec.Filters/**
      - plugins/filter/DashSpec.Plugin.Filter.Builtins/**
      - src/DashSpec.Composition/Plugins/FilterWidgetRegistry.cs
      - tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
    exclude:
      - src/DashSpec.Execution.Compilation/**

decision:
  what: >-
    A filter widget is a plugin component. `DashSpec.Filters` holds the contract
    `FilterWidgetRenderContext` (host → plugin): filter definition, labels, options, selected
    values, date maps and callbacks. The built-in RCL `DashSpec.Plugin.Filter.Builtins` registers
    each widget — combobox, select, chips, day, range, top — under `filter_widgets_builtin` with
    `RegisterFilterWidgetComponent(widgetId, typeof(...))`; `FilterWidgetRegistry` resolves widget
    id → component type, and `FilterWidgetHost` is a thin `DynamicComponent` slot, like
    `CardVizHost` (plugins/viz/DashSpec.Plugin.Viz.Builtins). The card-head grid shell (weighted
    row, slots) remains with the host;
    filter chrome — widgets, manual Apply, `card-filter-chrome.css`, `CardManualApplyButton` —
    ships with the plugin.
  trade_off: >-
    A new widget is a component under `plugins/filter/` plus a registration in the plugin's
    `RegisterContributors`, not a Razor file in Host; `FilterLargeListOptions` left Host for the
    shared presentation helper.

alternatives: []

invariants:
  - id: filter-widgets.plugin-owned-ui
    rule: >-
      Filter widget components and filter chrome live in the filter plugin; the host renders a
      widget only through the registry slot.
    enforcement: manual
  - id: filter-widgets.context-independent-of-host
    rule: >-
      The `DashSpec.Filters` assembly that carries `FilterWidgetRenderContext` does not reference
      Host.
    enforcement: test
  - id: filter-widgets.no-sql-in-plugins
    rule: >-
      Plugins receive a ready `FilterWidgetRenderContext` and do not compile SQL.
    enforcement: manual
  - id: filter-widgets.execution-unchanged
    rule: >-
      Filter state and queries stay in Core/Execution; viz receives the filtered
      `CardRenderResult`, not live toolbar state.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/filter/widget-contributor-family
    kind: complements
  - target: plugins/viz/vertical-viz-plugins
    kind: complements
  - target: presentation/layout/toolbar-ref-and-layout-board
    kind: complements
  - target: presentation/filter/click-set-target-scope
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Filters/FilterWidgetRenderContext.cs
        member: FilterWidgetRenderContext
      role: enforces
      invariants:
        - filter-widgets.context-independent-of-host
        - filter-widgets.no-sql-in-plugins
    - anchor:
        family: code
        file: plugins/filter/DashSpec.Plugin.Filter.Builtins/Plugins/FilterWidgetsBuiltinPlugin.cs
        member: FilterWidgetsBuiltinPlugin.RegisterContributors
      role: enforces
      invariants: [filter-widgets.plugin-owned-ui]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/FilterWidgetRegistry.cs
        member: FilterWidgetRegistry.ResolveComponentType
      role: enforces
      invariants: [filter-widgets.plugin-owned-ui]
    - anchor:
        family: code
        file: plugins/filter/DashSpec.Plugin.Filter.Builtins/Components/FilterWidgetHost.razor
        member: FilterWidgetHost
      role: subject
      invariants: [filter-widgets.plugin-owned-ui]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
        member: LayerDependencyTests.Filters_must_not_reference_Host
      role: enforces
      invariants: [filter-widgets.context-independent-of-host]
---

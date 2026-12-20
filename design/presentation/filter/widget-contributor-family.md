---
type: ADR
schema_version: 2
title: "Filter widgets are a plugin contributor family"
description: >-
  The id of a filter widget comes from an Abstractions descriptor and its UI from the host
  renderer; the filter grammar and the SQL, bind and compile of a filter stay in Core.
status: accepted
implementation: >-
  Verified against the code. Present: FilterWidgetContributorDescriptor (Abstractions), the
  descriptor table of DashSpecContributorRegistry (FilterWidgets), FilterWidgetRegistry in
  DashSpec.Composition (an IFilterWidgetComponentResolver); the six widgets are registered by
  FilterWidgetsBuiltinPlugin.RegisterContributors (combobox, select, chips, day, range, top).
  IFilterWidgetRenderer does not exist; the widget UI is the plugin
  plugins/filter/DashSpec.Plugin.Filter.Builtins. An unknown `widget` word is a parse error
  (FilterParser.validateSemantics), not a lint warning; no test covers it. The kind fallback of the
  registry (ResolveFallbackComponent: date -> range, top -> top, single field -> select, field ->
  combobox) has no test either.
language: en-US
tags: [dashspec, adr, presentation, filter, filter-widget]

dod:
  domain: presentation
  object: filter
  decision: widget-contributor-family

boundaries:
  why: >-
    `widget = …` of a filter was parsed in Core while the UI lived in Host components. Need:
    pluggable filter widgets — without moving filter semantics or SQL compile to plugins.
  when: >-
    Applies to the UI of filter widgets. Filter grammar, SQL, bind and compile are not moved to
    plugins.
  where:
    include:
      - src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
      - src/DashSpec.Composition/Plugins/FilterWidgetRegistry.cs
    exclude: []

decision:
  what: >-
    Filter widget family: the widget id registry is the Abstractions descriptor
    FilterWidgetContributorDescriptor plus FilterWidgetRegistry (DashSpec.Composition, not Host); the
    widget UI ships as the vertical plugin DashSpec.Plugin.Filter.Builtins
    (presentation/filter/widget-plugins). The `widget` key of a filter (the `show` block of
    `filter <id>`, or the `widget` column of the `filters` table —
    presentation/filter/scopes-and-toolbar-grouping) and the SQL / bind / compile of a filter stay
    in Core. Built-in widgets: `combobox`, `select`, `day`, `range`, `top`, `chips`. An unknown
    `widget` word is a parse error listing the allowed words
    (presentation/filter/widget-role-contract, FilterParser.validateSemantics); a filter without a
    widget word gets the default widget of its kind (`combobox` / `range` / `select` / `top`,
    FilterWidgetRegistry).
  trade_off: ""

alternatives:
  - id: plugin-owned-filter-sql
    option: Plugin-owned filter SQL.
    why: >-
      Rejected by the plugin families and microkernel host decision
      (plugins/plugin-kernel/families-and-microkernel-host).

invariants:
  - id: filter-widget.semantics-stay-in-core
    rule: >-
      The `widget` key of a filter (in `show` or in the `filters` table) and the SQL / bind / compile
      of a filter stay in Core; plugins contribute the widget id (descriptor + `FilterWidgetRegistry`)
      and the widget UI only.
    enforcement: manual
  - id: filter-widget.unknown-word-is-parse-error
    rule: >-
      An unknown `widget` word is a parse error listing the allowed words (field — combobox, chips,
      select; date — day, range); a filter without a widget word gets the default widget of its
      kind (`combobox` / `range` / `select` / `top`).
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: plugins/plugin-kernel/families-and-microkernel-host
    kind: constrains
  - target: presentation/card/chrome-contributor-family
    kind: complements
  - target: presentation/filter/widget-plugins
    kind: extends
  - target: presentation/filter/widget-role-contract
    kind: extends

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/FilterWidgetRegistry.cs
        member: FilterWidgetRegistry
      role: enforces
      invariants:
        - filter-widget.semantics-stay-in-core
        - filter-widget.unknown-word-is-parse-error
    - anchor:
        family: code
        file: plugins/filter/DashSpec.Plugin.Filter.Builtins/Plugins/FilterWidgetsBuiltinPlugin.cs
        member: FilterWidgetsBuiltinPlugin.RegisterContributors
      role: enforces
      invariants: [filter-widget.semantics-stay-in-core]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Filter/FilterParser.fs
        member: FilterParser.validateSemantics
      role: enforces
      invariants: [filter-widget.unknown-word-is-parse-error]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
        member: FilterWidgetContributorDescriptor
      role: subject
      invariants: [filter-widget.semantics-stay-in-core]
---

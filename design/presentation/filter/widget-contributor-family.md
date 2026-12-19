---
type: ADR
schema_version: 2
title: "Filter widgets are a plugin contributor family"
description: >-
  The id of a filter widget comes from an Abstractions descriptor and its UI from the host
  renderer; the filter grammar and the SQL, bind and compile of a filter stay in Core.
status: accepted
implementation: >-
  Verified at migration. Present: FilterWidgetContributorDescriptor, FilterWidgetRegistry (an
  IFilterWidgetComponentResolver) in DashSpec.Composition. Drift: IFilterWidgetRenderer is not in the
  code — widgets are resolved through FilterWidgetRegistry, which lives in DashSpec.Composition, not
  Host. Not verified: the lint warning for an unknown widget and the fallback to the family default.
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
    Filter widget family: the `filter field … widget …` grammar and the SQL / bind / compile stay
    in Core (unchanged); the widget id registry is the Abstractions descriptor plus the Host
    `FilterWidgetRegistry`; widget UI is a Host renderer (built-in, with an optional plugin
    follow-up). Built-in widgets v1: `combobox`, `select`, `day`, `range`, `top`, `chips`. An
    unknown widget is a lint warning; the runtime falls back to the family default (`combobox` /
    `range`).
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
      The `filter field … widget …` grammar and the SQL / bind / compile of a filter stay in
      Core; plugins contribute the widget id (descriptor + `FilterWidgetRegistry`) and the
      widget UI only.
    enforcement: manual
  - id: filter-widget.unknown-is-lint-with-fallback
    rule: >-
      An unknown widget id is a lint warning; the runtime falls back to the family default
      (`combobox` / `range`).
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: plugins/plugin-kernel/families-and-microkernel-host
    kind: constrains
  - target: presentation/card/chrome-contributor-family
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/FilterWidgetRegistry.cs
        member: FilterWidgetRegistry
      role: enforces
      invariants: [filter-widget.semantics-stay-in-core]
---

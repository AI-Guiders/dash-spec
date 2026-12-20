---
type: ADR
schema_version: 2
title: "Display bindings (`bind display`)"
description: >-
  Titles of layout groups and cards can reference display values of toolbar filters: a page
  declares display slots with `bind display`, and `{slot}` in a title is resolved at render
  from filter state.
status: accepted
implementation: >-
  Implemented by `DisplayBindingParser` (F#, src/DashSpec.Modeling.Parse/Display), the page field
  DisplayBindings, `DisplayTitleResolver`, `DisplayTemplate`, `FilterDisplaySource` and
  `FilterDisplayContext` (DashSpec.Execution.Runtime); the surface that applies them is
  DashSpec.Surface.Blazor (DisplayResolutionHost, DashboardPageController). An unknown filter in a
  source path resolves to an empty string; the diagnostic announced as a follow-up is not present.
  Source properties in code: top — `value`, `label`; date — `range`, `value`, `from`, `to`, `grain`,
  `label`; field — `chip`, `label`, `value`. Tests (DisplayTitleResolverTests): a `bind display`
  slot for a top filter, top `0` -> `все` with the default property, a date `range` binding; the
  date and field defaults and the `{filter_name}` fallback without `bind display` have no test.
  `display.bind` as an optional chain source for `layout_group.chrome_title` /
  `card.chrome_title` is not found in the code (grep for `display.bind`): not implemented.
language: en-US
tags: [dashspec, adr, presentation]

dod:
  domain: presentation
  object: display
  decision: bindings

boundaries:
  why: >-
    Layout group and card titles are static strings. Toolbar filters (`chart_top`,
    `period_start`, …) already drive SQL and chips, but authors cannot reference their display
    values in titles — e.g. the group «Топ-10» should become «Топ 25» when the top filter
    changes. Tooltip `variables` solve row interpolation; legend `{min}` / `{max}` solve matrix
    bounds. Display titles need a third source: filter UI state.
  when: >-
    Applies to titles of layout groups (`layout group { title = "Топ {top}" }`) and cards
    (`card { title = "… {range} …" }` — the chrome title after the resolution registry merge,
    `compiler/resolution/registry`). Not goals of v1: report-level `bind display` (page only);
    nested templates inside the `bind display` right-hand side (`caption = "{grain}: {range}"`);
    SQL row or diagram data in display bindings.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Display/**
      - src/DashSpec.Execution.Runtime/DisplayTitleResolver.cs
      - src/DashSpec.Execution.Runtime/DisplayTemplate.cs
      - src/DashSpec.Execution.Runtime/FilterDisplaySource.cs
      - src/DashSpec.Execution.Runtime/FilterDisplayContext.cs
      - tests/DashSpec.Core.Tests/DisplayTitleResolverTests.cs
    exclude: []

decision:
  what: >-
    `bind display` on a page declares display slots for the page: `slot = source`, where the
    source is `filter` or `filter.property`; `{slot}` in a `title` is resolved at render from
    toolbar filter state. Source paths: for a `top` filter — `value` (default), the current top
    N, `0` when `min = 0` → `все`; `label`, the filter label. For a `date` filter — `range`
    (default), the chip range per grain; `value`, `from`, `to`, `grain`, `label`, the formatted
    parts. For a `field` filter — `chip` (default), the selected values or `все`; `label`,
    `value`, the label / first value. An omitted property uses the default for that filter
    kind. Fallback: `{filter_name}` without `bind display` resolves the filter directly with
    its default property. Runtime: `DisplayTemplate` — the `{slot}` parser (pattern shared
    with tooltip and legend); `FilterDisplaySource` — `filter.property` → string from
    `FilterDisplayContext`; `DisplayTitleResolver` — merges bindings and template; the surface
    (DashSpec.Surface.Blazor) resolves on every render (group titles) and in card enrich (titles).
  trade_off: >-
    Page scope only in v1: there is no report-level `bind display`, and the source expression
    cannot be a nested template.

alternatives: []

invariants:
  - id: display-bindings.slots-resolved-from-filter-state
    rule: >-
      `bind display` declares display slots of the page; `{slot}` in a `title` is resolved at
      render from toolbar filter state through the declared source path.
    enforcement: test
  - id: display-bindings.default-property-per-filter-kind
    rule: >-
      An omitted property uses the default of the filter kind: `top` → `value`, `date` →
      `range`, `field` → `chip`.
    enforcement: test
  - id: display-bindings.fallback-without-bind-display
    rule: >-
      `{filter_name}` without `bind display` resolves the filter directly with its default
      property.
    enforcement: manual
  - id: display-bindings.page-level-only
    rule: >-
      `bind display` is declared on a page; there is no report-level declaration in v1.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: compiler/resolution/registry
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Display/DisplayBindingParser.fs
        member: DisplayBindingParser.parse
      role: enforces
      invariants:
        - display-bindings.slots-resolved-from-filter-state
        - display-bindings.page-level-only
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DisplayTitleResolver.cs
        member: DisplayTitleResolver.Resolve
      role: enforces
      invariants:
        - display-bindings.slots-resolved-from-filter-state
        - display-bindings.fallback-without-bind-display
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DisplayTemplate.cs
        member: DisplayTemplate.Render
      role: subject
      invariants: [display-bindings.slots-resolved-from-filter-state]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/FilterDisplaySource.cs
        member: FilterDisplaySource.Resolve
      role: enforces
      invariants: [display-bindings.default-property-per-filter-kind]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/FilterDisplayContext.cs
        member: FilterDisplayContext
      role: subject
      invariants: [display-bindings.slots-resolved-from-filter-state]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DisplayTitleResolverTests.cs
        member: Resolve_uses_bind_display_slot_for_top_filter
      role: enforces
      invariants: [display-bindings.slots-resolved-from-filter-state]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DisplayTitleResolverTests.cs
        member: Resolve_top_zero_shows_all_label
      role: enforces
      invariants: [display-bindings.default-property-per-filter-kind]
---

## `bind display` on page (v2)

The example below uses the syntax at decision time; the current form — see
`presentation/placement/flow`. Now: the inline line `toolbar <filter>, …` on a page is a parse
error — the toolbar filters of a page are routed by a flow block inside the `page` block; the
`bind display` block itself is unchanged (`DisplayBindingParser.parse`, page member `bind` in
`DocumentProjector.parsePageBlock`); `include layout "….dashlayout"` is gone.

```text
page executive_summary
  toolbar period_grain, period_start, chart_top

  bind display
    top = chart_top.value
    range = period_start.range
    grain = period_grain.label
  end bind

  include layout "layouts/stakeholder-page-executive.dashlayout"
  ...
end page
```

| Element | Role |
|---------|------|
| `bind display` | Declares display slots for the page |
| `slot = source` | Slot name → `filter` or `filter.property` |
| `{slot}` in `title` | Resolved at render from toolbar filter state |

## Source paths

| Filter kind | Property | Display |
|-------------|----------|---------|
| `top` | `value` (default) | current top N; `0` when `min = 0` → `все` |
| `top` | `label` | filter label |
| `date` | `range` (default) | chip range per grain |
| `date` | `value`, `from`, `to`, `grain`, `label` | formatted parts |
| `field` | `chip` (default) | selected values or `все` |
| `field` | `label`, `value` | label / first value |

Omitted property uses the default for that filter kind.

## Example

Executive summary: `title = "Топ {top}"` tracks `chart_top`.

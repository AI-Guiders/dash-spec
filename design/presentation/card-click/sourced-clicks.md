---
type: ADR
schema_version: 2
title: "Sourced clicks — `on <source> click` + the click table"
description: >-
  A click handler names its source: the click table (`source | drill | set`) desugars into
  `on <source> click` handlers, sources are plugin-declared and validated at parse, the drill
  effect targets a slot, and the source-less `on click` stays the generic fallback.
status: accepted
implementation: >-
  Verified at migration. Present: the click table desugars into sourced handlers (parse tests
  SourcedClickParseTests); click sources `cell` and `category item` (MatrixClickSources) fed
  into the parse-time KnownClickSources from the contributor registry; a target slot on
  CardCellDrillOverlay (TargetSlot / SetTargetSlot) with slot-target tests in
  CardClickBehaviourTests; matrix renderers emit a category-item selection
  (OnHeatmapCategoryItemSelected). Drift: the category-item click is carried by the existing
  HeatmapCellContext, not by a separate context type; OnCategoryClick and the
  `.matrix-canvas-y-label` class are not in the tree — axis labels are rendered by the matrix
  viz plugins (`ech-y-label`, `heatmap-y-label`); the planned migration of Chart.js category
  clicks onto the registry was not traced — no Chart.js source (`charts.js`) remains in the
  tree.
language: en-US
tags: [dashspec, adr, presentation, card-click]

dod:
  domain: presentation
  object: card-click
  decision: sourced-clicks

boundaries:
  why: >-
    A card had one `on click` block with an implicit source: matrix cell clicks and Chart.js
    category clicks both flowed into the same callback (`OnHeatmapCellSelected`), and the drill
    effect carried the source (`drill table from cell`). The clickable surface vocabulary
    belongs to the diagram plugin — a matrix has cells and axis category items; other kinds have
    their own surfaces. The platform should not know what a heatmap's axes are. First consumer:
    the Activity-per-day card — clicking an application on the Y axis must open a (user,
    launches) table for that application, view like the current cell drill.
  when: >-
    Applies to card click handlers with a plugin-declared click source (first: matrix renders —
    `cell`, `category item`). Legacy `on click` (source-less block) stays the generic fallback;
    no existing spec breaks. Chart.js category clicks migrate onto the same registry later, as
    the seam's second instance.
  where:
    include:
      - src/DashSpec.Abstractions/Viz/MatrixClickSources.cs
      - src/DashSpec.Composition/Plugins/DashSpecParseOptionsProvider.cs
      - src/DashSpec.Execution.Runtime/ClickBindingAnalyzer.cs
      - src/DashSpec.Execution.Runtime/CardCellDrillOverlay.cs
      - src/DashSpec.Viz/CardVizRenderContext.cs
      - tests/DashSpec.Modeling.Parse.Tests/SourcedClickParseTests.fs
      - tests/DashSpec.Core.Tests/CardClickBehaviourTests.cs
    exclude: []

decision:
  what: >-
    Source-explicit handlers in two forms (declaration per
    `language/construct/multi-form-constructs`): the click table with columns `source`
    (required, unique per row), `drill` (the target slot ref; `-`/empty = a set-only click without
    drill) and `set` (the bind mini-list `filter=field, …` with the established field words
    `x|y|value`), which desugars into `on <source> click` blocks. `source` is validated against
    the plugin-declared click-source registry (matrix renders: `cell`, `category item`). The
    drill effect simplifies to `drill table <slot>` — the source moved to the header; an unnamed
    slot keeps the legacy apply-to-all-drill-slots behavior. The dispatcher tries the
    source-specific handler first, then the generic one. Event module boundary: registry — click
    sources are plugin-declared and validated at parse (the same channel as `KnownActionHandlers`);
    contexts — `DashSpec.Core.Interaction` (home of `HeatmapCellContext`) gains the category-item
    context (axis, index, label); a category-item click satisfies `set … from y` (Y-axis items),
    `from x` stays unset for it; dispatch — source → the card's handler for that source, with the
    generic fallback. Drill slot targeting: the cell-drill overlay gains a target slot ref; a
    targeted overlay applies only to its slot, an untargeted overlay applies to all interior
    drill slots (backward compatible). Renderer (matrix): Y-axis labels become clickable when
    the card declares a `category item` handler; the click emits the category-item event
    (mirrors the existing Chart.js `OnCategoryClick`).
  trade_off: ""

alternatives: []

invariants:
  - id: sourced-click.table-desugars-into-sourced-handlers
    rule: >-
      The click table (`source | drill | set`) desugars into `on <source> click` handlers, one
      per source.
    enforcement: test
  - id: sourced-click.source-validated-against-registry
    rule: >-
      `source` is required and unique per row and is validated at parse against the
      plugin-declared click-source registry.
    enforcement: manual
  - id: sourced-click.generic-fallback-dispatch
    rule: >-
      The dispatcher tries the source-specific handler first and the source-less `on click`
      handler as the generic fallback.
    enforcement: manual
  - id: sourced-click.targeted-overlay-applies-to-its-slot
    rule: >-
      A drill overlay with a target slot applies only to that slot; an untargeted overlay applies
      to all interior drill slots.
    enforcement: test
  - id: sourced-click.category-item-click-event
    rule: >-
      Y-axis labels are clickable when the card declares a `category item` handler, and the
      click emits the category-item event.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/construct/multi-form-constructs
    kind: extends
  - target: plugins/plugin-kernel/families-and-microkernel-host
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Viz/MatrixClickSources.cs
        member: MatrixClickSources
      role: enforces
      invariants: [sourced-click.source-validated-against-registry]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/DashSpecParseOptionsProvider.cs
        member: DashSpecParseOptionsProvider
      role: enforces
      invariants: [sourced-click.source-validated-against-registry]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ClickBindingAnalyzer.cs
        member: ClickBindingAnalyzer
      role: subject
      invariants: [sourced-click.source-validated-against-registry]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardCellDrillOverlay.cs
        member: CardCellDrillOverlay.SetTargetSlot
      role: enforces
      invariants: [sourced-click.targeted-overlay-applies-to-its-slot]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardCellDrillOverlay.cs
        member: CardCellDrillOverlay.TargetSlot
      role: subject
      invariants: [sourced-click.targeted-overlay-applies-to-its-slot]
    - anchor:
        family: code
        file: src/DashSpec.Viz/CardVizRenderContext.cs
        member: OnHeatmapCategoryItemSelected
      role: enforces
      invariants: [sourced-click.category-item-click-event]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/SourcedClickParseTests.fs
        member: "click table desugars into sourced handlers with drill slots"
      role: enforces
      invariants: [sourced-click.table-desugars-into-sourced-handlers]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardClickBehaviourTests.cs
        member: CardDrillSlotTargets_block_drill_targets_named_slot
      role: enforces
      invariants: [sourced-click.targeted-overlay-applies-to-its-slot]
---

## Two forms of the same handlers

```text
on click
  | source        | drill     | set                          |
  | cell          | drill     | activity_hour=x, app_name=y |
  | category item | app_drill | app_name=y                   |
end click
```

desugars to:

```text
on cell click
  drill table drill
  set activity_hour from x
  set app_name from y
end click

on category item click
  drill table app_drill
  set app_name from y
end click
```

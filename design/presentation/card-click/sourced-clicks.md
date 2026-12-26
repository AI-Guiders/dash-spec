---
type: ADR
schema_version: 2
title: "Sourced clicks — `on <source> click` + the click table"
description: >-
  A click is an event edge of the wiring graph leaving a slot; the handler names its surface
  (the diagram as a whole — `diagram` — or a renderer's element), the click table (`source | drill | set`)
  desugars into `on <source> click` handlers, sources are plugin-declared and validated at parse, the
  card's `action flow` writes a reaction on a slot, and the source-less `on click` stays the generic fallback.
status: accepted
implementation: >-
  Current state. In the code: the click table desugars into sourced handlers (tests
  SourcedClickParseTests: "click table desugars into sourced handlers with drill slots",
  "switch slot parses payloads with dotted click and flow targets"); the block form
  `on <source> click … end click` is parsed by CardParser (`onOn`) — covered by
  SourcedClickParseTests ("on source click block parses the sources the renderers declare"), no
  sample uses it; the source registry is fed: a renderer plugin lists the sources its component
  emits in VizDashSpecPluginBase.ClickSources (ECharts: `cell`, `category item`; Radzen: `row`),
  the base registers each through IDashSpecContributorRegistry.AddClickSource, and
  DashSpecParseOptionsProvider copies the registry into KnownClickSources — so the parser rejects
  a source nobody declares, in both forms (tests ClickSourceDeclarationsTests;
  SourcedClickParseTests: "click table rejects a source no renderer declares", "on source click
  block rejects a source no renderer declares"); the check runs only when at least one source is
  declared; the target slot on CardCellDrillOverlay (TargetSlot / SetTargetSlot, plus
  TargetPayload for a switch slot) with the test CardDrillSlotTargets_block_drill_targets_named_slot;
  the category-item click is emitted by the matrix renderers through
  CardVizRenderContext.OnHeatmapCategoryItemSelected and carried by
  HeatmapCellContext.Origin (ClickOrigin — card, slot, clicked surface). The typed click model lives in
  src/DashSpec.Modeling.Core/Click.fs (ClickElementId, ClickSurface, ClickOrigin, ClickPort); a
  handler is CardClickHandler { Surface; Slot; Effects } and the dispatcher is
  CardClickResolution.resolve (slot reaction for the surface, then card reaction, then generic on click).
  Since the decision the table renderers gained the source `row` (TableClickSources.Row). Not in the
  code: no test covers the renderer emission; OnCategoryClick and the `.matrix-canvas-y-label` class
  are absent — axis labels are rendered by the viz plugins (`ech-y-label`, `heatmap-y-label`); the
  Chart.js category-click migration has no code to trace (no `charts.js` in the tree). See the
  paragraph "Changed by the code" below.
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
      - src/DashSpec.Abstractions/Plugins/VizDashSpecPluginBase.cs
      - src/DashSpec.Abstractions/Viz/MatrixClickSources.cs
      - plugins/viz/DashSpec.Plugin.Viz.ECharts/Plugins/EChartsVizDashSpecPlugin.cs
      - plugins/viz/DashSpec.Plugin.Viz.Radzen/Plugins/RadzenVizDashSpecPlugin.cs
      - src/DashSpec.Composition/Plugins/DashSpecParseOptionsProvider.cs
      - src/DashSpec.Execution.Runtime/ClickBindingAnalyzer.cs
      - src/DashSpec.Execution.Runtime/CardCellDrillOverlay.cs
      - src/DashSpec.Viz/CardVizRenderContext.cs
      - tests/DashSpec.Architecture.Tests/ClickSourceDeclarationsTests.cs
      - tests/DashSpec.Modeling.Parse.Tests/SourcedClickParseTests.fs
      - tests/DashSpec.Core.Tests/CardClickBehaviourTests.cs
    exclude: []

decision:
  what: >-
    Source-explicit handlers in two forms (declaration per
    `language/construct/multi-form-constructs`): the click table with columns `source`
    (required, unique per row), `drill` (the target slot ref `<slot>` or `<slot>.<payload>`;
    `-`/empty = a set-only click without drill) and `set` (the bind mini-list `filter=field, …`
    with the established field words `x|y|value`), which desugars into `on <source> click`
    blocks. `source` is validated against the plugin-declared click-source registry (matrix
    renders: `cell`, `category item`; table renders: `row`). The drill effect simplifies to
    `drill table <slot>` — the source moved to the header; the slot ref is required in the block
    form. The dispatcher tries the source-specific handler first, then the generic one. Event
    module boundary: registry — click sources are plugin-declared and validated at parse (the
    same channel as `KnownActionHandlers`); contexts — a click is carried by `HeatmapCellContext`
    (`DashSpec.Core.Interaction`) with a typed `ClickOrigin` (card, slot, `ClickSurface`): the
    diagram as a whole (`diagram`) or a renderer's element; a category-item click satisfies
    `set … from y` (Y-axis items), `from x` stays unset for it; dispatch — source → the card's
    handler for that source, with the generic fallback. Drill slot targeting: the cell-drill
    overlay gains a target slot ref; a targeted overlay applies only to its slot, an untargeted
    overlay applies to all interior drill slots (backward compatible, runtime only). Renderer
    (matrix): Y-axis labels become clickable when the card declares a `category item` handler;
    the click emits the category-item event (`OnHeatmapCategoryItemSelected`). Clicks on the
    graph: a click reaction is an event edge leaving the slot it is written on (`ClickPort`:
    `click`, `click.diagram`, `click.<element>`, optional field), a drill is an event edge to
    the slot it opens (the payload is the port), and the card's `action flow` writes a reaction
    on a slot (`<slot> [click] -> [<payload>] <slot>`); a click on the diagram as a whole needs
    no `set`, an element click does (`ClickSurface.needsSet`). A drill may name another card's
    slot (`card.<card>.<slot>[.<payload>]`).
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
        file: src/DashSpec.Abstractions/Plugins/VizDashSpecPluginBase.cs
        member: VizDashSpecPluginBase.ClickSources
      role: enforces
      invariants: [sourced-click.source-validated-against-registry]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/ClickSourceDeclarationsTests.cs
        member: ClickSourceDeclarationsTests.The_parser_options_carry_every_declared_click_source
      role: enforces
      invariants: [sourced-click.source-validated-against-registry]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/SourcedClickParseTests.fs
        member: "click table rejects a source no renderer declares"
      role: enforces
      invariants: [sourced-click.source-validated-against-registry]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/SourcedClickParseTests.fs
        member: "on source click block rejects a source no renderer declares"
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

**Дополнено по коду:** клик по точке обычной диаграммы (столбцы, линии, круговая) имеет источник `point` (`ChartClickSources.Point`, объявляет плагин Radzen). Раньше источника не было, и клик при таблице `on click` молча ничего не делал. Теста на сам клик по точке нет: проверено объявление источника (`ClickSourceDeclarationsTests`).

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

## Changed by the code

**Changed by the code (no separate decision).** Was: `DashSpec.Core.Interaction` gains a separate
category-item context (axis, index, label); the category-item click mirrors the Chart.js
`OnCategoryClick` on a `.matrix-canvas-y-label` label; an unnamed drill slot keeps the legacy
apply-to-all-drill-slots behavior. Now: the category-item click is carried by the existing
`HeatmapCellContext` with `Origin = ClickOrigin(... diagram or element ...)` and an empty `XLabel`
(`src/DashSpec.Execution.Runtime/HeatmapCellContext.cs`, `MatrixEChartsCardViz.razor`), emitted
through `CardVizRenderContext.OnHeatmapCategoryItemSelected`; the labels are rendered by the viz
plugins (`ech-y-label`, `heatmap-y-label`). The slot ref of `drill table <slot>` is required
(`CardClickParser.parseDrillTableFromCellEffect`: "drill table requires a slot ref"); in the
click table an empty `drill` cell is a set-only click without drill; the untargeted overlay
(apply to all interior drill slots) remains only in the runtime (`CardCellDrillOverlay.TargetSlot`).

## Clicks on the graph

**The turn to one graph model.** Was: the click source travelled as a string (`ClickSource` /
`HeatmapCellContext.ClickSource`), and a reaction could name only a click source of the card.
Now: a click is an event edge of the wiring graph going out of a slot, and everything that
reads a click goes through the same typed model in `src/DashSpec.Modeling.Core/Click.fs`:

- `ClickElementId` — a renderer's element word (`cell`, `row`, `point`, `category item`); the
  words belong to renderers, `ClickSurface.Diagram` is the platform's word for the whole diagram
  (`on diagram click`, port `click.diagram`). `ClickSurface.needsSet`: an element click carries
  coordinates, so a drill from it requires a `set`; a diagram click has none to read.
- `ClickOrigin { Card; Slot; Surface }` — where the click came from, typed; the slot node is
  `ClickOrigin.slotNodeId` (`<card>.<slot>`), the same name the wiring graph gives a slot.
  `HeatmapCellContext.Origin` and `CardVizRenderContext.Place` carry it; renderers ask
  `Context.At(ClickSurfaces...)` / `Context.Answers(...)` instead of naming a source string.
- `ClickPort` — the one language of a click edge's port: `click`, `click.diagram`,
  `click.<element>` (a word with a space is written with an underscore, `category_item`), plus an
  optional `.x | .y | .value` field.
- `CardClickHandler { Surface; Slot; Effects }` — `Slot = None` is a reaction on the card
  (`on <source> click`), answering a click in any diagram of the card; `Slot = Some slot` is a
  reaction written on a slot by the card's `action flow`. `CardClickResolution.resolve` picks it
  from the slot outward: slot reaction for that surface, then card reaction for that surface, then
  the generic `on click`.
- A card's `action flow` writes a slot reaction: `<slot> [click] -> [<payload>] <slot>` (drill;
  `[click]` is the slot's diagram as a whole, another card is `-> [<payload>] card.<card>.<slot>`),
  `<slot> [click.<field>] -> [value] <filter>` (set a filter). A drill from an element click is
  written as `on <element> click` with its `set`, not as a link.
- `DocumentWiringGraphBuilder.lowerCardClicks` lowers reactions to event edges of
  `DashboardDocument.WiringGraph`: `slot -> filter` with port `click.<field>`, `slot -> phase`,
  `slot -> page`, and `slot -> slot` with the payload as the receiver's port (the pair `Slot ->
  Slot` is allowed for `Event` in `WiringGraph.fs`).

Tests: `tests/DashSpec.Core.Tests/ClickModelTests.cs` (`ClickSurface.needsSet`, `ClickPort.write/parse`,
`ClickOrigin`) and `tests/DashSpec.Core.Tests/ClickGraphTests.cs` (`action flow` forms and rejections,
`on diagram click`, cross-card target, surfaces of a target slot, event edges and
`WiringGraph.validate`). `ClickTable` tests stay in `tests/DashSpec.Modeling.Parse.Tests/SourcedClickParseTests.fs`.

---
type: ADR
schema_version: 2
title: "Report-scope routing and events"
description: >-
  Report-level wiring (dashboard toolbar, card filter chrome, host browse routes, derived
  filters, click events) is written with the same link-line grammar as cards; edges are
  classified by ports into route and event, and legacy blocks are lowered into them.
status: accepted
implementation: >-
  In the tree: qualified `{kind} flow` blocks at report and page scope are parsed by
  `ReportScopeFlowParser.tryAddQualifiedBlock`
  (src/DashSpec.Modeling.Parse/Document/ReportScopeFlowParser.fs), at card scope by
  `CardInteriorFlowParser.tryAddQualifiedBlock`
  (src/DashSpec.Modeling.Parse/Card/CardInteriorFlowParser.fs); `DocumentCompilePipeline.ScopeFlows`
  (src/DashSpec.Modeling.Parse/Document/DocumentCompilePipeline.fs) applies them in the order
  data → placement → route. Chrome and host routes are applied by `ReportScopeFlowApplicator.apply`
  (src/DashSpec.Modeling.Parse/Document/ReportScopeFlowApplicator.fs: targets `chrome.dashboard`,
  `chrome.page.<id>`, `chrome.card.<id>` with `[toolbar]`, `[panel]` deprecated, `[card.<filterId>]`;
  a host route `hostCard.filter -> host chrome card <consumerId>` sets `FilterHostCardId` /
  `HostedFilters`); filter placement by `ReportScopePlacementApplicator.apply`
  (`presentation/placement/flow`). `DashboardDocument.WiringGraph` is built by
  `DocumentWiringGraphBuilder.build`
  (src/DashSpec.Modeling.Parse/Document/DocumentWiringGraphBuilder.fs), which also lowers the legacy
  fields (`lowerDashboardToolbar`, `lowerPageToolbar`, `lowerPageDerive`, `lowerCardFilterPanel`,
  `lowerCardHost`, `lowerCardClicks`) and the module flow; edge kinds `Flow`, `Route`, `Event`,
  `TypeBind` (src/DashSpec.Modeling.Core/WiringGraph.fs); scope strings `report`, `page:<id>`,
  `card:<id>`, `module` (and `tab:<id>` for the layout nodes of tab modules). Test:
  tests/DashSpec.Modeling.Parse.Tests/ReportScopeWiringGraphTests.fs.
  `action flow` links reach the wiring graph (`addScopeFlowLinks`, `classifyScopeLink`), but
  `ReportScopeFlowApplicator.applyRouteLink` applies no runtime field for them. Clicks are event
  edges: `CardInteriorFlowResolver.applyActionFlow` turns a card's `action flow` links into slot
  reactions (`CardClickHandler { Surface; Slot; Effects }`), `DocumentWiringGraphBuilder.lowerCardClicks`
  lowers every reaction (`on <source> click`, `on click`, `action flow`) to event edges with a
  `ClickPort` (`Click.fs`: `click`, `click.diagram`, `click.<element>[.<field>]`), a drill is an event
  edge to the target slot with the payload as its port, and the pair `Slot -> Slot` is allowed for
  `Event` (`WiringGraph.fs`). Tests: tests/DashSpec.Core.Tests/ClickGraphTests.cs, ClickModelTests.cs.
  Not checked: Studio export and runtime binders reading the Graph IR.
language: en-US
tags: [dashspec, adr, dataflow]

dod:
  domain: data
  object: dataflow
  decision: report-scope-routing-and-events

boundaries:
  why: >-
    `data/dataflow/unified-graph-flow-and-routing` unifies card and module wiring as link lines.
    Report-level behaviour still used parallel notations (table below). Authors and Studio need
    the same Graph IR and `producer -> consumer` syntax at report scope.
  when: >-
    Applies to report-level wiring: dashboard toolbar, card filter chrome, browse → detail,
    derived filters, drill / navigation. Link lines use the grammar of
    `data/dataflow/unified-graph-flow-and-routing`; there is no `route … end route` container and
    no bare `flow` — only the qualified blocks `data flow`, `placement flow`, `show flow`, `wire
    flow`, `action flow` (`data/dataflow/qualified-flow-graph-kinds`, `presentation/placement/flow`).
    Edges are classified by endpoints and ports. Not covered:
    a second wire syntax at report scope; route edges that execute SQL or transform row batches;
    replacing `toolbar chrome` presentation properties with links; product-specific report ids
    in this decision (`samples/demo` names in examples only).
  where:
    include:
      - src/DashSpec.Modeling.Parse/Document/ReportScopeFlowParser.fs
      - src/DashSpec.Modeling.Parse/Document/ReportScopeFlowApplicator.fs
      - src/DashSpec.Modeling.Parse/Document/DocumentWiringGraphBuilder.fs
      - src/DashSpec.Modeling.Parse/DataFlow/FlowLinkParser.fs
      - src/DashSpec.Modeling.Core/WiringGraph.fs
      - src/DashSpec.Modeling.Core/Click.fs
      - src/DashSpec.Modeling.Parse/Card/CardClickResolution.fs
      - tests/DashSpec.Modeling.Parse.Tests/ReportScopeWiringGraphTests.fs
      - tests/DashSpec.Core.Tests/ClickGraphTests.cs
      - tests/DashSpec.Core.Tests/ClickModelTests.cs
    exclude: []

decision:
  what: >-
    Same wire shape, wider scope. Qualified blocks (`data flow`, `placement flow`, `show flow`,
    `wire flow`, `action flow`) on `report`, `page` and `card` merge into one document Graph at
    compile time. Node kinds at report scope:
    `filter` (definition block, participates as endpoint), `chrome` (toolbar or card filter
    panel: `dashboard`, `card <id>`, optional `host <id>`), `card` (layout target; host browse
    cards export filter values), `slot` (diagram slot on a card, for cross-card references in a
    later lint), `phase` / `page` (navigation targets for drill). Edges are classified by endpoints
    and ports into `route` and `event` (plus `flow` for rows and `TypeBind` for row types);
    row-moving flow edges at report scope are rare — report-level links are
    mostly route and event. Port names on chrome: `[toolbar]` on `chrome.dashboard`,
    `chrome.page.*` or `chrome.card.*`; optional `[card.<filterId>]` on `chrome.card.*`;
    `[panel]` on card chrome is a deprecated alias of `[toolbar]`. Filter placement is written
    in `placement flow` with the anchors `report` / `page.<id>` / `card.<id>`
    (`presentation/placement/flow`). Definitions stay blocks, not
    link lines: `filter …`, `toolbar chrome …`, `derive …` (until migrated to links), `on click`
    effect bodies (lowered into event edges), `diagram`, `views`, `layout`, `limits`, `when`.
    Compile / runtime: the parser accepts the qualified blocks on `report`, `page` and `card`;
    link-derived routes are merged into the same runtime fields as the legacy blocks
    (`DashboardFilters`, page `ToolbarBoard`, `LocalFilters`, `FilterHostCardId` / `HostedFilters`),
    and `DocumentWiringGraphBuilder.build` lowers those fields into route / event edges
    unconditionally, alongside the explicit links; Studio renders one graph filtered by `edgeKind`
    and scope (`report`, `page:<id>`, `card:<id>`); execution semantics stay unchanged until binders
    read the Graph IR instead of the runtime fields (phased). `DashboardDocument.WiringGraph` is
    populated on parse; explicit host routes set `FilterHostCardId` when targeting
    `host chrome card.<id>`. The IR stores host card id, filter id and consumer card id.
  trade_off: >-
    Explicit link lines and legacy blocks coexist: until the binders read the Graph IR, execution
    semantics do not change, and legacy blocks (`toolbar`, `filters { }`, `filters host`,
    `derive`, `on click`) are lowered into edges on the fly; layout/order may stay on `toolbar`
    and click behaviour details in `on click` until lowered.

alternatives: []

invariants:
  - id: report-routing.wiring-graph-populated-on-parse
    rule: >-
      Parsing fills `DashboardDocument.WiringGraph`: the qualified `{kind} flow` blocks of `report`,
      `page` and `card` merge into one document graph.
    enforcement: test
  - id: report-routing.single-wire-syntax
    rule: >-
      Report scope uses the same link-line grammar as cards; there is no second wire syntax, no
      `route … end route` container and no bare `flow` — only the qualified blocks
      (`data/dataflow/qualified-flow-graph-kinds`).
    enforcement: manual
  - id: report-routing.edges-classified-by-ports
    rule: >-
      Report-level edges are classified by producer, consumer and ports into `route` and `event`.
    enforcement: manual
  - id: report-routing.legacy-blocks-lowered
    rule: >-
      Legacy blocks (`toolbar`, card filter panel, `filters host`, `derive`, `on click` set /
      focus / goto) are lowered into route / event edges of `DashboardDocument.WiringGraph` by
      `DocumentWiringGraphBuilder.build` — unconditionally, next to the explicit links;
      link-derived routes land in the same runtime fields (`DashboardFilters`, page `ToolbarBoard`,
      `LocalFilters`, `FilterHostCardId` / `HostedFilters`).
    enforcement: manual
  - id: report-routing.definitions-stay-blocks
    rule: >-
      `filter …`, `toolbar chrome …`, `derive …`, `on click` effect bodies, `diagram`, `views`,
      `layout`, `limits`, `when` remain blocks and are not written as link lines.
    enforcement: manual
  - id: report-routing.route-edges-move-no-rows
    rule: >-
      Route edges do not execute SQL and do not transform row batches.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on:
  - data/dataflow/unified-graph-flow-and-routing
related:
  - target: data/dataflow/unified-graph-flow-and-routing
    kind: complements
  - target: presentation/card-interior/flow
    kind: complements
  - target: language/card/bind-only-filters
    kind: complements
  - target: language/report/author-navigation-surface
    kind: complements
  - target: language/document/tab-modules
    kind: complements
  - target: data/dataflow/qualified-flow-graph-kinds
    kind: complements
  - target: presentation/placement/flow
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportScopeFlowParser.fs
        member: ReportScopeFlowParser.tryAddQualifiedBlock
      role: enforces
      invariants: [report-routing.wiring-graph-populated-on-parse]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportScopeFlowApplicator.fs
        member: ReportScopeFlowApplicator.apply
      role: subject
      invariants: [report-routing.single-wire-syntax]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentWiringGraphBuilder.fs
        member: DocumentWiringGraphBuilder.build
      role: enforces
      invariants:
        - report-routing.wiring-graph-populated-on-parse
        - report-routing.edges-classified-by-ports
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentWiringGraphBuilder.fs
        member: DocumentWiringGraphBuilder.lowerDashboardToolbar
      role: enforces
      invariants: [report-routing.legacy-blocks-lowered]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentWiringGraphBuilder.fs
        member: DocumentWiringGraphBuilder.lowerPageDerive
      role: enforces
      invariants: [report-routing.legacy-blocks-lowered]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentWiringGraphBuilder.fs
        member: DocumentWiringGraphBuilder.lowerCardClicks
      role: enforces
      invariants: [report-routing.legacy-blocks-lowered]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/FlowLinkParser.fs
        member: FlowLinkParser.tryParseLink
      role: enforces
      invariants: [report-routing.single-wire-syntax]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/WiringGraph.fs
        member: WiringEdgeKind
      role: subject
      invariants: [report-routing.edges-classified-by-ports]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/ReportScopeWiringGraphTests.fs
        member: parse exposes wiring graph with report scope flow and card interior links
      role: enforces
      invariants: [report-routing.wiring-graph-populated-on-parse]
---

## Containers (merge into one document Graph at compile time)

| Concern | Legacy authoring |
|---------|------------------|
| Dashboard toolbar | `toolbar` + `filter` defs |
| Card filter chrome | `filters { … }` on card |
| Browse → detail | `filters host <host_card>` |
| Derived filters | `derive usage_date from period_start …` |
| Drill / navigation | `on click` (`set`, `focus`, `goto`) |

| Container | Typical edges |
|-----------|---------------|
| `report … flow` | Dashboard chrome, cross-card defaults |
| `page` / `tab` `flow` | Page-local host and navigation |
| `card … flow` | Module rows + slot filters (`presentation/card-interior/flow`) |

Row-moving **flow** edges at report scope are rare (the module graph stays in `.dashflow`).
Report `flow` is mostly **route** and **event**.

Now: the containers are the qualified blocks `data flow`, `placement flow`, `show flow`, `wire
flow`, `action flow` on report, page and card; filter placement is `filter -> report` /
`page.<id>` / `card.<id>` in `placement flow`, and the `chrome.*` targets belong to `show flow`
(`data/dataflow/qualified-flow-graph-kinds`, `presentation/placement/flow`); the module graph is
the flow unit `module flow <id>`.

## Node kinds (report scope)

| Node | Role |
|------|------|
| `filter` | Definition block; participates as endpoint |
| `chrome` | Toolbar or card filter panel (`dashboard`, `card <id>`, optional `host <id>`) |
| `card` | Layout target; host browse cards export filter values |
| `slot` | Diagram slot on a card (for cross-card references in later lint) |
| `phase` / `page` | Navigation targets for drill |

## Edge classification

| Producer | Consumer | `edgeKind` |
|----------|----------|------------|
| `filter` id | `chrome dashboard` or `[toolbar]` chrome | **route** |
| `filter` id | `chrome card <card_id>` | **route** |
| Host `card` filter value (browse) | Child card chrome / slot port | **route** |
| `filter` id | `filter` id (derive) | **route** |
| Slot / diagram click source | `filter` id (`set` target) | **event** |
| Slot / diagram click source | `phase` / `page` (`focus`, `goto`) | **event** |

Port names on chrome: `[toolbar]` on `chrome.dashboard`, `chrome.page.*`, or **`chrome.card.*`**
(card-local filter toolbar); optional `[card.<filterId>]` on `chrome.card.*`; `[panel]` on card
chrome is deprecated alias of `[toolbar]`.

## Authoring examples (target)

The examples below use the syntax at decision time; the current form — see
`data/dataflow/qualified-flow-graph-kinds` (block names) and `presentation/placement/flow`
(placement anchors `report` / `page.<id>` / `card.<id>`).

Dashboard toolbar (replaces the implicit `toolbar` list for **wiring**; layout/order may stay on
`toolbar` until lowered):

```text
report
  filter date usage_date on …
  filter field app_name on …

  flow
    usage_date -> [toolbar] chrome dashboard
    app_name -> [toolbar] chrome dashboard
  end flow

  toolbar
    usage_date
    app_name
  end toolbar
```

Card toolbar (local filters):

```text
card activity_5min as "Activity 5-min" {
  filter date activity_slot on …

  flow
    activity_slot -> [toolbar] chrome.card.activity_5min
  end flow

  filters
    layout [ activity_slot ]
  end filters
  …
}
```

Host browse (detail cards consume host chrome):

```text
page analytics_drill {
  flow
    events_browse.user_name -> host chrome card events_detail
    events_browse.app_name -> host chrome card events_detail
  end flow

  card events_browse …
  card events_detail …
    filters host events_browse
  end card
}
```

Derive as filter-to-filter route (metadata on `filter` blocks stays for grain/column):

```text
flow
  period_start -> usage_date
end flow
```

`derive … from … grain …` lowers to the same edge plus edge attributes copied from the legacy
block.

Click / drill (event edges; `action flow` on a card writes the reaction on a slot, `on <source> click`
writes the reaction on the card):

```text
card peak_concurrent_proxy {
  action flow
    heatmap [click.cell] -> [value] app_name
    __diagram__ [click] -> [users] card.detail.detail
  end action flow

  on cell click
    drill table drill
    set app_name from y
  end click
}
```

A click port is `click` (any surface — the generic `on click`), `click.diagram` (the slot's diagram as
a whole), `click.<element>` (a renderer's element word; a space is written with an underscore) and an
optional `.x | .y | .value` field. A click on a diagram as a whole needs no `set`; an element click
does, so a drill from an element is written as `on <element> click` with its `set`. An `action flow`
link into a slot is an event edge to that slot, the payload is the receiver's port; an `action flow`
link into a filter sets it (`SetFilterFromField`). `CardClickResolution.resolve` picks the reaction
from the slot outward: the slot's reaction for the surface, then the card's reaction for the surface,
then the generic `on click`.

## Legacy → links (migration)

| Legacy | Link form (report/page `flow`) |
|--------|--------------------------------|
| `toolbar` names only | `f -> [toolbar] chrome dashboard` per filter |
| `filters { f }` on card | `f -> [toolbar] chrome.card.<id>` |
| `filters host H` | host routes from card `H` to consumer card |
| `derive A from B …` | `B -> A` (+ attrs) |
| `on click set A from slot` | `slot [click…] -> [value] A` |
| `focus` / `goto entry` | event edge to `phase` / `page` node |
| `action flow` on a card | slot reaction `<slot> [click] -> [<payload>] <slot>` → event edge |

**Changed by the code (no separate decision).** Was: a lowering pass materializes legacy blocks
into route / event edges only when explicit links are absent. Now: `DocumentWiringGraphBuilder.build`
(src/DashSpec.Modeling.Parse/Document/DocumentWiringGraphBuilder.fs) lowers the legacy fields
unconditionally (`lowerDashboardToolbar`, `lowerPageToolbar`, `lowerPageDerive`,
`lowerCardFilterPanel`, `lowerCardHost`, `lowerCardClicks`), and link-derived routes are first
merged into the same fields by `ReportScopeFlowApplicator` / `ReportScopePlacementApplicator`
(`DashboardFilters`, page `ToolbarBoard`, `LocalFilters`, `FilterHostCardId` / `HostedFilters`);
`on click` effects are already event edges (`SetFilterFromField`, `FocusPhase`, `GotoPage`,
`DrillTableFromCell`).

**Clicks on the graph (changed by the code, no separate decision).** Was: only `on click` blocks
lowered into event edges, without click ports, and there was no typed origin of a click. Now: a click
is one event edge leaving the slot it is written on. `Click.fs` (`src/DashSpec.Modeling.Core/Click.fs`)
owns `ClickElementId`, `ClickSurface` (`Diagram | Element`), `ClickOrigin { Card; Slot; Surface }` and
`ClickPort`; `CardClickHandler` carries `Surface` and `Slot` (`None` — a card reaction, `Some slot` — a
slot reaction written by the card's `action flow`); `CardClickResolution.resolve` (`CardClickResolution.fs`)
selects the reaction from the slot outward; `CardInteriorFlowResolver.applyActionFlow` parses the card's
`action flow` click links (`<slot> [click] -> [<payload>] <slot>`, `[click.<field>] -> [value] <filter>`,
`card.<card>.<slot>` for another card) into slot reactions; `lowerCardClicks` writes `ClickPort`
(`click`, `click.diagram`, `click.<element>[.<field>]`) on the edges and lowers a drill to a `Slot ->
Slot` event edge whose receiver port is the payload. `FlowGraphLinkRules.inferRole` classifies a link
whose source port carries `click` as `Action` before looking at the target. Runtime: renderers build
`ClickOrigin` through `CardVizRenderContext.At` (`src/DashSpec.Viz/ClickSurfaces.cs`) and ask
`Answers` instead of naming a source string; `HeatmapCellContext.Origin` carries it to
`DashboardPageController.ResolveClickEffects`. Tests: `ClickGraphTests`, `ClickModelTests`,
`SourcedClickParseTests`, `CardClickBehaviourTests`.

Card interior legacy (`bind`, `input from`) remains in `presentation/card-interior/flow`.

## Follow-up

- Tab embed filter inheritance (`language/document/tab-modules`): optional explicit route edges
  from the parent tab instead of implicit soak only.
- Authoring guide section pointing here.

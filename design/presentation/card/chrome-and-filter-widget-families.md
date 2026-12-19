---
type: ADR
schema_version: 2
title: "Card chrome and filter widget families"
description: >-
  Declarative card controls (view switch, export, …) and pluggable filter widgets: a plugin
  owns the block keyword, its schema and the UI; filter semantics and SQL compile stay in Core.
status: accepted
implementation: >-
  Verified at migration. Present: IDashSpecContributorRegistry.AddExtensionBlock,
  FilterWidgetContributorDescriptor, CardChromeContributorDescriptor, ICardViewState,
  DashSpecActionOutcomeKind, IDashSpecActionHandler, CardViewSwitchApplier,
  CardDiagramResolver, the CardExtensionChrome component, the plugin with id `card_views`
  (block `views`, action `switch_view`). Drift: ExtensionChromeRenderer and
  IFilterWidgetRenderer are not in the code — chrome is rendered by the CardExtensionChrome
  component used from DashboardCardView, and widgets are resolved through
  FilterWidgetRegistry (an IFilterWidgetComponentResolver) that lives in
  DashSpec.Composition, not Host; the pieces the decision calls "Host" now live in
  DashSpec.Surface.Blazor. Not verified: the lint warning for an unknown widget and the
  fallback to the family default.
language: en-US
tags: [dashspec, adr, presentation, card, chrome, filter-widget]

dod:
  domain: presentation
  object: card
  decision: chrome-and-filter-widget-families

boundaries:
  why: >-
    Extension plugins could declare blocks (`buttons`) and action handlers, but Host chrome
    was hardcoded. `widget = …` of a filter was parsed in Core while the UI lived in Host
    components. Need: declarative controls on cards (view switch, export, …) and pluggable
    filter widgets — without moving filter semantics or SQL compile to plugins.
  when: >-
    Applies to card chrome contributed by extension plugins (block keywords `views`,
    `buttons`) and to the UI of filter widgets. Filter grammar, SQL, bind and compile are not
    moved to plugins.
  where:
    include:
      - src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
      - src/DashSpec.Abstractions/Plugins/ICardViewState.cs
      - src/DashSpec.Abstractions/Plugins/DashSpecActionHandling.cs
      - src/DashSpec.Execution.Runtime/CardViewSwitchApplier.cs
      - src/DashSpec.Execution.Runtime/CardDiagramResolver.cs
      - src/DashSpec.Composition/Plugins/FilterWidgetRegistry.cs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/CardExtensionChrome.razor
      - plugins/DashSpec.Plugin.ViewSwitch/**
      - tests/DashSpec.Core.Tests/CardViewSwitchApplierTests.cs
    exclude: []

decision:
  what: >-
    Two contributor families. Card chrome family: the extension block keyword (`views`,
    `buttons`) is registered by a plugin via `AddExtensionBlock`; block schema and lint belong
    to the plugin descriptor; chrome UI is rendered by the Host component that maps the keyword
    to a render kind (`buttons`, `view_switch`); state and actions are `IDashSpecActionHandler`
    plus the optional `ICardViewState` (Abstractions). The `switch_view` action sets the
    card-local view id, the Host re-renders the card with the diagram preset of the active
    `view`, and `CardViewSwitchApplier` swaps the `diagram` preset id before
    `CardDiagramResolver`. Filter widget family: the `filter field … widget …` grammar and the
    SQL / bind / compile stay in Core (unchanged); the widget id registry is the Abstractions
    descriptor plus the Host `FilterWidgetRegistry`; widget UI is a Host renderer (built-in,
    with an optional plugin follow-up). Built-in widgets v1: `combobox`, `select`, `day`,
    `range`, `top`, `chips`. An unknown widget is a lint warning; the runtime falls back to the
    family default (`combobox` / `range`). Action outcome `DashSpecActionOutcomeKind.RefreshCard`:
    the handler returns a card id and the page controller re-renders that single card.
  trade_off: ""

alternatives:
  - id: plugin-owned-filter-sql
    option: Plugin-owned filter SQL.
    why: >-
      Rejected by the plugin families and microkernel host decision
      (plugins/plugin-kernel/families-and-microkernel-host).
  - id: plugin-blazor-in-abstractions
    option: Plugin Blazor in Abstractions.
    why: >-
      Abstractions must stay UI-free.
  - id: chrome-without-block-keyword
    option: Arbitrary chrome without a block keyword.
    why: >-
      No discoverability.

invariants:
  - id: card-chrome.keyword-registered-by-plugin
    rule: >-
      Chrome UI is rendered only for a block keyword that a plugin registered through
      `AddExtensionBlock`; the block schema and its lint belong to the plugin descriptor.
    enforcement: manual
  - id: card-chrome.abstractions-stay-ui-free
    rule: >-
      Card state and actions cross the plugin boundary only as `IDashSpecActionHandler` and the
      optional `ICardViewState`; no plugin Blazor in Abstractions.
    enforcement: manual
  - id: card-chrome.switch-view-swaps-diagram-preset
    rule: >-
      `switch_view` sets the card-local view id; `CardViewSwitchApplier` swaps the `diagram`
      preset id of the active view before `CardDiagramResolver`.
    enforcement: test
  - id: card-chrome.refresh-card-outcome
    rule: >-
      `DashSpecActionOutcomeKind.RefreshCard` carries a card id and re-renders only that card.
    enforcement: manual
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

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
        member: IDashSpecContributorRegistry.AddExtensionBlock
      role: enforces
      invariants: [card-chrome.keyword-registered-by-plugin]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Dashboard/CardExtensionChrome.razor
        member: CardExtensionChrome
      role: subject
      invariants: [card-chrome.keyword-registered-by-plugin]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.ViewSwitch/ViewSwitchDashSpecPlugin.cs
        member: ViewSwitchDashSpecPlugin
      role: subject
      invariants: [card-chrome.keyword-registered-by-plugin]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardViewSwitchApplier.cs
        member: CardViewSwitchApplier
      role: enforces
      invariants: [card-chrome.switch-view-swaps-diagram-preset]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardDiagramResolver.cs
        member: CardDiagramResolver
      role: subject
      invariants: [card-chrome.switch-view-swaps-diagram-preset]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardViewSwitchApplierTests.cs
        member: Apply_swaps_diagram_preset_for_active_view
      role: enforces
      invariants: [card-chrome.switch-view-swaps-diagram-preset]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/ICardViewState.cs
        member: ICardViewState
      role: subject
      invariants: [card-chrome.abstractions-stay-ui-free]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/DashSpecActionHandling.cs
        member: DashSpecActionOutcomeKind
      role: subject
      invariants:
        - card-chrome.abstractions-stay-ui-free
        - card-chrome.refresh-card-outcome
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/FilterWidgetRegistry.cs
        member: FilterWidgetRegistry
      role: enforces
      invariants: [filter-widget.semantics-stay-in-core]
---

## Syntax: the `views` block

```text
views {
  default = heatmap
  view line { label = "Линия"; diagram = demo_peak_concurrent_line }
  view heatmap { label = "Heatmap"; diagram = demo_peak_concurrent_heatmap }
}
```

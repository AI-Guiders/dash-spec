---
type: ADR
schema_version: 2
title: "Card chrome is a plugin contributor family"
description: >-
  Declarative card controls (view switch, export, …): a plugin registers the block keyword, its
  schema and its lint; chrome UI is rendered by the host component for the registered keyword;
  state and actions cross the plugin boundary only as an action handler and a card view state.
status: accepted
implementation: >-
  Verified at migration. Present: IDashSpecContributorRegistry.AddExtensionBlock,
  CardChromeContributorDescriptor, ICardViewState, DashSpecActionOutcomeKind, IDashSpecActionHandler,
  CardViewSwitchApplier, CardDiagramResolver, the CardExtensionChrome component, the plugin with id
  `card_views` (block `views`, action `switch_view`). Drift: ExtensionChromeRenderer is not in the
  code — chrome is rendered by the CardExtensionChrome component used from DashboardCardView; the
  pieces the decision calls "Host" now live in DashSpec.Surface.Blazor.
language: en-US
tags: [dashspec, adr, presentation, card, chrome]

dod:
  domain: presentation
  object: card
  decision: chrome-contributor-family

boundaries:
  why: >-
    Extension plugins could declare blocks (`buttons`) and action handlers, but Host chrome
    was hardcoded. Need: declarative controls on cards (view switch, export, …).
  when: >-
    Applies to card chrome contributed by extension plugins (block keywords `views`, `buttons`).
  where:
    include:
      - src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
      - src/DashSpec.Abstractions/Plugins/ICardViewState.cs
      - src/DashSpec.Abstractions/Plugins/DashSpecActionHandling.cs
      - src/DashSpec.Execution.Runtime/CardViewSwitchApplier.cs
      - src/DashSpec.Execution.Runtime/CardDiagramResolver.cs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/CardExtensionChrome.razor
      - plugins/DashSpec.Plugin.ViewSwitch/**
      - tests/DashSpec.Core.Tests/CardViewSwitchApplierTests.cs
    exclude: []

decision:
  what: >-
    Card chrome family: the extension block keyword (`views`, `buttons`) is registered by a plugin
    via `AddExtensionBlock`; block schema and lint belong to the plugin descriptor; chrome UI is
    rendered by the Host component that maps the keyword to a render kind (`buttons`,
    `view_switch`); state and actions are `IDashSpecActionHandler` plus the optional
    `ICardViewState` (Abstractions). The `switch_view` action sets the card-local view id, the
    Host re-renders the card with the diagram preset of the active `view`, and
    `CardViewSwitchApplier` swaps the `diagram` preset id before `CardDiagramResolver`. Action
    outcome `DashSpecActionOutcomeKind.RefreshCard`: the handler returns a card id and the page
    controller re-renders that single card.
  trade_off: ""

alternatives:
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

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: plugins/plugin-kernel/families-and-microkernel-host
    kind: constrains
  - target: presentation/filter/widget-contributor-family
    kind: complements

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
---

## Syntax: the `views` block

```text
views {
  default = heatmap
  view line { label = "Линия"; diagram = demo_peak_concurrent_line }
  view heatmap { label = "Heatmap"; diagram = demo_peak_concurrent_heatmap }
}
```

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
  Current state. Present: IDashSpecContributorRegistry.AddExtensionBlock,
  CardChromeContributorDescriptor (registered through AddCardChrome: block keyword →
  CardChromeRenderKind.Buttons | ViewSwitch, optional ActionId), ICardViewState,
  DashSpecActionOutcomeKind, IDashSpecActionHandler, CardViewSwitchApplier, CardDiagramResolver,
  and the CardExtensionChrome component (used from DashboardCardView; it renders only the blocks
  whose keyword has a card chrome descriptor and takes the control from the render stack through
  DynamicComponent). The block keyword `views` with the action `switch_view` is registered by the
  builtin plugin `card_views` (src/DashSpec.Composition/Plugins/Builtins/CardViewsBuiltinPlugin.cs,
  registered in ViewerPluginBootstrap) and by the plugin of the same id in
  plugins/DashSpec.Plugin.ViewSwitch. ExtensionChromeRenderer is not in the code; the pieces the
  decision calls "Host" live in DashSpec.Surface.Blazor. `RefreshCard` is handled in
  `DashboardPageController.ExecuteCardActionAsync` (RefreshSingleCardAsync); the `invoke` effect
  of `on click` runs the handler without acting on the outcome. The extension block descriptor
  carries the allowed scopes and property names; no lint from it was found (only the `action`
  property is checked against the known action handlers, `CardParser.validateExtensionBlock`).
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
      - src/DashSpec.Composition/Plugins/Builtins/CardViewsBuiltinPlugin.cs
      - src/DashSpec.Composition/Plugins/ViewerPluginBootstrap.cs
      - plugins/DashSpec.Plugin.ViewSwitch/**
      - tests/DashSpec.Core.Tests/CardViewSwitchApplierTests.cs
    exclude: []

decision:
  what: >-
    Card chrome family: the extension block keyword (`views`, `buttons`) is registered by a plugin
    via `AddExtensionBlock` (allowed scopes and property names); block schema and lint belong to
    the plugin descriptor; the mapping of the keyword to a render kind
    (`CardChromeRenderKind.Buttons`, `ViewSwitch`) is a separate registration — `AddCardChrome`
    with a `CardChromeContributorDescriptor`; chrome UI is rendered by the Host component
    (`CardExtensionChrome`) only for the blocks whose keyword has such a descriptor, the control
    itself comes from the render stack; state and actions are `IDashSpecActionHandler` plus the
    optional `ICardViewState` (Abstractions). The `switch_view` action sets the card-local view id,
    the Host re-renders the card with the diagram preset of the active `view`, and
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
      `AddExtensionBlock` and mapped to a render kind through `AddCardChrome`; the block schema
      and its lint belong to the plugin descriptor.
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

Now: the block form without braces — `views … end views` with a nested block per view named by
the view id (test `Parse_card_views_extension_block_when_keyword_enabled`,
tests/DashSpec.Core.Tests/PluginFamilyParseTests.cs).

```text
views
  default = heatmap
  line
    label = "Линия"
    diagram = demo_peak_concurrent_line
  end line
  heatmap
    label = "Heatmap"
    diagram = demo_peak_concurrent_heatmap
  end heatmap
end views
```

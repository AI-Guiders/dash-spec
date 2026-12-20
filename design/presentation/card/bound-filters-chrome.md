---
type: ADR
schema_version: 2
title: "Card chrome bound_filters: hidden, toolbar_only or chips"
description: >-
  `chrome { bound_filters = hidden | toolbar_only | chips }` on a card says whether the filters
  bound to the card repeat as chips; the default is `chips`.
status: accepted
implementation: >-
  Current state. Implemented: `bound_filters` is parsed in `CardChromeParser.parse`
  (src/DashSpec.Modeling.Parse/Card/CardChromeParser.fs): `chips` (default), `hidden`,
  `toolbar_only` (also spelled `toolbar-only`, `toolbaronly`); the value is
  `CardChromeDefinition.BoundFilters` (src/DashSpec.Modeling.Parse/Card/CardTypes.fs) and is read
  by `DashboardPageController.DashboardBoundForCard`: `hidden` and `toolbar_only` give the card
  no chips, `chips` gives the bound dashboard filters that are not already in the toolbar (the two
  suppressing values are not distinguished there). Used in the stdlib
  (src/DashSpec.Execution.Core/stdlib/monitoring/self_monitoring.ds). No parse test for
  `bound_filters` or its default was found (DisplayResolutionTests only builds the model with
  `CardBoundFilterChrome.Hidden` directly).
language: en-US
tags: [dashspec, adr, presentation, card, chrome]

dod:
  domain: presentation
  object: card
  decision: bound-filters-chrome

boundaries:
  why: >-
    Stakeholder UX exposed a DSL gap: duplicate filter chips on cards.
  when: >-
    Applies to the authoring surface of card chrome.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Card/CardTypes.fs
      - src/DashSpec.Modeling.Parse/Card/CardChromeParser.fs
    exclude: []

decision:
  what: >-
    Card chrome: `chrome { bound_filters = hidden | toolbar_only | chips }`, default `chips`;
    `hidden` / `toolbar_only` suppress scope chips when the filter is in the toolbar.
  trade_off: ""

alternatives: []

invariants:
  - id: card-chrome.bound-filters-default-chips
    rule: >-
      `chrome.bound_filters` takes `hidden`, `toolbar_only` or `chips`; the default is `chips`.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/card/display-vocabulary-no-as
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardTypes.fs
        member: CardChromeDefinition
      role: subject
      invariants: [card-chrome.bound-filters-default-chips]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardChromeParser.fs
        member: CardChromeParser
      role: enforces
      invariants: [card-chrome.bound-filters-default-chips]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
        member: DashboardPageController.DashboardBoundForCard
      role: subject
      invariants: [card-chrome.bound-filters-default-chips]
---

## Syntax: card chrome

```text
card x
  chrome
    bound_filters = hidden | toolbar_only | chips
  end chrome
end card
```

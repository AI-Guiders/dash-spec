---
type: ADR
schema_version: 2
title: "Card chrome bound_filters: hidden, toolbar_only or chips"
description: >-
  `chrome { bound_filters = hidden | toolbar_only | chips }` on a card says whether the filters
  bound to the card repeat as chips; the default is `chips`.
status: accepted
implementation: >-
  Verified at migration. Present: CardChromeDefinition
  (src/DashSpec.Modeling.Parse/Card/CardTypes.fs), CardChromeParser (`bound_filters`). No test was
  found for the `bound_filters` default.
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
---

## Syntax: card chrome

```text
card x
  chrome
    bound_filters = hidden | toolbar_only | chips
  end chrome
```

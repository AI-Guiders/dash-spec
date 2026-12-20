---
type: ADR
schema_version: 2
title: "Card fold chrome (BI viewport)"
description: >-
  A card can collapse to its titlebar (chevron + title) to free vertical space; folding is presentation-only
  session state, with an optional report policy that keeps one card expanded.
status: accepted
implementation: >-
  Current state. v1: card body fold. Implemented: parsing in `CardChromeParser.parse` /
  `CardsChromeParser.parse` (both in src/DashSpec.Modeling.Parse/Card/CardChromeParser.fs;
  `CardFoldMode`, `CardsChromeDefinition`); `fold` also accepts `titlebar` as an alias of
  `independent`, the report policy also accepts `focus-single` and `focus`. Runtime: session state
  `CardFoldState : ICardFoldState` (Toggle applies `CardsFoldPolicy.FocusSingle`; Clear runs on
  every dashboard state init), toggle via `DashboardPageController.ToggleCardBodyFold` (no
  `ApplyFilters`, no `Card.Loading`); while folded the head toolbar, head meta and body are not
  rendered (`DashboardCardView.razor`); `.card--folded` style in the Radzen stack. The action
  name `ToggleCardFold` is not in the tree. One parse test: `CardFoldChromeTests`
  (`Parse_card_chrome_fold_independent`); no test found for the `cards chrome` policy or the
  runtime.
language: en-US
tags: [dashspec, adr, presentation]

dod:
  domain: presentation
  object: card
  decision: fold-chrome

boundaries:
  why: >-
    Dense BI pages stack heavy cards (heatmap + drill). Authors need to free vertical space without
    tabs/phases — collapse card body to titlebar or focus one card (expand lower, collapse upper).
  when: >-
    Applies to the card body fold (v1) and to the optional report policy. Non-goal v1: hiding only the `drill`
    row while keeping the heatmap — that uses a future `chrome` on slot or `layout` hint, not a separate card
    fold.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Card/CardChromeParser.fs
      - src/DashSpec.Modeling.Parse/Card/CardTypes.fs
      - src/DashSpec.Surface.Blazor/Services/Presentation/CardFoldState.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/ICardFoldState.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardCardView.razor
      - plugins/stack/DashSpec.Stack.Radzen/wwwroot/css/parts/cards.css
      - tests/DashSpec.Core.Tests/CardFoldChromeTests.cs
    exclude: []

decision:
  what: >-
    Report policy (optional v1): `cards chrome { fold = focus_single | focus | none }` — `none` (default): the
    report does not coordinate cards, each `independent` card toggles on its own; `focus_single`: expanding a
    foldable card collapses other foldable cards on the page. Per card: `chrome { fold = independent | none }`
    — `none`: no fold control (default); `independent`: titlebar chevron toggles this card body (interior
    grid). Per-card `fold = independent` does not imply `focus_single`. Fold collapses to titlebar only
    (chevron + title): interior grid, viz, card-head toolbar (local filters, viz actions, export) and head
    meta are hidden. Runtime: state is session (`ICardFoldState`), cleared on spec reload; collapse/expand is
    presentation only — no `ApplyFilters`, no `Card.Loading`.
  trade_off: ""

alternatives: []

invariants:
  - id: fold-chrome.collapse-is-titlebar-only
    rule: >-
      Fold collapses the card to titlebar only (chevron + title); interior grid, viz, card-head toolbar and
      head meta are hidden.
    enforcement: manual
  - id: fold-chrome.presentation-only-no-rerun
    rule: >-
      Collapse/expand is presentation only: no `ApplyFilters`, no `Card.Loading`.
    enforcement: manual
  - id: fold-chrome.session-state-cleared-on-reload
    rule: >-
      Fold state is session state (`ICardFoldState`), cleared on spec reload.
    enforcement: manual
  - id: fold-chrome.independent-does-not-imply-focus-single
    rule: >-
      Per-card `fold = independent` does not imply `focus_single`; the policy is set on the report.
    enforcement: manual
  - id: fold-chrome.focus-single-collapses-others
    rule: >-
      Under `focus_single`, expanding a foldable card collapses other foldable cards on the page.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/card-interior/multi-slot
    kind: complements
  - target: presentation/card/chrome-contributor-family
    kind: complements
  - target: presentation/card-click/bounded-interactions
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardChromeParser.fs
        member: CardChromeParser.parse
      role: enforces
      invariants: [fold-chrome.independent-does-not-imply-focus-single]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardChromeParser.fs
        member: CardsChromeParser.parse
      role: enforces
      invariants: [fold-chrome.focus-single-collapses-others]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardTypes.fs
        member: CardFoldMode
      role: subject
      invariants: [fold-chrome.independent-does-not-imply-focus-single]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardTypes.fs
        member: CardsChromeDefinition
      role: subject
      invariants: [fold-chrome.focus-single-collapses-others]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/ICardFoldState.cs
        member: ICardFoldState
      role: enforces
      invariants: [fold-chrome.session-state-cleared-on-reload]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/CardFoldState.cs
        member: CardFoldState.Toggle
      role: enforces
      invariants:
        - fold-chrome.focus-single-collapses-others
        - fold-chrome.session-state-cleared-on-reload
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/CardFoldState.cs
        member: CardFoldState.Clear
      role: enforces
      invariants: [fold-chrome.session-state-cleared-on-reload]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
        member: ToggleCardBodyFold
      role: enforces
      invariants: [fold-chrome.presentation-only-no-rerun]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardCardView.razor
        member: DashboardCardView
      role: enforces
      invariants: [fold-chrome.collapse-is-titlebar-only]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardFoldChromeTests.cs
        member: Parse_card_chrome_fold_independent
      role: subject
      invariants: [fold-chrome.independent-does-not-imply-focus-single]
---

## Report policy (optional v1)

```text
report
  cards chrome
    fold = focus_single | focus | none
  end chrome
end report
```

## Per card

```text
card peak as "…"
  chrome
    fold = independent | none
  end chrome
end card
```

## Example (demo overview)

```text
cards chrome
  fold = focus_single
end chrome
```

The block closes with `end chrome` and sits inside `report` (`CardsChromeParser.parse` in
src/DashSpec.Modeling.Parse/Card/CardChromeParser.fs; `cards` is a child keyword of the report
block, GrammarGraphContainerRules.fs).

```text
card peak_concurrent_proxy …
  chrome
    fold = independent
  end chrome
```

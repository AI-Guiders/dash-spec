---
type: ADR
schema_version: 2
title: "End blocks, page toolbar, filter derive, presentation scale"
description: >-
  Five additions to the authoring surface: labeled `end <kind>` closers for containers, the
  page `toolbar` line, `derive` for filters, card `chrome.bound_filters`, and diagram
  scale and color properties.
status: accepted
implementation: >-
  Verified at migration. Present: BlockSyntax (F#), PageToolbarResolver, CardChromeDefinition
  and FilterDeriveDefinition, DeriveToolbarExpander, CardChromeParser (`bound_filters`),
  `y_max`, `color_mode`, `valueAxisMax`. Drift: the pieces the decision assigns to "Core" now
  live in DashSpec.Modeling.Parse (F#) and DashSpec.Execution.Runtime, and the "Host" pieces
  in DashSpec.Surface.Blazor; `demo-stakeholder.dashspec` (the pilot spec migrated to the end
  syntax) is not in the tree. Parse tests exist for the end syntax and for the page toolbar
  with `derive`; no test was found for the `bound_filters` default or for the presentation
  scale properties.
language: en-US
tags: [dashspec, adr, language, block-grammar, syntax]

dod:
  domain: language
  object: block-grammar
  decision: end-blocks-page-toolbar

boundaries:
  why: >-
    Stakeholder UX exposed DSL gaps: toolbar filters visible on pages that do not bind them,
    nested `{}` hard to read, utilization chart scale/colors wrong, duplicate filter chips on
    cards.
  when: >-
    Applies to the authoring surface of containers, pages, filters, card chrome and diagram
    presentation. Legacy `{ … }` blocks stay valid; the id in `end <kind> <id>` is optional.
  where:
    include:
      - src/DashSpec.Modeling.Parse/BlockSyntax.fs
      - src/DashSpec.Modeling.Parse/Card/CardTypes.fs
      - src/DashSpec.Modeling.Parse/Card/CardChromeParser.fs
      - src/DashSpec.Execution.Runtime/PageToolbarResolver.cs
      - src/DashSpec.Execution.Runtime/DeriveToolbarExpander.cs
      - src/DashSpec.Execution.Runtime/ChartChromeProperties.cs
      - src/DashSpec.Execution.Runtime/ChartColorResolver.cs
      - src/DashSpec.Execution.Runtime/ChartPresentation.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
      - tests/DashSpec.Core.Tests/EndSyntaxTests.cs
    exclude: []

decision:
  what: >-
    Five decisions in one record. (1) Block syntax: containers close with a labeled
    `end <kind>`, not a bare `end`; the id is optional (`end card peak_by_app`). Kinds: `tab`,
    `dashboard`, `report`, `standalone`, `filters`, `page`, `phase`, `card`, `click`
    (`on click` … `end click`), `chrome`, `runtime`, `configuration`, `wiring`, `chrome`
    (toolbar chrome). Legacy `{ … }` remains valid. (2) Page toolbar:
    `page <id>` → `toolbar <filter>, …`; Host shows only the filters listed on the active page
    (intersected with card bindings). (3) Filter derive: `derive <filter> from <source> grain
    <grain>`; on page enter Host sets the derived filter to the period bounds of the source and
    the grain. (4) Card chrome: `chrome { bound_filters = hidden | toolbar_only | chips }`,
    default `chips`; `hidden` / `toolbar_only` suppress scope chips when the filter is in the
    toolbar. (5) Presentation: `.dashpresentation` / diagram get `y_max`,
    `color_mode = single`, `default`, `colors`.
  trade_off: ""

alternatives: []

invariants:
  - id: end-blocks.containers-close-with-labeled-end
    rule: >-
      Containers close with a labeled `end <kind>`; the id in the closer is optional.
    enforcement: test
  - id: end-blocks.braces-stay-valid
    rule: >-
      Legacy `{ … }` blocks remain valid.
    enforcement: manual
  - id: page-toolbar.declared-on-page
    rule: >-
      A page lists its toolbar filters with `toolbar <filter>, …` inside the `page` block.
    enforcement: test
  - id: page-toolbar.scoped-to-active-page
    rule: >-
      Host shows only the filters listed on the active page, intersected with card bindings.
    enforcement: manual
  - id: filter-derive.grammar
    rule: >-
      `derive <filter> from <source> grain <grain>` is part of the page block.
    enforcement: test
  - id: filter-derive.set-on-page-enter
    rule: >-
      On page enter Host sets the derived filter to the period bounds of the source filter and
      the grain.
    enforcement: manual
  - id: card-chrome.bound-filters-default-chips
    rule: >-
      `chrome.bound_filters` takes `hidden`, `toolbar_only` or `chips`; the default is `chips`.
    enforcement: manual
  - id: presentation.scale-and-color-properties
    rule: >-
      `.dashpresentation` and the diagram block accept `y_max`, `color_mode = single`,
      `default` and `colors`.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/card/display-vocabulary-no-as
    kind: complements
  - target: presentation/layout/module-scope
    kind: complements
  - target: presentation/layout/toolbar-ref-and-layout-board
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/BlockSyntax.fs
        member: BlockSyntax
      role: enforces
      invariants:
        - end-blocks.containers-close-with-labeled-end
        - end-blocks.braces-stay-valid
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/EndSyntaxTests.cs
        member: Parse_end_card_and_page_scoped_layout
      role: enforces
      invariants: [end-blocks.containers-close-with-labeled-end]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/EndSyntaxTests.cs
        member: Parse_page_toolbar_and_derive
      role: enforces
      invariants:
        - page-toolbar.declared-on-page
        - filter-derive.grammar
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/PageToolbarResolver.cs
        member: PageToolbarResolver
      role: enforces
      invariants: [page-toolbar.scoped-to-active-page]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DeriveToolbarExpander.cs
        member: DeriveToolbarExpander
      role: enforces
      invariants: [filter-derive.set-on-page-enter]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardTypes.fs
        member: FilterDeriveDefinition
      role: subject
      invariants: [filter-derive.grammar]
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
        file: src/DashSpec.Execution.Runtime/ChartChromeProperties.cs
        member: y_max
      role: enforces
      invariants: [presentation.scale-and-color-properties]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartColorResolver.cs
        member: color_mode
      role: subject
      invariants: [presentation.scale-and-color-properties]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartPresentation.cs
        member: valueAxisMax
      role: subject
      invariants: [presentation.scale-and-color-properties]
---

## Syntax

### 1. Block syntax: `end <kind>` (required for containers)

```text
page peak_util
  card peak_by_app
    title = "…"
    …
  end card
end page
```

Optional id: `end card peak_by_app`.

### 2. Page toolbar

```text
page peak_util
  toolbar period_grain, period_start, app_name
```

### 3. Filter derive

```text
page multi_app
  derive usage_date from period_start grain period_grain
```

### 4. Card chrome

```text
card x
  chrome
    bound_filters = hidden | toolbar_only | chips
  end chrome
```

---
type: ADR
schema_version: 2
title: "A page lists its toolbar filters in a page flow block"
description: >-
  Inside the `page` block, a flow block lists the filters the page shows (`placement flow`:
  `<filter> -> page.<id>`; legacy `show flow`: `<filter> -> [toolbar] chrome.page.<id>`); the surface
  shows the toolbar filters of the active page, intersected with card bindings.
status: accepted
implementation: >-
  Verified against the code. The inline line `toolbar <filter>, …` on a page is removed — a parse
  error that points to the page show flow (DocumentProjector.parsePageBlock). A filter routed to
  `chrome.page.<id>` (show flow) or `page.<id>` (placement flow) is appended to the page toolbar board
  (ReportScopeFlowApplicator.applyToolbarToPage, presentation/placement/flow); the piece the decision
  assigns to "Host" lives in DashSpec.Surface.Blazor (DashboardPageController) on top of
  PageToolbarResolver and ToolbarFilterVisibility (DashSpec.Execution.Runtime). Tests:
  Parse_page_toolbar_and_derive (page show flow -> page.ToolbarBoard),
  Page_toolbar_chart_top_visible_not_on_card_local_filters (visibility).
language: en-US
tags: [dashspec, adr, presentation, filter]

dod:
  domain: presentation
  object: filter
  decision: page-toolbar-line

boundaries:
  why: >-
    Stakeholder UX exposed a DSL gap: toolbar filters visible on pages that do not bind them.
  when: >-
    Applies to the authoring surface of pages.
  where:
    include:
      - src/DashSpec.Execution.Runtime/PageToolbarResolver.cs
      - src/DashSpec.Execution.Runtime/ToolbarFilterVisibility.cs
      - src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
      - src/DashSpec.Modeling.Parse/Document/ReportScopeFlowApplicator.fs
      - src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
      - tests/DashSpec.Core.Tests/EndSyntaxTests.cs
      - tests/DashSpec.Core.Tests/ToolbarFilterVisibilityTests.cs
    exclude: []

decision:
  what: >-
    Page toolbar: a page lists its toolbar filters with a flow block inside the `page` block —
    `placement flow` (`<filter> -> page.<id>`, presentation/placement/flow) or the legacy
    `show flow` (`<filter> -> [toolbar] chrome.page.<id>`); the inline line `toolbar <filter>, …` on a
    page is a parse error. The surface shows the toolbar filters of the active page (the dashboard
    toolbar filters plus the filters routed to the page), intersected with the filters bound to the
    cards of the active page.
  trade_off: ""

alternatives: []

invariants:
  - id: page-toolbar.declared-on-page
    rule: >-
      A page lists its toolbar filters with a flow block inside the `page` block: `placement flow`
      (`<filter> -> page.<id>`) or legacy `show flow` (`<filter> -> [toolbar] chrome.page.<id>`).
    enforcement: test
  - id: page-toolbar.scoped-to-active-page
    rule: >-
      The surface shows the toolbar filters of the active page (dashboard toolbar filters plus the
      filters routed to the page toolbar), intersected with the filters bound to the cards of the
      active page.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/layout/module-scope
    kind: complements
  - target: presentation/layout/toolbar-ref-and-layout-board
    kind: complements
  - target: presentation/filter/derive-from-source-grain
    kind: complements
  - target: presentation/placement/flow
    kind: extends
  - target: presentation/filter/scopes-and-toolbar-grouping
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/EndSyntaxTests.cs
        member: Parse_page_toolbar_and_derive
      role: enforces
      invariants: [page-toolbar.declared-on-page]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
        member: parsePageBlock
      role: enforces
      invariants: [page-toolbar.declared-on-page]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportScopeFlowApplicator.fs
        member: applyToolbarToPage
      role: enforces
      invariants: [page-toolbar.declared-on-page]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ToolbarFilterVisibilityTests.cs
        member: Page_toolbar_chart_top_visible_not_on_card_local_filters
      role: enforces
      invariants: [page-toolbar.scoped-to-active-page]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ToolbarFilterVisibility.cs
        member: ToolbarFilterVisibility.ResolveVisibleFilters
      role: enforces
      invariants: [page-toolbar.scoped-to-active-page]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/PageToolbarResolver.cs
        member: PageToolbarResolver
      role: subject
      invariants: [page-toolbar.scoped-to-active-page]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
        member: DashboardPageController
      role: subject
      invariants: [page-toolbar.scoped-to-active-page]
---

## Syntax: the page toolbar

The example below uses the syntax at decision time; the current form — see
`presentation/placement/flow`. Now: the inline line `toolbar <filter>, …` on a page is a parse error;
a filter is routed to the page toolbar by a flow block inside the `page` block.

```text
page peak_util
  toolbar period_grain, period_start, app_name
```

Current form (the `show flow` part is the test `Parse_page_toolbar_and_derive`,
`tests/DashSpec.Core.Tests/EndSyntaxTests.cs`):

```text
page p
  show flow
    usage_date -> [toolbar] chrome.page.p
    period_start -> [toolbar] chrome.page.p
  end show flow
  …
end page
```

`placement flow` takes the same links with the short anchor `page.<id>` (`<filter> -> page.<id>`,
`ReportScopePlacementApplicator`); the placement-flow test covers the targets `report` and
`card.<id>` (`tests/DashSpec.Modeling.Parse.Tests/ReportScopePlacementTests.fs`).

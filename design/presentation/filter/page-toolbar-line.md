---
type: ADR
schema_version: 2
title: "A page lists its toolbar filters on a toolbar line"
description: >-
  Inside the `page` block, `toolbar <filter>, …` lists the filters the page shows; the host shows
  only the filters listed on the active page, intersected with card bindings.
status: accepted
implementation: >-
  Verified at migration. Present: PageToolbarResolver (src/DashSpec.Execution.Runtime); the page
  toolbar with `derive` is covered by the parse test `Parse_page_toolbar_and_derive`. Drift: the
  piece the decision assigns to "Host" now lives in DashSpec.Surface.Blazor.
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
    exclude: []

decision:
  what: >-
    Page toolbar: `page <id>` → `toolbar <filter>, …`; Host shows only the filters listed on the
    active page (intersected with card bindings).
  trade_off: ""

alternatives: []

invariants:
  - id: page-toolbar.declared-on-page
    rule: >-
      A page lists its toolbar filters with `toolbar <filter>, …` inside the `page` block.
    enforcement: test
  - id: page-toolbar.scoped-to-active-page
    rule: >-
      Host shows only the filters listed on the active page, intersected with card bindings.
    enforcement: manual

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
        file: src/DashSpec.Execution.Runtime/PageToolbarResolver.cs
        member: PageToolbarResolver
      role: enforces
      invariants: [page-toolbar.scoped-to-active-page]
---

## Syntax: the page toolbar

```text
page peak_util
  toolbar period_grain, period_start, app_name
```

---
type: ADR
schema_version: 2
title: "Filter derive: a filter follows a source filter for a grain"
description: >-
  `derive <filter> from <source> grain <grain>` in the page block: on page enter the host sets the
  derived filter to the period bounds of the source filter and the grain.
status: accepted
implementation: >-
  Verified at migration. Present: FilterDeriveDefinition
  (src/DashSpec.Modeling.Parse/Card/CardTypes.fs), DeriveToolbarExpander
  (src/DashSpec.Execution.Runtime); the grammar is covered by the parse test
  `Parse_page_toolbar_and_derive`. Drift: the piece the decision assigns to "Host" now lives in
  DashSpec.Surface.Blazor.
language: en-US
tags: [dashspec, adr, presentation, filter]

dod:
  domain: presentation
  object: filter
  decision: derive-from-source-grain

boundaries:
  why: >-
    The source decision lists no separate gap for `derive`; this field restates the decision: a
    page filter has to take the period bounds of a source filter for a grain when the reader
    enters the page.
  when: >-
    Applies to the authoring surface of filters on a page.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Card/CardTypes.fs
      - src/DashSpec.Execution.Runtime/DeriveToolbarExpander.cs
    exclude: []

decision:
  what: >-
    Filter derive: `derive <filter> from <source> grain <grain>`; on page enter Host sets the
    derived filter to the period bounds of the source and the grain.
  trade_off: ""

alternatives: []

invariants:
  - id: filter-derive.grammar
    rule: >-
      `derive <filter> from <source> grain <grain>` is part of the page block.
    enforcement: test
  - id: filter-derive.set-on-page-enter
    rule: >-
      On page enter Host sets the derived filter to the period bounds of the source filter and
      the grain.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/filter/page-toolbar-line
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/EndSyntaxTests.cs
        member: Parse_page_toolbar_and_derive
      role: enforces
      invariants: [filter-derive.grammar]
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
---

## Syntax: filter derive

```text
page multi_app
  derive usage_date from period_start grain period_grain
```

---
type: ADR
schema_version: 2
title: "Filter derive: a filter follows a source filter for a grain"
description: >-
  `derive <filter> from <source>` with an optional `grain <grain>` in the page block: when the page
  becomes active the surface sets the derived filter to the period bounds of the source filter for
  the grain.
status: accepted
implementation: >-
  Verified against the code. Present: FilterDeriveDefinition (src/DashSpec.Modeling.Parse/Card/
  CardTypes.fs: TargetFilter, SourceFilter, GrainFilterName), the parser FilterDeriveParser.parse
  (src/DashSpec.Modeling.Parse/Card/CardChromeParser.fs — `grain <grain>` is optional), the page
  field UsageDateDerive, DeriveToolbarExpander (DashSpec.Execution.Runtime: on the toolbar the
  source and grain controls replace the derived filter). The value is set by the surface, not by
  "Host": DashboardPageController.SyncUsageDateFromActivePage (DashSpec.Surface.Blazor) takes the
  source filter's date, resolves the grain (PeriodAnchorResolver) and sets the derived filter's
  period bounds when the active page changes; in SQL the derived filter's clause goes to the source
  column when the row type lacks the target column (QueryCompiler.ResolveFilterDerives). Tests:
  Parse_page_toolbar_and_derive (grammar, without `grain`),
  Expand_replaces_derived_target_with_source_and_grain (toolbar). No test covers the value sync.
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
      - src/DashSpec.Modeling.Parse/Card/CardChromeParser.fs
      - src/DashSpec.Execution.Runtime/DeriveToolbarExpander.cs
      - src/DashSpec.Execution.Runtime/PageToolbarResolver.cs
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
      - tests/DashSpec.Core.Tests/EndSyntaxTests.cs
      - tests/DashSpec.Core.Tests/DeriveToolbarExpanderTests.cs
    exclude: []

decision:
  what: >-
    Filter derive: `derive <filter> from <source>` with an optional `grain <grain>` in the page
    block; when the page becomes active the surface sets the derived filter to the period bounds of
    the source filter for the grain. On the toolbar the source and grain controls replace the
    derived filter (DeriveToolbarExpander); in SQL the clause of the derived filter goes to the
    source filter's column when the row type lacks the target column (QueryCompiler).
  trade_off: ""

alternatives: []

invariants:
  - id: filter-derive.grammar
    rule: >-
      `derive <filter> from <source>` with an optional `grain <grain>` is part of the page block.
    enforcement: test
  - id: filter-derive.set-on-page-enter
    rule: >-
      When the page becomes active the surface sets the derived filter to the period bounds of the
      source filter for the grain; the source and grain controls replace the derived filter on the
      toolbar.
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
        file: src/DashSpec.Modeling.Parse/Card/CardChromeParser.fs
        member: FilterDeriveParser.parse
      role: enforces
      invariants: [filter-derive.grammar]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardTypes.fs
        member: FilterDeriveDefinition
      role: subject
      invariants: [filter-derive.grammar]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
        member: SyncUsageDateFromActivePage
      role: enforces
      invariants: [filter-derive.set-on-page-enter]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DeriveToolbarExpander.cs
        member: DeriveToolbarExpander
      role: enforces
      invariants: [filter-derive.set-on-page-enter]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DeriveToolbarExpanderTests.cs
        member: Expand_replaces_derived_target_with_source_and_grain
      role: enforces
      invariants: [filter-derive.set-on-page-enter]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/QueryCompiler.cs
        member: ResolveFilterDerives
      role: subject
      invariants: [filter-derive.set-on-page-enter]
---

## Syntax: filter derive

`grain <grain>` is optional (`FilterDeriveParser.parse`); the parse test uses
`derive usage_date from period_start` without it.

```text
page multi_app
  derive usage_date from period_start grain period_grain
```

---
type: ADR
schema_version: 2
title: "Filter derive: a filter follows a source filter for a grain"
description: >-
  `derive <filter> from <source>` with an optional `grain <grain>` in the page block. The derived
  filter has no stored value: read, it is the period bounds of the source filter for the grain, so a
  card follows a change of the period or the grain at once. When the page becomes active the surface
  sets the same bounds for its toolbar display.
status: accepted
implementation: >-
  Verified against the code. Present: FilterDeriveDefinition (src/DashSpec.Modeling.Parse/Card/
  CardTypes.fs: TargetFilter, SourceFilter, GrainFilterName, Scope), the parser FilterDeriveParser.parse
  (src/DashSpec.Modeling.Parse/Card/CardChromeParser.fs — `grain <grain>` and `scope page|report` are
  optional, no scope word means page), the page field UsageDateDerive, FilterDeriveRules + DeriveToolbarExpander
  (DashSpec.Execution.Runtime: on the toolbar the source and grain controls replace the derived filter;
  the rules index keeps a page map and a report map). The session's filter state learns the scoped rules
  of the pages once, when it is built from the document (FilterDeriveIndex.Of — DashboardBootstrap.
  CreateInitialFilters and the query compiler read the same rules). A derived date
  filter is resolved when read: FilterState.GetDate(name, pageId) returns the period bounds of its source
  filter for the grain (PeriodAnchorResolver) — a page-scoped rule only for its own page, a report-scoped
  rule on any page; a stored value counts only while the source has none. The query compiler resolves the
  card's rule by the card's page (QueryCompiler.AppendBoundFilters via CardDefinition.PageId) and fill_dates
  / KPI prior read the same page id (DataFlowBatchExecutor, KpiPriorPeriod). The surface writes the derived
  bounds only into the UI mirror when the active page changes
  (DashboardPageController.SyncUsageDateFromActivePage) — for its toolbar display; the session filter state
  is not written. When the row type lacks the target column, the derived filter's clause goes
  to the source column (QueryCompiler.ResolveFilterDerives). The assembled slot plane carries the
  same two controls in place of the derived filter (SlotPlaneBuilder.PlanToolbar) and splits the
  derived slot between them — a third of the span for the grain, the rest for the source — so
  neither control falls to the single-track fallback of a filter absent from the plane. The placement
  check follows the same rule (FilterPlacementAnalyzer.IsOnPageToolbar): when the derived date is on the
  page toolbar, a card of the page may bind its grain and source controls too. Tests:
  Parse_page_toolbar_and_derive and Parse_derive_scope_word_page_and_report
  (grammar, scope word, default page), Expand_replaces_derived_target_with_source_and_grain (toolbar),
  Derived_filter_on_a_page_toolbar_shares_its_slot_between_grain_and_source (slot plane),
  Card_may_bind_the_controls_of_a_derived_date_placed_on_the_page_toolbar (placement check),
  FilterStateDeriveTests (resolved on read, set from the document, page scope does not leak to another
  page, report scope applies everywhere), QueryCompilerTests.Compile_derived_date_filter_takes_period_
  bounds_of_its_source (a card follows the grain).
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
    Applies to the session's filter state and to the authoring surface of filters on a page.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Card/CardTypes.fs
      - src/DashSpec.Modeling.Parse/Card/CardChromeParser.fs
      - src/DashSpec.Execution.Runtime/FilterState.cs
      - src/DashSpec.Execution.Runtime/FilterDeriveIndex.cs
      - src/DashSpec.Execution.Runtime/DashboardBootstrap.cs
      - src/DashSpec.Execution.Runtime/DeriveToolbarExpander.cs
      - src/DashSpec.Execution.Runtime/PageToolbarResolver.cs
      - src/DashSpec.Execution.Runtime/SlotPlaneBuilder.cs
      - src/DashSpec.Execution.Runtime/FilterPlacementAnalyzer.cs
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
      - tests/DashSpec.Core.Tests/EndSyntaxTests.cs
      - tests/DashSpec.Core.Tests/DeriveToolbarExpanderTests.cs
      - tests/DashSpec.Core.Tests/SlotPlaneBuilderTests.cs
      - tests/DashSpec.Core.Tests/FilterPlacementAnalyzerTests.cs
      - tests/DashSpec.Core.Tests/FilterStateDeriveTests.cs
      - tests/DashSpec.Core.Tests/QueryCompilerTests.cs
    exclude: []

decision:
  what: >-
    Filter derive: `derive <filter> from <source>` with an optional `grain <grain>` and an optional
    `scope page|report` in the page block. The default scope is `page`: the rule applies only to the
    declaring page's cards, so the derive of one page never hijacks the same filter on pages that
    never declared it. `scope report` opts the rule in for every card of the merged document. The
    derived filter is resolved when read: it is the period bounds of the source filter for the grain,
    and a stored value counts only while the source has none. On the toolbar the source and grain
    controls replace the derived filter (DeriveToolbarExpander); in SQL the clause of the derived
    filter goes to the source filter's column when the row type lacks the target column (QueryCompiler).
  trade_off: ""

alternatives: []

invariants:
  - id: filter-derive.grammar
    rule: >-
      `derive <filter> from <source>` with an optional `grain <grain>` and an optional `scope page|report`
      is part of the page block. No scope word means `page`.
    enforcement: test
  - id: filter-derive.scope-page-is-local
    rule: >-
      A page-scoped derive resolves for the declaring page's reads only (filter state GetDate with the
      page id, the query compiler with the card's page, fill_dates with the card's page, KPI prior with
      the card's page). Another page of the same document reads the stored value — the derive of one page
      must not hijack the same filter there.
    enforcement: test
  - id: filter-derive.scope-report-is-document-wide
    rule: >-
      A report-scoped derive resolves on every page of the merged document, with or without a page id.
    enforcement: test
  - id: filter-derive.set-on-page-enter
    rule: >-
      When the page becomes active the surface sets the derived filter's bounds for its toolbar display
      in the UI mirror only — the session filter state is not written, so a page without its own derive
      rule keeps reading its stored value. The source and grain controls replace the derived filter on
      the toolbar. The SQL never depends on that display write.
    enforcement: manual
  - id: filter-derive.resolved-on-read
    rule: >-
      A derived date filter read from the filter state is the period bounds of its source filter for
      the grain; a stored value counts only while the source has none, so a card follows a change of
      the period or the grain at once. The session's filter state learns the derive rules of the
      pages when it is built from the document.
    enforcement: test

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
        file: src/DashSpec.Execution.Runtime/SlotPlaneBuilder.cs
        member: PlanToolbar
      role: enforces
      invariants: [filter-derive.set-on-page-enter]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SlotPlaneBuilderTests.cs
        member: Derived_filter_on_a_page_toolbar_shares_its_slot_between_grain_and_source
      role: enforces
      invariants: [filter-derive.set-on-page-enter]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/FilterPlacementAnalyzer.cs
        member: IsOnPageToolbar
      role: enforces
      invariants: [filter-derive.set-on-page-enter]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FilterPlacementAnalyzerTests.cs
        member: Card_may_bind_the_controls_of_a_derived_date_placed_on_the_page_toolbar
      role: enforces
      invariants: [filter-derive.set-on-page-enter]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/QueryCompiler.cs
        member: ResolveFilterDerives
      role: subject
      invariants: [filter-derive.set-on-page-enter]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/FilterDeriveIndex.cs
        member: Of
      role: subject
      invariants: [filter-derive.resolved-on-read]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DashboardBootstrap.cs
        member: CreateInitialFilters
      role: enforces
      invariants: [filter-derive.resolved-on-read]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/FilterState.cs
        member: GetDate
      role: enforces
      invariants: [filter-derive.resolved-on-read]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FilterStateDeriveTests.cs
        member: GetDate_of_a_derived_filter_follows_a_change_of_the_grain_at_once
      role: enforces
      invariants: [filter-derive.resolved-on-read]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FilterStateDeriveTests.cs
        member: CreateInitialFilters_gives_the_state_the_derive_rules_of_the_pages
      role: enforces
      invariants: [filter-derive.resolved-on-read]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/QueryCompilerTests.cs
        member: Compile_derived_date_filter_takes_period_bounds_of_its_source
      role: enforces
      invariants: [filter-derive.resolved-on-read]
---

## Syntax: filter derive

`grain <grain>` is optional (`FilterDeriveParser.parse`); the parse test uses
`derive usage_date from period_start` without it. `scope page|report` is optional too;
no scope word means `page`.

```text
page multi_app
  derive usage_date from period_start grain period_grain
  derive usage_date from period_start grain period_grain scope report
```

The scope answers one question: whose cards follow this rule. `page` (default) — the
declaring page only; every other page of the merged document keeps reading its stored
value. `report` — the whole document, so a rule declared once covers every section that
wires the target filter.

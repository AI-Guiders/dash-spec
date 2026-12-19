---
type: ADR
schema_version: 2
title: "Filters pipe-table — `filters { | id | bind | … | }`"
description: >-
  The pipe table is the canonical shape of filter declarations inside `filters … end filters`;
  rows desugar directly into the same `FilterDefinition` and pass the single existing semantics
  path.
status: accepted
implementation: >-
  Implemented. `parseFiltersBlock` is a private function of `DocumentProjector.fs`: the container
  is `BlockGrammar.parseKeywordContainer` with `ChildKeyword` members `defaults`, `default`,
  `filter` (the nested form, `FilterParser.parse`) and a `TableConstruct` member fed by the private
  module `FilterTableParser` (`declaration`). A row calls `FilterParser.validateSemantics` and
  desugars straight into `FilterDefinition`; the table side rides the construct declaration
  (language/construct/multi-form-constructs) — `BlockGrammar.TableRowRows` does not exist. The
  vocabulary in code is wider than the decision: `density` (presentation/filter/widget-role-contract)
  and `depends` (presentation/filter/filters-as-flow-nodes). A repeated `id` is not an error — the
  declaration parsed first wins (`addFilter`). Tests: `FilterTableDependsTests` (one test, the
  `depends` column); a dedicated test of the table-form vocabulary was not found.
language: en-US
tags: [dashspec, adr, block-grammar]

dod:
  domain: language
  object: block-grammar
  decision: filters-pipe-table

boundaries:
  why: >-
    Filter declarations were the last wide nested form: `filter <id>` + `bind {…}` + `show {…}` —
    three blocks per filter, one filter at a time. The pipe table had just become the canonical
    shape for attribute maps (columns) in
    [language/block-grammar/table-columns-pipe-table](table-columns-pipe-table.md); filters are
    an attribute map.
  when: >-
    Applies inside `filters … end filters`. The nested `filter <id>` block form stays valid as
    legacy during migration (file by file); both forms coexist in one `filters` container, and
    `defaults` / `default` children stay inside it with unchanged dedup rules. Field options,
    placement and toolbar wiring are untouched: the IR is identical. In the authoring docs the
    table form is the recommended shape and nested `filter` blocks are legacy.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
      - src/DashSpec.Modeling.Parse/Filter/FilterParser.fs
      - src/DashSpec.Modeling.Parse/BlockGrammar.fs
      - tests/DashSpec.Modeling.Parse.Tests/FilterTableDependsTests.fs
    exclude: []

decision:
  what: >-
    The canonical syntax is a pipe table. The header row declares the attributes present (subset
    headers are valid; `-` / empty means unset; separator rows are skipped). Vocabulary: `id`
    (required, unique), `bind` (date / field / top, required), `column`, `label`, `widget`, `density`,
    `ref`, `single` (true/false), `grain`, `min`, `max`, `bind_scope`, `range`, `limit`, `depends`
    (cascade domain: a sibling id or `report.<id>`). Filter values
    ride the platform's own words — `range` (date) and `limit` (top), the same words the bind
    block and the defaults blocks use; the word `default` stays rejected by design, and values
    resolve scope-defaults-first in the same order as the nested form. One semantics path: rows
    go through the shared `FilterParser.validateSemantics` — date range normalization (`today` →
    `today..today` for day widgets), widget vocabulary, top min/max/limit rules — with no parallel
    validation. Rows desugar directly into `FilterDefinition` records with no intermediate
    representation; the runtime is untouched.
  trade_off: ""

alternatives: []

invariants:
  - id: filters-pipe-table.one-semantics-path
    rule: >-
      Table rows pass through the shared `FilterParser.validateSemantics`; there is no parallel
      validation.
    enforcement: manual
  - id: filters-pipe-table.desugar-into-filter-definition
    rule: >-
      Rows desugar directly into `FilterDefinition` records with no intermediate representation;
      the runtime is untouched.
    enforcement: test
  - id: filters-pipe-table.default-word-rejected
    rule: >-
      The word `default` stays rejected in the table: filter values use `range` (date) and
      `limit` (top).
    enforcement: manual
  - id: filters-pipe-table.nested-form-coexists
    rule: >-
      The nested `filter <id>` block form stays valid during migration; both forms coexist in one
      `filters` container.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/block-grammar/table-columns-pipe-table
    kind: extends
  - target: language/block-grammar/block-and-member-grammar
    kind: extends
  - target: plugins/plugin-kernel/families-and-microkernel-host
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
        member: FilterTableParser
      role: enforces
      invariants: [filters-pipe-table.desugar-into-filter-definition]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
        member: parseFiltersBlock
      role: enforces
      invariants: [filters-pipe-table.nested-form-coexists]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Filter/FilterParser.fs
        member: FilterParser.validateSemantics
      role: enforces
      invariants: [filters-pipe-table.one-semantics-path]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/BlockGrammar.fs
        member: BlockGrammar.parseKeywordContainer
      role: subject
      invariants: [filters-pipe-table.nested-form-coexists]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/FilterTableDependsTests.fs
        member: FilterTableDependsTests
      role: enforces
      invariants: [filters-pipe-table.desugar-into-filter-definition]
---

## Canonical syntax

Inside `filters … end filters`:

```text
filters
  | id            | bind  | column                                                  | label    | widget   | ref           | range |
  | app_name      | field | demo.v_daily_active_events.app_name                      | Продукты | combobox | app_name      | -    |
  | activity_slot | date  | bucket_start_utc                                        | День     | day      | activity_slot | today|
  | activity_hour | field | demo.v_five_minute_events_at_bucket.bucket_hour_hhmm | Час      | combobox  | activity_hour | -    |
end filters
```

- Header row declares the attributes present; subset headers valid; `-` / empty = unset;
  separator rows skipped (semantics of
  [language/block-grammar/table-columns-pipe-table](table-columns-pipe-table.md)).
- Vocabulary: `id` (required, unique), `bind` (date/field/top, required), `column`, `label`,
  `widget`, `density`, `ref`, `single` (true/false), `grain`, `min`, `max`, `bind_scope`, `range`,
  `limit`, `depends` (cascade domain — presentation/filter/filters-as-flow-nodes; `density` —
  presentation/filter/widget-role-contract).
- **Filter values ride the platform's own words**: `range` (date) and `limit` (top) — the same
  words the bind block and defaults blocks use. The word `default` stays rejected by design; the
  table columns use the platform vocabulary instead. Values resolve scope-defaults-first (same
  order as the nested form).
- **One semantics path**: rows go through the shared `FilterParser.validateSemantics` — date range
  normalization (`today` → `today..today` for day widgets), widget vocabulary, top min/max/limit
  rules. No parallel validation.
- The nested `filter <id>` block form stays valid (legacy during migration, file-by-file); both
  forms coexist in one `filters` container.
- `defaults` / `default` children stay (scope defaults inside the container); dedup rules
  unchanged.

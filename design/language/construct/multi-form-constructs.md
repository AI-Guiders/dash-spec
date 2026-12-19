---
type: ADR
schema_version: 2
title: "Multi-form constructs — `Construct.declare`"
description: >-
  The kernel gains a construct declaration written once per construct (vocabulary, how the block
  form fills the same cells, how cells become the IR), so the pipe-table and block forms of one
  construct share one semantics path instead of hand-written desugar glue.
status: accepted
implementation: >-
  Implemented in `src/DashSpec.Modeling.Parse/Construct.fs` as the `Construct.Declaration<'Row>`
  record (`Name`, `Vocabulary`, `CellsToRow`, `ConstructRow`) with `Construct.apply`,
  `validateVocabulary`, `applyTableRows` and `createTableConsumer`; the filters table is declared
  on it by `FilterTableParser` (a private module of `DocumentProjector`), click table rows go
  through `CardClickParser.applyClickTableRows`. Observed at migration: there is no function named
  `declare`, `parseConstruct`, `blockProjection` or `rowConstructor` — the block projection is
  `Construct.fromAstBlock` plus the per-construct `CellsToRow`; the declaration now has four
  surface forms (`TableForm`, `BlockForm`, `DottedForm`, `LineForm`), not two; `allowedAttributes`
  is not found next to the block parser vocabulary.
language: en-US
tags: [dashspec, adr, construct]

dod:
  domain: language
  object: construct
  decision: multi-form-constructs

boundaries:
  why: >-
    The pipe-table family (`language/block-grammar/table-columns-pipe-table`,
    `language/block-grammar/filters-pipe-table`) made each construct pay twice: both surface parsers
    are hand-rolled and connected by hand-written desugar glue. In `FilterTableParser` the
    equivalence knowledge is smeared by hand: the attribute list is duplicated (`allowedAttributes`
    next to the block parser's own vocabulary), every cell is hand-extracted, and the
    `FilterDefinition` construction is written a second time next to `FilterParser.parse`. Nothing
    in the kernel says "these two forms express the same thing". The family earns its third real
    instance (sourced clicks, `presentation/card-click/sourced-clicks`) — the moment the
    equivalence becomes explicit instead of re-glued per construct.
  when: >-
    Applies to constructs that have both a pipe-table and a block form (filters, table columns,
    clicks, next `when`). The IR is unchanged — the same records come out of either form, and
    existing desugar tests keep passing. Both forms stay valid per the family rule (legacy
    coexists, file-by-file).
  where:
    include:
      - src/DashSpec.Modeling.Parse/Construct.fs
      - src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
      - src/DashSpec.Modeling.Parse/Card/CardClickParser.fs
      - src/DashSpec.Modeling.Parse/Catalog/CatalogParser.fs
    exclude: []

decision:
  what: >-
    The kernel gains a construct declaration: vocabulary (columns + cell rules) written once, a
    block projection (how nested statements fill the same cells — per construct) and a row
    constructor (cells → IR + validateSemantics — one semantics path). `parseConstruct` dispatches
    by surface: bare pipe rows go to the table form, everything else to the block projection; both
    fill the same row (column → cell). Kernel-shared for both forms: header-declares-columns,
    `-`/empty = unset, separator rows skipped, vocabulary validation, one construction + one
    semantic validation. The block projection stays per-construct because block shapes genuinely
    differ (filters have nested `bind`/`show`, clicks have effect statements, columns have props).
    Migrations (this decision, not deferred): `filters` (`language/block-grammar/filters-pipe-table`)
    compresses `FilterTableParser` onto the declaration — the attribute list deduplicates with the
    block parser; `columns` (`language/block-grammar/table-columns-pipe-table`) migrates its
    desugar onto the declaration.
  trade_off: >-
    Block code stays per construct; only the table side, the vocabulary and the construction become
    single — "one block code, zero table code, one vocabulary", not "zero block code".

alternatives: []

invariants:
  - id: construct.one-vocabulary-per-construct
    rule: >-
      A construct declares its attribute/column vocabulary once; every surface form validates
      against that one list.
    enforcement: manual
  - id: construct.one-semantics-path
    rule: >-
      Every surface form converges on one construction and one semantic validation; the same IR
      records come out of either form.
    enforcement: manual
  - id: construct.kernel-shared-table-rules
    rule: >-
      Header declares columns, `-`/empty = unset and separator rows are skipped — kernel-shared for
      all constructs.
    enforcement: manual
  - id: construct.block-projection-per-construct
    rule: >-
      The block projection stays per construct; it is not generalized to "zero block code".
    enforcement: manual
  - id: construct.both-forms-valid
    rule: >-
      Both forms stay valid per the family rule (legacy coexists, file-by-file).
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/block-grammar/table-columns-pipe-table
    kind: extends
  - target: language/block-grammar/filters-pipe-table
    kind: extends
  - target: language/block-grammar/block-and-member-grammar
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Construct.fs
        member: Construct.validateVocabulary
      role: enforces
      invariants: [construct.one-vocabulary-per-construct]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Construct.fs
        member: Construct.apply
      role: enforces
      invariants: [construct.one-semantics-path]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Construct.fs
        member: Construct.applyTableRows
      role: enforces
      invariants: [construct.kernel-shared-table-rules]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Construct.fs
        member: Construct.fromAstBlock
      role: subject
      invariants: [construct.block-projection-per-construct]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
        member: FilterTableParser.declaration
      role: subject
      invariants: [construct.both-forms-valid]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardClickParser.fs
        member: CardClickParser.applyClickTableRows
      role: subject
      invariants: [construct.both-forms-valid]
---

## Форма объявления, записанная решением

```fsharp
Construct.declare name
    vocabulary        // columns + cell rules — written ONCE
    blockProjection   // how nested statements fill the same cells (per-construct)
    rowConstructor    // cells -> IR + validateSemantics — ONE semantics path
```

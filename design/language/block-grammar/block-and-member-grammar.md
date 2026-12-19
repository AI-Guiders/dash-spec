---
type: ADR
schema_version: 2
title: "Block and member grammar (parse spine)"
description: >-
  Every container is one of two shapes that share one body loop (keyword block closed by
  `end <kind>`, bracket block closed by `}`); member lines go through a context-free
  `MemberGrammar`, and nested blocks are declared as container members, not copied loops.
status: accepted
implementation: >-
  Verified at migration. Present in F# DashSpec.Modeling.Parse: BlockGrammar.parseKeywordContainer
  and parseBracketContainer, BlockGrammar.ContainerMember with SchemaProperties,
  ChildKeywordMerge (+ StringMapMerge), ChildKeyword and KeywordScalarOrBlock;
  MemberGrammar.readPropertyEntry, parseIdentMapBlock, parseStringMapBody; PropertySchemas;
  PropertyBlockParser, TableDiagramParser, FiltersChromeParser, FilterParser.parseStructuredBindBlock,
  CardChromeParser, CardsChromeParser, CommandAliasesParser, DisplayBindingParser. Drift:
  RepeatingBracketRows, LayoutBracketRowParser, LayoutParser, HostModuleParser.parseLink and
  TooltipModuleParser are not in the tree by these names — the layout side now has
  LayoutProjector and LayoutBoardCellParser (refToken, parseCell); the string buffer
  TableRowRows is removed (replaced by BlockGrammar.TableConstruct); PropertyBlockParser is F#,
  not the unchanged C# parser the decision expected.
language: en-US
tags: [dashspec, adr, language, block-grammar, parser]

dod:
  domain: language
  object: block-grammar
  decision: block-and-member-grammar

boundaries:
  why: >-
    Container parsing repeated the same loop: `beginBlock` → lines until `end <kind>` or `}` →
    schema `key = value` lines, plus occasional nested keywords (`formats`, `bind`, …).
    `PropertyBlockParser` and ad-hoc parsers (e.g. table) duplicated peek/merge logic.
  when: >-
    Applies to every container (keyword block or bracket block) and to the member lines of
    schema-only bodies. Still bespoke, by design (nested DSL, not flat members):
    card/report/document shells, the layout board entry stream (`[ ]` vs `group` vs `nest`),
    the `filter` wrapper (`bind`/`show`/`place` children), diagram module includes, toolbar
    placement, catalog, defaults tree, palette — orchestration stays in module parsers, while
    member lines inside their schema-only bodies use `MemberGrammar` / `BlockGrammar`.
  where:
    include:
      - src/DashSpec.Modeling.Parse/BlockGrammar.fs
      - src/DashSpec.Modeling.Parse/MemberGrammar.fs
      - src/DashSpec.Modeling.Parse/PropertySchemas.fs
      - src/DashSpec.Modeling.Parse/PropertyBlockParser.fs
      - src/DashSpec.Modeling.Parse/Diagram/TableDiagramParser.fs
      - src/DashSpec.Modeling.Parse/Filter/FiltersChromeParser.fs
      - src/DashSpec.Modeling.Parse/Filter/FilterParser.fs
      - src/DashSpec.Modeling.Parse/Card/CardChromeParser.fs
      - src/DashSpec.Modeling.Parse/Display/DisplayBindingParser.fs
      - src/DashSpec.Modeling.Parse/Toolbar/CommandAliasesParser.fs
      - src/DashSpec.Modeling.Parse/Layout/LayoutBoardCellParser.fs
      - tests/DashSpec.Modeling.Parse.Tests/DiagramBlockTests.fs
    exclude: []

decision:
  what: >-
    Two container shapes (the end-blocks decision,
    language/block-grammar/end-blocks-page-toolbar) share one body loop: the keyword block
    closed by `end <kind>` (`BlockGrammar.parseKeywordContainer`) and the bracket block closed
    by `}` (`BlockGrammar.parseBracketContainer`). Member lines are
    `MemberGrammar.readPropertyEntry` plus `PropertySchemas` value types (`Scalar`,
    `RestOfLine`, `ColumnBinding`, …). Context-bound syntax — surface that reuses tokens but has
    different semantics (e.g. `ident:value` as layout cell weight, `col:preset` in the formats
    IR, GDL wire literals) — must not live on generic `MemberGrammar`: such parsers live in the
    domain module (e.g. `LayoutBracketRowParser`) and are wired through `BlockGrammar` members
    that take an explicit `parseRow` / `readValue` delegate; `MemberGrammar` stays
    context-free (`key = value`, string maps with an injected value reader, ident maps).
    Container members are declared, not copied: `SchemaProperties(schema, allowExtension,
    allowQuotedKeys)` — zero or more `key = value` on one line, repeated per line;
    `ChildKeywordMerge(keyword, endKind, blockName, merge)` — a nested `keyword` …
    `end keyword` whose body is an `ident = <rest-of-line>` map, merged into the parent IR via
    `StringMapMerge` (table `formats` → `column_formats`). New nested blocks are declared as
    `ChildKeywordMerge` (or `ChildKeyword` for arbitrary child parsers), not copy-pasted `while`
    loops. `parseKeywordContainer` accepts an optional `endId` for `end link <id>`-style closes.
    Legacy rule: there is no alternate surface for the same IR when a child block exists (e.g.
    no inline `column_formats = …` on table; `language/block-grammar/table-column-formats-block`
    was updated accordingly). `PropertyBlockParser.parse` delegates to `BlockGrammar` with a
    single `SchemaProperties` member; `TableDiagramParser` is a member list: `formats` + table
    schema.
  trade_off: ""

alternatives: []

invariants:
  - id: block-grammar.two-container-shapes-one-body-loop
    rule: >-
      Keyword block (closed by `end <kind>`) and bracket block (closed by `}`) are parsed by
      `BlockGrammar` with one shared body loop.
    enforcement: manual
  - id: block-grammar.member-grammar-context-free
    rule: >-
      `MemberGrammar` stays context-free (`key = value`, string maps with an injected value
      reader, ident maps); context-bound syntax lives in the domain module and is wired via
      `BlockGrammar` members that take a `parseRow` / `readValue` delegate.
    enforcement: manual
  - id: block-grammar.nested-blocks-declared-as-members
    rule: >-
      A new nested block is declared as `ChildKeywordMerge` (or `ChildKeyword`), not as a
      copy-pasted `while` loop.
    enforcement: manual
  - id: block-grammar.no-alternate-surface-with-child-block
    rule: >-
      When a child block exists for an IR property there is no alternate surface for the same
      IR (no inline `column_formats = …` on table).
    enforcement: manual
  - id: block-grammar.property-block-single-member
    rule: >-
      `PropertyBlockParser.parse` is a `BlockGrammar` call with a single `SchemaProperties`
      member.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/block-grammar/end-blocks-page-toolbar
    kind: extends
  - target: compiler/modeling-execution/split-fsharp
    kind: complements
  - target: language/block-grammar/table-column-formats-block
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/BlockGrammar.fs
        member: parseKeywordContainer
      role: enforces
      invariants:
        - block-grammar.two-container-shapes-one-body-loop
        - block-grammar.nested-blocks-declared-as-members
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/BlockGrammar.fs
        member: parseBracketContainer
      role: enforces
      invariants: [block-grammar.two-container-shapes-one-body-loop]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/BlockGrammar.fs
        member: ContainerMember
      role: enforces
      invariants: [block-grammar.nested-blocks-declared-as-members]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/MemberGrammar.fs
        member: readPropertyEntry
      role: enforces
      invariants: [block-grammar.member-grammar-context-free]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/PropertySchemas.fs
        member: PropertySchemas
      role: subject
      invariants: [block-grammar.member-grammar-context-free]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutBoardCellParser.fs
        member: parseCell
      role: subject
      invariants: [block-grammar.member-grammar-context-free]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/PropertyBlockParser.fs
        member: PropertyBlockParser
      role: enforces
      invariants: [block-grammar.property-block-single-member]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Diagram/TableDiagramParser.fs
        member: TableDiagramParser
      role: subject
      invariants: [block-grammar.no-alternate-surface-with-child-block]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DiagramBlockTests.fs
        member: DiagramBlockTests
      role: subject
      invariants: [block-grammar.no-alternate-surface-with-child-block]
---

## Container member kinds

| Member | Use |
|--------|-----|
| `SchemaProperties` | `key = value` lines from `PropertySchemas` |
| `ChildKeywordMerge` | Nested `keyword` … `end keyword` string map → serialized IR property (table `formats`) |
| `ChildKeyword` | Nested block or keyword line with custom parser (`filter bind labels`, reject `default`) |
| `KeywordScalarOrBlock` | `keyword = scalar` or `keyword` … `end keyword` (`filters chrome apply`) |
| `RepeatingBracketRows(rows, parseRow)` | Repeated `[ … ]` rows; **`parseRow` is context-specific** (layout: `LayoutBracketRowParser.parse`) |

## Surfaces migrated to BlockGrammar / MemberGrammar (as recorded by the decision)

| Surface | Parser |
|---------|--------|
| Generic property blocks | `PropertyBlockParser` → `BlockGrammar` |
| Table `formats` | `TableDiagramParser` |
| `filters chrome` | `FiltersChromeParser` |
| `filter` bind (schema + `labels`) | `FilterParser.parseStructuredBindBlock` |
| Host `link` | `HostModuleParser.parseLink` |
| Card / cards `chrome` | `CardChromeParser`, `CardsChromeParser` |
| Toolbar `commands` | `CommandAliasesParser` → `parseIdentMapBlock` |
| Tooltip `variables` | `TooltipModuleParser` |
| Display `bind` slots | `DisplayBindingParser` → `parseStringMapBody` |
| Layout `group` / `nest` bodies | `LayoutParser` → `RepeatingBracketRows` + `layoutGroup` schema |
| Layout board rows `[ … ]` | `LayoutBracketRowParser` (cell `ref:weight` only inside `[ ]`) |

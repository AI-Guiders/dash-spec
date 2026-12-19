---
type: ADR
schema_version: 2
title: "Table columns pipe-table — `id | format | label | sorting`"
description: >-
  Per-column metadata of a `table` diagram moves into one pipe table under `columns`; the parser
  desugars it into the existing IR properties, and every conflicting declaration is a parse error.
status: accepted
implementation: >-
  Parser side is implemented and closed by tests in `tests/DashSpec.Core.Tests/DemoSpecsSyntaxTests.cs`
  (desugaring of all attributes, subset header, skipped separator rows, conflict errors); the
  runtime side (`ColumnLabelMap.Parse`, `TablePayloadBuilder`) is covered by
  `tests/DashSpec.Core.Tests/ChartDataBuilderTests.cs`. Deviations found at migration:
  `TablePayload.HeaderTexts` no longer exists — labels are read in `TablePayloadBuilder.Build`
  through `ColumnLabelMap.Parse` and the payload carries fields and rows; the `TableHtmlCardViz`
  component is gone (tables are rendered by the Radzen stack,
  `plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/RadzenCardViz.razor`), so the
  `HeaderTexts[i] ?? Columns[i]` rendering contract has no code counterpart that was found; the
  shared lint of `format` presets and `id` against the data source schema is still absent.
language: en-US
tags: [dashspec, adr, block-grammar]

dod:
  domain: language
  object: block-grammar
  decision: table-columns-pipe-table

boundaries:
  why: >-
    `table` diagrams carried per-column metadata in three places: flat `columns = a, b, c`, a
    nested `formats` block (`language/block-grammar/table-column-formats-block`), and flat
    `order_by = "a ASC, b DESC"` (comma-list in quotes). `language/diagram/column-as` explicitly
    deferred labels for `table columns` («☐ comma-list, отдельный шаг»);
    `compiler/resolution/registry` named GDL tables among future authoring forms. The pipe-table
    body already exists in-repo: `TableRow` token in the lexer, `TableLiteral` (header + separator
    + row maps), `aliases` block as the first consumer, and federation `*.gdl` catalogs
    (`phrases table` / `commands table`). Block bodies are contextual (same principle as flow
    edges): a block may carry its own row grammar. Attribute maps fit pipe tables; geometry stays
    in bracket rows (`[ a b c ]`, layout boards).
  when: >-
    Applies to the `columns` member of a `table` diagram when per-column attributes are needed.
    The flat `columns = a, b, c` stays the short form without metadata; the `formats` block and
    the flat forms remain valid synonyms, and migration is per-file, not forced. The lint that
    validates `format` presets and `id` against the data source schema is a future step shared
    with `language/block-grammar/table-column-formats-block`.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Diagram/TableDiagramParser.fs
      - src/DashSpec.Modeling.Parse/BlockGrammar.fs
      - src/DashSpec.Modeling.Parse/Table/TableLiteral.fs
      - src/DashSpec.Execution.Runtime/ColumnLabelMap.cs
      - src/DashSpec.Execution.Runtime/TablePayloadBuilder.cs
      - src/DashSpec.Execution.Runtime/ChartDataBuilder.cs
      - tests/DashSpec.Core.Tests/DemoSpecsSyntaxTests.cs
      - tests/DashSpec.Core.Tests/ChartDataBuilderTests.cs
    exclude: []

decision:
  what: >-
    Canonical syntax inside `table` — a `columns` block whose body is a pipe table with the header
    `| id | format | label | sorting |`. `columns` is a scalar or a block: the flat form stays the
    short form without metadata, the pipe table is the full form, and both parse paths live in one
    `KeywordScalarOrBlock` member. The header row declares which attributes are present; vocabulary
    today: `id` (required, unique, row order = column order), `format` (same presets as `formats`),
    `label` (display text), `sorting` (`ASC`/`DESC`). Unset cells are `-` or empty; separator rows
    `|---|---|` are skipped. Desugar (parser → diagram IR properties): `id` (row order) →
    `columns` as a comma-list (unchanged consumers: `QueryCompiler` SELECT, `TablePayloadBuilder`);
    `format` → `column_formats` (`serializeColumnFormatMap`, `k:v, k:v` — same IR as the `formats`
    block); `label` → `column_labels` as newline `id = label` lines — comma-safe (labels may
    contain commas); `sorting` (row order) → `order_by` (`id ASC, id DESC` joined). Conflicts are
    parse errors, never silent: flat `columns =` and the pipe table; flat `order_by` and `sorting`;
    `formats` block and the `format` attribute; unknown attribute, duplicate `id`, empty `id` cell,
    sorting other than ASC/DESC. Runtime / render: `ColumnLabelMap.Parse` (mirror of the F#
    serializer) feeds the table header texts (`null` when no labels) — `HeaderTexts[i] ?? Columns[i]`
    in `thead`; column ids stay internal (per-column search/filter binds by id; export keeps ids).
    Future per-column attributes (width, visibility, export preset) extend the header vocabulary —
    no new mechanics.
  trade_off: ""

alternatives: []

invariants:
  - id: table-columns.columns-scalar-or-block
    rule: >-
      `columns` is a scalar or a block — the pipe table is the full form, the flat comma-list the
      short one — both handled by one `KeywordScalarOrBlock` member.
    enforcement: test
  - id: table-columns.desugar-to-ir-properties
    rule: >-
      Header attributes desugar into IR properties: `id`→`columns`, `format`→`column_formats`,
      `label`→`column_labels` (newline map), `sorting`→`order_by`.
    enforcement: test
  - id: table-columns.conflicts-are-parse-errors
    rule: >-
      Conflicting declarations are parse errors: flat `columns` + pipe table, flat `order_by` +
      `sorting`, `formats` block + `format` attribute, unknown attribute, duplicate `id`, empty
      `id` cell, sorting other than ASC/DESC.
    enforcement: test
  - id: table-columns.separator-rows-skipped
    rule: >-
      Separator rows `|---|---|` are skipped; unset cells are `-` or empty.
    enforcement: test
  - id: table-columns.labels-reach-header
    rule: >-
      Column labels reach the table header; a missing label falls back to the column name.
    enforcement: test
  - id: table-columns.ids-stay-internal
    rule: >-
      Column ids stay internal: per-column search/filter binds by id, export keeps ids.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/diagram/column-as
    kind: complements
  - target: compiler/resolution/registry
    kind: complements
  - target: language/block-grammar/table-column-formats-block
    kind: complements
  - target: language/block-grammar/block-and-member-grammar
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Diagram/TableDiagramParser.fs
        member: TableDiagramParser.parseWithColumns
      role: enforces
      invariants:
        - table-columns.columns-scalar-or-block
        - table-columns.desugar-to-ir-properties
        - table-columns.conflicts-are-parse-errors
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/BlockGrammar.fs
        member: BlockGrammar.readPipeTableRows
      role: enforces
      invariants: [table-columns.separator-rows-skipped]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/BlockGrammar.fs
        member: BlockGrammar.serializeColumnLabelMap
      role: enforces
      invariants: [table-columns.desugar-to-ir-properties]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/BlockGrammar.fs
        member: BlockGrammar.serializeColumnFormatMap
      role: enforces
      invariants: [table-columns.desugar-to-ir-properties]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Table/TableLiteral.fs
        member: TableLiteral.parseRows
      role: enforces
      invariants: [table-columns.separator-rows-skipped]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ColumnLabelMap.cs
        member: ColumnLabelMap.Parse
      role: enforces
      invariants: [table-columns.labels-reach-header]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/TablePayloadBuilder.cs
        member: TablePayloadBuilder.Build
      role: enforces
      invariants:
        - table-columns.labels-reach-header
        - table-columns.ids-stay-internal
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartDataBuilder.cs
        member: TablePayload
      role: subject
      invariants: [table-columns.labels-reach-header]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DemoSpecsSyntaxTests.cs
        member: Parse_table_diagram_columns_pipe_table_desugars_all_attributes
      role: enforces
      invariants:
        - table-columns.columns-scalar-or-block
        - table-columns.desugar-to-ir-properties
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DemoSpecsSyntaxTests.cs
        member: Parse_table_diagram_columns_pipe_table_accepts_subset_header_and_skips_separator_rows
      role: enforces
      invariants: [table-columns.separator-rows-skipped]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DemoSpecsSyntaxTests.cs
        member: Parse_table_diagram_columns_pipe_table_rejects_flat_columns_double_declaration
      role: enforces
      invariants: [table-columns.conflicts-are-parse-errors]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DemoSpecsSyntaxTests.cs
        member: Parse_table_diagram_columns_pipe_table_rejects_flat_sort_with_sorting
      role: enforces
      invariants: [table-columns.conflicts-are-parse-errors]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DemoSpecsSyntaxTests.cs
        member: Parse_table_diagram_columns_pipe_table_rejects_formats_block_with_format_attribute
      role: enforces
      invariants: [table-columns.conflicts-are-parse-errors]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DemoSpecsSyntaxTests.cs
        member: Parse_table_diagram_columns_pipe_table_rejects_unknown_attribute
      role: enforces
      invariants: [table-columns.conflicts-are-parse-errors]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DemoSpecsSyntaxTests.cs
        member: Parse_table_diagram_columns_pipe_table_rejects_bad_sorting_value
      role: enforces
      invariants: [table-columns.conflicts-are-parse-errors]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ChartDataBuilderTests.cs
        member: BuildTable_applies_column_labels_to_header_texts
      role: enforces
      invariants: [table-columns.labels-reach-header]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ChartDataBuilderTests.cs
        member: BuildTable_partial_labels_fall_back_to_column_names
      role: enforces
      invariants: [table-columns.labels-reach-header]
---

## Canonical syntax (inside `table`)

```text
table
  columns
    | id                    | format         | label        | sorting |
    | host_name             | -              | Хост         | ASC     |
    | user_sam              |                | Пользователь | ASC     |
    | peak_bucket_start_utc | datetime.short | Момент пика  |         |
  end columns
end table
```

## Desugar (parser → diagram IR properties)

| Attribute | IR property | Encoding |
|-----------|-------------|----------|
| `id` (row order) | `columns` | comma-list (unchanged consumers: `QueryCompiler` SELECT, `TablePayloadBuilder`) |
| `format` | `column_formats` | `serializeColumnFormatMap` (`k:v, k:v`) — same IR as the `formats` block |
| `label` | `column_labels` | newline `id = label` lines — **comma-safe** (labels may contain commas) |
| `sorting` (row order) | `order_by` | `id ASC, id DESC` joined |

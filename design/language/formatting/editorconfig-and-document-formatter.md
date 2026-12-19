---
type: ADR
schema_version: 2
title: "EditorConfig floor + DashSpec document formatter (MLP)"
description: >-
  Document text hygiene has one source of truth in two layers — the universal EditorConfig floor
  and the block-aware DashSpec formatter — over a structural syntax tree that also feeds
  classification.
status: accepted
implementation: >-
  Implemented. The public API lives in `DashSpec.Execution.Core/Authoring` (namespace
  `DashSpec.Execution.Authoring`; the text names `DashSpec.Core.Authoring`): `EditorConfigResolver.ResolveForFile`,
  `DashSpecDocumentPipeline.Format` and `PrepareForSave`, the five `dashspec_*` keys (defaults in
  `EditorConfigOptions.Default`) and `DashSpecSyntaxPipeline.Parse` / `Classify`; tests — `EditorConfigResolverTests`,
  `DashSpecBlockFormatterTests` (tests/DashSpec.Core.Tests/EditorConfigAndFormatterTests.cs),
  `BlockFormatterTests.fs`, `SyntaxTreeTests.fs`. `.editorconfig` lists the indent floor and the
  `dashspec_*` keys only for the legacy extensions (`*.dashspec`, `*.dashlibrary`, …); a `*.ds` file falls
  under `[*]` alone and takes the formatter defaults. `DocumentFormatBridge`, named in the text, is not in
  the code; `DashSpecDocumentPipeline` has no caller outside tests; the LSP formatting handler calls
  `DashSpecBlockFormatter.format` directly. The demo soak spec in the tree is `samples/demo/demo-soak.ds`
  (the text names `demo-soak.dashspec`). The Studio verification step (save + Ctrl+Shift+F) was not
  checked.
language: en-US
tags: [dashspec, adr, formatting]

dod:
  domain: language
  object: formatting
  decision: editorconfig-and-document-formatter

boundaries:
  why: >-
    DashSpec uses Basic-like blocks (`card … end card`, `report … end report`). EditorConfig
    universal keys cover indent and EOL hygiene only, and there is no industry standard for the
    layout of `end`-keyword blocks. Studio and LSP hosts need a single source of truth for
    document text hygiene and structural reindent.
  when: >-
    Applies to the document surfaces (`*.dashspec`, `*.dashlibrary`, `*.dashlayout`,
    `*.dashdiagram`, `*.dashpalette`, `*.dashcatalog`, `*.dashtooltip`) and the Studio siblings
    (`*.sql`, `*.toml`) for the universal keys, and to the `dashspec_*` keys of the formatter.
    Now every compilation unit is a `.ds` file (`language/syntax/single-unit-file-type`); the
    `.editorconfig` section with the `dashspec_*` keys still names the legacy extensions.
    Not covered: semantic reorder (cards, filters); `max_line_length` wrap; the Roslyn `csharp_*`
    keys (C# uses the federation source of truth when LanguageIntelligence ships); a custom
    `dashspec_align_closing_brace` key. LSP `textDocument/formatting` should call the same
    pipeline (thin glue; not this leaf).
  where:
    include:
      - .editorconfig
      - src/DashSpec.Execution.Core/Authoring/EditorConfigResolver.cs
      - src/DashSpec.Execution.Core/Authoring/EditorConfigPatch.cs
      - src/DashSpec.Execution.Core/Authoring/DashSpecDocumentPipeline.cs
      - src/DashSpec.Execution.Core/Authoring/DashSpecSyntaxPipeline.cs
      - src/DashSpec.Modeling.Parse/Formatting/DashSpecBlockFormatter.fs
      - src/DashSpec.Modeling.Parse/Syntax/SyntaxTreeParser.fs
      - src/DashSpec.Modeling.Parse/Syntax/DashSpecSyntaxClassifier.fs
      - src/DashSpec.LanguageServer/Handlers/DashSpecFormattingHandler.cs
      - tests/DashSpec.Core.Tests/EditorConfigAndFormatterTests.cs
      - tests/DashSpec.Modeling.Parse.Tests/BlockFormatterTests.fs
      - tests/DashSpec.Modeling.Parse.Tests/SyntaxTreeTests.fs
    exclude: []

decision:
  what: >-
    Two layers, after the Prettier pattern. Universal floor: `.editorconfig` owns `indent_*`,
    `end_of_line`, `trim_trailing_whitespace` and `insert_final_newline`. DashSpec opinion:
    `DashSpecBlockFormatter` in `DashSpec.Modeling.Parse` owns block-aware reindent and the
    blank-line policy. There are no custom brace-alignment keys, because DashSpec is not
    brace-primary. The formatter-only `dashspec_*` keys and their defaults are listed below; a
    new `dashspec_*` key requires a formatter rule and a test in the same PR. Block layout is
    canonical: `@dashboard` and module headers at column 0, body at +1 level per nesting, block
    openers at the current depth, `end <kind>` at opener depth, legacy `{` / `}` blocks at depth
    ±1. The syntax tree is the structural source of truth: `SyntaxTree` is built from the text,
    and classification is a thin projection over the same tree, not a duplicate grammar.
  trade_off: ""

alternatives:
  - id: closing-brace-alignment-key
    option: A custom `dashspec_align_closing_brace` key.
    why: >-
      There is no EditorConfig standard for it, and the DSL is `end`-primary, not brace-primary.

invariants:
  - id: document-formatter.two-layers
    rule: >-
      Universal keys come from `.editorconfig`; block-aware reindent and the blank-line policy
      come from `DashSpecBlockFormatter`; there are no custom brace-alignment keys.
    enforcement: test
  - id: document-formatter.keys-need-rule-and-test
    rule: >-
      A new `dashspec_*` key requires a formatter rule and a test in the same PR.
    enforcement: manual
  - id: document-formatter.canonical-block-layout
    rule: >-
      `@dashboard` and module headers at column 0; block openers at the current depth with the
      body one level deeper when `dashspec_indent_block_body = true`; `end <kind>` at opener
      depth; legacy `{` / `}` blocks change depth by one.
    enforcement: test
  - id: document-formatter.classification-is-tree-projection
    rule: >-
      Classification is a projection over the same structural tree; there is no duplicate grammar
      behind it.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/block-grammar/labeled-end-closers
    kind: extends

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/Authoring/EditorConfigResolver.cs
        member: EditorConfigResolver.ResolveForFile
      role: enforces
      invariants: [document-formatter.two-layers]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/Authoring/EditorConfigPatch.cs
        member: EditorConfigPatch
      role: subject
      invariants: [document-formatter.keys-need-rule-and-test]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/Authoring/DashSpecDocumentPipeline.cs
        member: DashSpecDocumentPipeline.Format
      role: enforces
      invariants: [document-formatter.two-layers]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Formatting/DashSpecBlockFormatter.fs
        member: DashSpecBlockFormatter.format
      role: enforces
      invariants: [document-formatter.canonical-block-layout]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/Authoring/DashSpecSyntaxPipeline.cs
        member: DashSpecSyntaxPipeline
      role: enforces
      invariants: [document-formatter.classification-is-tree-projection]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/EditorConfigAndFormatterTests.cs
        member: EditorConfigResolverTests
      role: enforces
      invariants: [document-formatter.two-layers]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/EditorConfigAndFormatterTests.cs
        member: DashSpecBlockFormatterTests
      role: enforces
      invariants: [document-formatter.canonical-block-layout]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/SyntaxTreeTests.fs
        member: SyntaxTreeTests
      role: enforces
      invariants: [document-formatter.classification-is-tree-projection]
---

## Two-layer model (Prettier pattern)

| Layer | Source | Responsibility |
|-------|--------|----------------|
| **Universal floor** | `.editorconfig` | `indent_*`, `end_of_line`, `trim_trailing_whitespace`, `insert_final_newline` |
| **DashSpec opinion** | `DashSpecBlockFormatter` in `DashSpec.Modeling.Parse` (bridge via `DocumentFormatBridge`) | Block-aware reindent + blank-line policy |

Now: the `DocumentFormatBridge` named here is not in the code — callers use `DashSpecBlockFormatter.format`
directly (the LSP handler) or `DashSpecDocumentPipeline.Format` (no caller outside tests).

No custom brace-alignment keys — DashSpec is not brace-primary (`end` syntax:
[language/block-grammar/labeled-end-closers](../block-grammar/labeled-end-closers.md)).

## `dashspec_*` keys (formatter-only)

| Key | Default | Effect |
|-----|---------|--------|
| `dashspec_format_on_save` | `true` | Save runs formatter + hygiene |
| `dashspec_max_consecutive_blank_lines` | `1` | Collapse vertical whitespace |
| `dashspec_indent_block_body` | `true` | +1 indent level after block opener lines |
| `dashspec_preserve_blank_line_before_end` | `false` | Optional blank line before `end …` when body non-empty |
| `dashspec_blank_line_between_blocks` | `true` | Blank line after `end …` before next sibling opener/content at same indent |

## Public API (`DashSpec.Core.Authoring`)

Now: `DashSpec.Execution.Authoring` (src/DashSpec.Execution.Core/Authoring).

- `EditorConfigResolver.ResolveForFile(absolutePath, searchRoot?)`
- `DashSpecDocumentPipeline.Format(text, absolutePath, searchRoot?)`
- `DashSpecDocumentPipeline.PrepareForSave(text, absolutePath, searchRoot?)`

LSP `textDocument/formatting` should call the same pipeline (thin glue, non-goal this leaf). Now:
`DashSpecFormattingHandler` (src/DashSpec.LanguageServer/Handlers) calls `DashSpecBlockFormatter.format`
directly.

## Block layout (canonical)

- `@dashboard` / module headers at column 0; body at +1 level per nesting.
- Block openers (`runtime`, `report`, `card`, `bind`, `layout grid`, `toolbar chrome`,
  `on click`, …) emit at current depth; body lines +1 when `dashspec_indent_block_body = true`.
- `end <kind>` at opener depth (Basic-like), not parent depth.
- Legacy `{` / `}` blocks: depth ±1 (dual syntax of
  [language/block-grammar/labeled-end-closers](../block-grammar/labeled-end-closers.md)).

## Syntax tree and classification (IDE foundation)

```text
text → DashSpecLexer → SyntaxTreeParser → SyntaxTree (structural SSOT)
                                      ↘ SyntaxTokenClassifier → ClassifiedSpans (highlight projection)
```

- `SyntaxTree.parse` builds a Roslyn-style structural tree (modules, blocks, lines, blank lines)
  with token leaves and expanded node spans.
- `DashSpecSyntaxClassifier.classify` is a thin projection over the same tree
  (`SyntaxTree.classifiedSpans`).
- Public Core API: `DashSpecSyntaxPipeline.Parse(text)` and `DashSpecSyntaxPipeline.Classify(text)`
  (Execution.Core bridge).
- TextMate / tmLanguage remains best-effort for the VS Code stub; Studio uses the classifier
  bridge, not a duplicate grammar.

## Verification

- `DashSpec.Core.Tests`: resolver glob merge, formatter golden, demo soak spec parse round-trip
  after format.
- Studio: save + Ctrl+Shift+F.

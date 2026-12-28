---
type: ADR
schema_version: 2
title: "Containers close with a labeled end"
description: >-
  Containers close with a labeled `end <kind>` instead of a bare `end`; the id in the closer is
  optional, and the legacy `{ … }` blocks stay valid.
status: accepted
implementation: >-
  Verified against the code. `BlockSyntax` (F#, `src/DashSpec.Modeling.Parse/BlockSyntax.fs`) opens
  a block as either `{ … }` or `… end <kind>` (`beginBlock`) and matches the closer with an
  optional id (`tryMatchEnd`, `isBlockEnd`, `expectBlockEnd`); `tests/DashSpec.Core.Tests/EndSyntaxTests.cs`
  covers `card … end card`, `page … end page` and `report … end report`. Differences from the text:
  the pieces the decision assigns to "Core" live in DashSpec.Modeling.Parse (F#); the tab unit is
  now `module section <id>` / `module dashboard <id>` … `end` (`SectionParser`, `UnitProjector`;
  language/syntax/single-unit-file-type); the envelope block `wiring` is removed in favour of
  `connect` (`DocumentProjector.fs`); braces stay valid at the grammar level, but some bodies reject
  them — filter bodies (`FilterParser`: "brace bodies removed") and card diagram blocks
  (`CardParser`: "brace diagram blocks removed"); `demo-stakeholder.dashspec` (the pilot spec) is
  not in the tree — the samples are `*.ds`.
language: en-US
tags: [dashspec, adr, language, block-grammar, syntax]

dod:
  domain: language
  object: block-grammar
  decision: labeled-end-closers

boundaries:
  why: >-
    Stakeholder UX exposed a DSL gap: nested `{}` hard to read.
  when: >-
    Applies to the authoring surface of containers. Legacy `{ … }` blocks stay valid; the id in
    `end <kind> <id>` is optional.
  where:
    include:
      - src/DashSpec.Modeling.Parse/BlockSyntax.fs
      - tests/DashSpec.Core.Tests/EndSyntaxTests.cs
    exclude: []

decision:
  what: >-
    Block syntax: containers close with a labeled `end <kind>`, not a bare `end`; the id is
    optional (`end card peak_by_app`). Kinds: `section` / `dashboard` (unit modules; `tab` at
    decision time), `report`, `standalone`, `filters`, `page`, `phase`, `card`, `click`
    (`on click` … `end click`), `chrome`, `runtime`, `configuration`, `connect` (replaced the
    `wiring` envelope), `chrome` (toolbar chrome). Legacy `{ … }` remains valid.
  trade_off: ""

alternatives: []

invariants:
  - id: end-blocks.containers-close-with-labeled-end
    rule: >-
      Containers close with a labeled `end <kind>`; the id in the closer is optional.
    enforcement: test
  - id: end-blocks.braces-stay-valid
    rule: >-
      Legacy `{ … }` blocks remain valid.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related: []

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/BlockSyntax.fs
        member: BlockSyntax
      role: enforces
      invariants:
        - end-blocks.containers-close-with-labeled-end
        - end-blocks.braces-stay-valid
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/EndSyntaxTests.cs
        member: Parse_end_card_and_page_scoped_layout
      role: enforces
      invariants: [end-blocks.containers-close-with-labeled-end]
---

## Syntax: `end <kind>` (required for containers)

```text
page peak_util
  card peak_by_app
    title = "…"
    …
  end card
end page
```

Optional id: `end card peak_by_app`.

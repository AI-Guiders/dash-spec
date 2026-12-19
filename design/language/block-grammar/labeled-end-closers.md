---
type: ADR
schema_version: 2
title: "Containers close with a labeled end"
description: >-
  Containers close with a labeled `end <kind>` instead of a bare `end`; the id in the closer is
  optional, and the legacy `{ … }` blocks stay valid.
status: accepted
implementation: >-
  Verified at migration. Present: BlockSyntax (F#); the end syntax is covered by a parse test (see
  code_correspondence). Drift: the pieces the decision assigns to "Core" now live in
  DashSpec.Modeling.Parse (F#); `demo-stakeholder.dashspec` (the pilot spec migrated to the end
  syntax) is not in the tree.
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
    optional (`end card peak_by_app`). Kinds: `tab`, `dashboard`, `report`, `standalone`,
    `filters`, `page`, `phase`, `card`, `click` (`on click` … `end click`), `chrome`, `runtime`,
    `configuration`, `wiring`, `chrome` (toolbar chrome). Legacy `{ … }` remains valid.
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

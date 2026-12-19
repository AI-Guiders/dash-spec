---
type: ADR
schema_version: 2
title: "One language"
description: >-
  DashSpec has one language: legacy forms are removed instead of being kept behind
  compatibility branches.
status: accepted
implementation: >-
  Implemented. A unit file starts with `module <kind> <id>` (`UnitGrammar`, `ModuleHeaderParser`,
  `UnitProjector`; the kind is looked up in `ImportKindRegistry`), imports are
  `import <kind> from <Namespace> [as alias]` (`ModuleImportResolver`); `!include`, `@`-roots and the
  `LegacySequential` link mode are absent from `DashSpec.Modeling.Parse`, and there are no
  `rejectLegacy*` guard functions — an unknown keyword gets `TokenReader.Unexpected` with its position.
  Brace blocks are still accepted by `BlockSyntax` at the grammar level; some bodies reject them
  (`FilterParser`: "brace bodies removed", `CardParser`: "brace diagram blocks removed"). In `card`
  there is no `datasource` keyword: rows come from `data flow` or from a card preset
  (`data/dataflow/report-page-data-flow`). Tests: tests/DashSpec.Modeling.Parse.Tests/ModuleHeaderParserTests.fs
  (module header and imports), DataFlowModuleParserTests.fs (`rejects dataflow and bare flow roots`).
language: en-US
tags: [dashspec, adr, language]

dod:
  domain: language
  object: document
  decision: one-language

boundaries:
  why: >-
    Compatibility branches keep two grammars alive in one parser: every change has to serve both,
    and old specs never force the cleanup. Diagnostics with positions make the one-time migration
    of specs mechanical.
  when: >-
    Applies to every source the compiler loads, `samples/demo` and product specs included. There
    is no compatibility window: a source that uses a legacy form stops loading once the parser
    changes.
  where:
    include:
      - src/DashSpec.Modeling.Core/ImportKind.fs
      - src/DashSpec.Modeling.Parse/Document/**
      - src/DashSpec.Modeling.Parse/Syntax/DashSpecRuleChecks.fs
      - src/DashSpec.Modeling.Parse/Card/**
      - tests/DashSpec.Modeling.Parse.Tests/ModuleHeaderParserTests.fs
      - tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs
    exclude: []

decision:
  what: >-
    DashSpec has one language, and legacy forms are removed rather than kept behind
    compatibility branches. A file is one unit: `module <kind> <id>` followed by block sections;
    `<kind>` is looked up in `ImportKindRegistry` and an unknown kind is an error. Inside `card`
    only the new form exists — `data flow { … }` (`data/dataflow/report-page-data-flow`) — while
    `data { }`,
    `datasource`, `input` and inline flow are removed. Imports are
    `import <kind> from <Namespace> [as alias]`; namespaces are found by scanning `namespace`
    headers under the source roots, with no index tables. `!include`, `@`-roots and the
    `LegacySequential` link mode are removed; brace blocks stay valid at the grammar level
    (`language/block-grammar/labeled-end-closers`), though some bodies reject them. An unknown
    keyword produces one generic error
    with the position; there are no per-construct `rejectLegacy*` guards.
  trade_off: >-
    Sources that use legacy forms stop loading; `samples/demo` and product specs are migrated in
    one pass after the parser change. The debt shrinks later, and the cost of the transition is
    paid now.

alternatives: []

invariants:
  - id: one-language.unit-is-module-header
    rule: >-
      A file is one unit — `module <kind> <id>` followed by block sections; an unknown `<kind>`
      is an error.
    enforcement: manual
  - id: one-language.import-form
    rule: >-
      An import is `import <kind> from <Namespace> [as alias]`; a kind import and a namespace
      import with an alias both load.
    enforcement: test
  - id: one-language.card-only-new-forms
    rule: >-
      Inside `card` only the new form exists — `data flow { … }` (`data/dataflow/report-page-data-flow`);
      otherwise the rows come from a card preset (`use <card-preset>`).
    enforcement: manual
  - id: one-language.legacy-roots-rejected
    rule: >-
      The legacy `dataflow` and bare `flow` roots do not load.
    enforcement: test
  - id: one-language.no-legacy-guards
    rule: >-
      There are no per-construct `rejectLegacy*` guards; an unknown keyword produces one generic
      error with its position.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/document/authoring-layers
    kind: complements
  - target: language/document/import-namespaces
    kind: complements
  - target: language/syntax/single-unit-file-type
    kind: extends
  - target: data/dataflow/report-page-data-flow
    kind: complements
  - target: language/block-grammar/labeled-end-closers
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/ImportKind.fs
        member: ImportKindRegistry.tryFindByKeyword
      role: enforces
      invariants: [one-language.unit-is-module-header]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ModuleHeaderParser.fs
        member: resolveImportKind
      role: enforces
      invariants: [one-language.unit-is-module-header]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ModuleImportResolver.fs
      role: enforces
      invariants: [one-language.import-form]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/DashSpecRuleChecks.fs
        member: DashSpecRuleChecks
      role: enforces
      invariants: [one-language.no-legacy-guards]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/ModuleHeaderParserTests.fs
        member: parses namespace and kind import with alias
      role: enforces
      invariants: [one-language.import-form]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs
        member: rejects dataflow and bare flow roots
      role: enforces
      invariants: [one-language.legacy-roots-rejected]
---

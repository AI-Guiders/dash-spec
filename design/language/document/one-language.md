---
type: ADR
schema_version: 2
title: "One language"
description: >-
  DashSpec has one language: legacy forms are removed instead of being kept behind
  compatibility branches.
status: accepted
implementation: >-
  Implemented — the guard functions (`rejectLegacyCardData`, `rejectLegacyFlow`,
  `rejectLegacyTooltipProperties` and similar) are absent from the source together with the code
  they guarded.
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
    only the new forms exist — `data flow { … }` and `datasource sql` — while `data { }`,
    `datasource` without `sql`, `input` and inline flow are removed. Imports are
    `import <kind> from <Namespace> [as alias]`; namespaces are found by scanning `namespace`
    headers under the source roots, with no index tables. `!include`, `@`-roots, brace blocks and
    the `LegacySequential` link mode are removed. An unknown keyword produces one generic error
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
      Inside `card` only the new forms exist — `data flow { … }` and `datasource sql`.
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

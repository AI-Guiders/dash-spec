---
type: ADR
schema_version: 2
title: "Single compilation-unit file type (`.ds`) and `module <kind> <id>` envelope"
description: >-
  Every compilation unit is a `.ds` file whose kind comes from the `module <kind> <id>` root,
  not from the file extension; the package project file `*.dsproj` is the source of truth for
  membership, imports and path resolution.
status: accepted
implementation: >-
  In code: the `module <kind> <id>` envelope is parsed into the unit AST (`DashSpecAst`,
  `DashSpecSurfaceSyntax`); the project file is read by `DashSpecProjectConfig` (`*.dsproj`; the
  samples carry `demo.dsproj` and `ai-landscape.dsproj`) and module membership comes from
  `UnitIndex` built over `namespace` headers. Names of the original that are absent:
  `DashSpecAstNodes` (the module is `DashSpecAst`), `DocumentModuleParser` as a source module
  (only the test class `DocumentModuleParserTests` remains) and `UnitFileClassifier` — no
  extension-based classification was found, so the extension fallback is not confirmed. The kind
  set grew: `ImportKind` / `ImportKindRegistry` also know registries, defaults, texts, runtimes,
  transforms, hotkeys, templates, documentation and plugin-declared kinds, and the tab kind is
  registered as `section`. The file directives `@diagramlibrary`, `@palette`, `@config`,
  `@sqldialect` were not found in the parser; the runtime manifest is read from the
  `runtime { manifest = … }` block (`language/document/runtime-directive`). No files with the
  legacy extensions `.dashspec`, `.dashlayout`, `.dashflow`, `.dashhost` remain in the repository (only
  the template name `samples/demo/templates/tab-module.dashspec.template` keeps the old extension; its
  content is already `module section <id>`).
language: en-US
tags: [dashspec, adr, syntax]

dod:
  domain: language
  object: syntax
  decision: single-unit-file-type

boundaries:
  why: >-
    The compilation-unit model (`language/document/modules-using-import`) says "one file, one
    `@` root". In practice the unit zoo spread across ten file extensions (`.dashspec`,
    `.dashdiagram`, `.dashlayout`, `.dashpresentation`, `.dashtooltip`, `.dashpalette`,
    `.dastype`, `.dashflow`, `.dashcatalog`, `.dashhost`) produced recurring friction:
    discovery cost (a referenced preset can sit in a sibling package and simply be missing
    locally; the file name does not tell which zoo member it is), glob plumbing (project indexes
    carry `kind` + `glob` pairs that mostly mirror the extension table; extension-less paths are
    normalized by force-appending one of ten suffixes) and the envelope sigil (the `@` root
    exists only to separate the module envelope from body keywords such as `diagram`, `layout`,
    `flow`, `type`, `filter`).
  when: >-
    Applies to every compilation unit — report, tab, diagram preset, layout, presentation,
    tooltip, palette, row types, flow, catalog, host — and to the package project file. Legacy
    extensions remain readable during migration (compat); tooling, samples and new authoring use
    `.ds`. File directives (`@runtime`, `@config`, `@sqldialect`, `@diagramlibrary`,
    `@palette "<path>"`) keep the `@` sigil for now: they collide with body keywords and migrate
    as a follow-up (likely a `file { … }` block or module-line arguments).
  where:
    include:
      - src/DashSpec.Modeling.Parse/Syntax/DashSpecSurfaceSyntax.fs
      - src/DashSpec.Modeling.Parse/Syntax/DashSpecAst.fs
      - src/DashSpec.Modeling.Parse/Project/DashSpecProjectConfig.fs
      - src/DashSpec.Modeling.Parse/Document/UnitIndex.fs
      - src/DashSpec.Modeling.Core/ImportKind.fs
      - tests/DashSpec.Core.Tests/DocumentModuleParserTests.cs
    exclude: []

decision:
  what: >-
    One canonical unit file type: every compilation unit is a `.ds` file; the unit kind comes
    from the module root, not from the file name. Unit classification is content-first: the
    `@`-root / `module` root of the file decides the kind; the extension is only a legacy
    fallback (`UnitFileClassifier`). Envelope syntax `module <kind> <id> … end <kind>` replaces
    `@diagram demo_peak_heatmap`: the `@`-root form is removed from the language and all in-repo
    specs and test fixtures are rewritten mechanically; the closing marker stays `end <kind>`
    (block symmetry unchanged) and is required — the envelope kind must be unambiguous against
    body keywords. Kind set (v1): `dashboard`, `tab`, `diagram`, `layout`, `presentation`,
    `tooltip`, `palette`, `types`, `flow`, `catalog`, `host`, `include` (deprecated bundle). The
    project file is the source of truth for a package: `root_namespace`, `source_roots`, legacy
    switches and the `files` / `exclude` membership (modules are found by their `namespace`
    header); imports and path resolution read the project — no text heuristics, no implicit
    roots; canonical name `*.dsproj`, one per package directory, and the parser's resolution
    index reads `*.dsproj` only (the legacy `dashspec.toml` marker with `[[index]]` tables
    belongs to the deferred platform authoring layer, not to the compiler); missing-import
    diagnostics resolve against project membership and carry deterministic positions (the
    import directive carries its source offset). Consequences: one extension to discover, glob,
    watch and associate with editors; `dashspec.toml` has no index tables and `kind` filters the
    import, not a filename convention; board references are unit references — a board is an
    imported layout unit (`import layouts from <NS>`, unit with `scope tab|toolbar|host`) or an
    inline `layout … end layout` inside a card, and the removed `include layout "…"` /
    `include toolbar "…"` path forms have no replacement in the language; the migration is
    mechanical (root rewrite + file rename, no grammar change inside bodies).
  trade_off: >-
    During migration both extension families are readable and the file directives keep the `@`
    sigil, so two notations of root and directive coexist until the directives move (likely a
    `file { … }` block or module-line arguments); removal of the legacy extensions is a
    follow-up. The path forms `include layout "…"` / `include toolbar "…"` have no replacement in
    the language.

alternatives: []

invariants:
  - id: unit-file.one-extension
    rule: >-
      Every compilation unit is a `.ds` file; the unit kind comes from the module root, not from
      the file name.
    enforcement: manual
  - id: unit-file.module-envelope-required
    rule: >-
      The envelope is `module <kind> <id>` with the required closing `end <kind>`; the `@`-root
      form is removed from the language.
    enforcement: manual
  - id: unit-file.dsproj-is-source-of-truth
    rule: >-
      The project file `*.dsproj` is the source of truth for a package (`root_namespace`,
      `source_roots`, membership); imports and path resolution read the project, with no text
      heuristics and no implicit roots.
    enforcement: manual
  - id: unit-file.no-index-tables
    rule: >-
      `dashspec.toml` carries no index tables; modules are found by their `namespace` header
      under the source roots, and `kind` filters the import, not a filename convention.
    enforcement: manual

supersedes:
  - language/document/file-includes-and-stdlib
superseded_by: []
depends_on: []
related:
  - target: language/document/modules-using-import
    kind: complements
  - target: language/document/file-includes-and-stdlib
    kind: complements
  - target: language/document/authoring-layers
    kind: complements
  - target: language/document/document-compile-pipeline
    kind: complements
  - target: language/document/import-namespaces
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/DashSpecSurfaceSyntax.fs
        member: DashSpecSurfaceSyntax
      role: enforces
      invariants: [unit-file.module-envelope-required]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/DashSpecAst.fs
        member: DashSpecAst
      role: subject
      invariants: [unit-file.module-envelope-required]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Project/DashSpecProjectConfig.fs
        member: DashSpecProjectConfig
      role: enforces
      invariants: [unit-file.dsproj-is-source-of-truth]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/UnitIndex.fs
        member: UnitIndex
      role: enforces
      invariants:
        - unit-file.no-index-tables
        - unit-file.dsproj-is-source-of-truth
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/ImportKind.fs
        member: ImportKindRegistry
      role: subject
      invariants: [unit-file.one-extension]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DocumentModuleParserTests.cs
        member: Parse_block_section_module_with_standalone_filters_and_diagram_ref
      role: subject
      invariants: [unit-file.module-envelope-required]
---

## Envelope

```text
module diagram demo_peak_heatmap
  ...
end diagram
```

- Replaces `@diagram demo_peak_heatmap`. The `@`-root form is **removed from the language**;
  all in-repo specs and test fixtures are rewritten mechanically.
- The closing marker stays `end <kind>` (block symmetry unchanged).
- The marker is required: the envelope kind must be unambiguous against body keywords.

## Kind set (v1)

`dashboard`, `tab`, `diagram`, `layout`, `presentation`, `tooltip`, `palette`, `types`, `flow`,
`catalog`, `host`, `include` (deprecated bundle).

## Project file: `.dsproj`

The project file is the **source of truth** for a package ("where the modules are"):

- `root_namespace`, `source_roots`, legacy switches, and the `files` / `exclude` membership
  (modules are found by their `namespace` header). Imports and path resolution read the project
  — no text heuristics, no implicit roots.
- Canonical name: `*.dsproj`, one per package directory. The legacy `dashspec.toml` marker with
  `[[index]]` tables belongs to the deferred platform authoring layer, not to the compiler.
- Membership globs live here (phase 2 of `language/document/modules-using-import`); `exclude`
  follows in the membership extension.
- Missing-import diagnostics resolve against project membership and carry deterministic
  positions (the import directive carries its source offset).

## Board references are unit references

A board is an imported layout unit (`import layouts from <NS>`, unit with `scope tab|toolbar|host`)
or an inline `layout … end layout` inside a card. The removed `include layout "…"` /
`include toolbar "…"` path forms have no replacement in the language.

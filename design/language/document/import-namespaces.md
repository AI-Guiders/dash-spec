---
type: ADR
schema_version: 2
title: "Compiler modules — `namespace` and `import`"
description: >-
  A compiler front-end for a multi-root DSL: units declare a `namespace` and pull symbols of one
  kind from another namespace with `import`, replacing `!include` linking; the existing document
  compile pipeline stays as the middle-end.
status: accepted
implementation: >-
  Implemented: module header (`namespace`, `import`), kind-filtered import resolution through a
  per-compile `UnitIndex`, project file `*.dsproj`, resolved units in the document model, and
  `connect { use flow <symbol> }` in `connect`; the module header and import parsing are closed by
  tests in `tests/DashSpec.Modeling.Parse.Tests/ModuleHeaderParserTests.fs`. `!include`, glob
  includes and `.dashinclude` bundles are removed (2026-10-15). Deviations found at migration: the
  import phase is `DocumentCompilePipeline.resolveImports` (the text names the step
  `ResolveImports`); there is no `export` / visibility control (follow-up); the product stdlib
  namespace is `DashSpec.Std`, while the text shows `Std.Charts` as an example; the `.dashspec` →
  `.dspec` rename is not done — units are `*.ds` files with a `module <kind> <id>` header
  (`language/syntax/single-unit-file-type`).
language: en-US
tags: [dashspec, adr, document]

dod:
  domain: language
  object: document
  decision: import-namespaces

boundaries:
  why: >-
    DashSpec is a multi-root DSL (many file extensions, `!include`, globs) linked at parse time
    (`language/document/file-includes-and-stdlib`). The document compile pipeline
    (`language/document/document-compile-pipeline`) added a pipeline but not a module graph or a
    symbol table. Goal: a compiler front-end (namespaces + kind-filtered imports) with the
    existing pipeline as middle-end. Keyword `import` is already reserved in the lexer; it fits
    scripting/declarative DSLs better than C#-style `using`.
  when: >-
    Applies to cross-unit linking — the module header (`namespace`, `import`) and the symbols a
    unit pulls from other namespaces; report body blocks (`report`, `card`, `data flow`, …) are
    unchanged, only cross-unit linking changes. Entry is a `@dashboard` / `@tab` module
    (`.dashspec` today; `.dspec` rename is optional follow-up). Not in v1: `runtime` / secrets in
    DSL (`language/document/runtime-directive`); `.dashcatalog` / `.dashhost` as language modules;
    wildcard `import diagrams from Demo.*`; replacing `card.<id>.<slot>` with namespace paths on
    the RHS of data flow.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Document/ModuleHeaderParser.fs
      - src/DashSpec.Modeling.Parse/Document/ModuleHeaderTypes.fs
      - src/DashSpec.Modeling.Parse/Document/ModuleImportResolver.fs
      - src/DashSpec.Modeling.Parse/Document/ModuleImportGuard.fs
      - src/DashSpec.Modeling.Parse/Document/UnitIndex.fs
      - src/DashSpec.Modeling.Parse/Document/UnitImport.fs
      - src/DashSpec.Modeling.Parse/Document/DocumentCompilePipeline.fs
      - src/DashSpec.Modeling.Parse/Lexing/DashSpecKeywords.fs
      - src/DashSpec.Modeling.Parse/Project/DashSpecProjectConfig.fs
      - src/DashSpec.Execution.Core/Parsing/SpecLibraryComposer.cs
      - tests/DashSpec.Modeling.Parse.Tests/ModuleHeaderParserTests.fs
    exclude: []

decision:
  what: >-
    Compiler shape: front — parse units → symbol table (`namespace` + `import`) → link into
    registries (replaces `!include`); middle — `DocumentCompilePipeline`: `compileScopeFlows` →
    document phases; back — `DashboardDocument`, `WiringGraph`, diagnostics, optional emitted
    bundle. `import` lives in the module header only and pulls symbols of a given kind from
    another namespace; `use` stays inside `connect`, diagram, extensions and transforms for binds
    (`use palette demo_apps`, `use heatmap_tall`). No `using` directive, no `using var`; `import`
    before the module skeleton is an import directive, `import` inside `card` / `report` is an
    error. Module header, immediately after `@tab` / `@dashboard` id and before `runtime` (strict
    order): `namespace` — optional, once; if omitted, lint warns (path-derived namespace
    deprecated); `import` — zero or more consecutive lines after `namespace`; then the skeleton of
    `language/document/authoring-layers` only. `import <kind> from <namespace> [as <alias>]` reads
    what → from where → optional short name (declarative / SQL-like, not C# `using Alias = …`):
    `<kind>` is the unit family to import and enables mixed units in one file (a consumer imports
    only `diagrams`, not layouts/types of the same namespace); `<namespace>` is a dotted logical
    name or the stdlib root; `as <alias>` is an optional qualifier for references — if omitted,
    the default qualifier is the last segment of the namespace. v1 imports all units of that kind
    in the namespace (`export` / visibility — follow-up ADR); duplicate ids after link are an
    error. References are qualified (`diagram ref stk.activity_5min`); in data flow the LHS is a
    dashflow node and the RHS `card.<id>.<slot>` (`data/dataflow/report-page-data-flow`); a
    diagram `import` does not imply data nodes — producer ids need a `flows` import. `!include`,
    glob includes and file-level `.dashinclude` bundles are removed once the import resolver ships
    (no long-term dual link model); migration is a codemod to `namespace` + `import`, stdlib paths
    become `import … from Std.…`. Before `compileScopeFlows` the pipeline runs `ResolveImports`
    (expanding `import` into diagram/layout/flow registries — the output `IncludeExpander` used to
    produce), then the unchanged `DocumentCompilePipeline`; phases are registered in
    `language/document/document-compile-pipeline`, parsers do not link ad hoc. Project root:
    marker file `*.dsproj` (`language/syntax/single-unit-file-type`) with `root_namespace`,
    `source_roots`, `files`, `exclude`, shared by LSP and compiler. Resolution index: `UnitIndex`
    is built once per compile — roots from the project file (declared `files` minus `exclude` when
    membership is explicit, otherwise `source_roots`; without a project file, the spec directory;
    the product stdlib root is always added), one header read per `*.ds` (declared `namespace`
    and the unit kind keyword `module <kind> <id>`, none for a mixed module), lookup by namespace
    and requested kind with fallback to import-kind dispatch for units without a kind. The
    document model carries resolved units, not paths: diagrams, chrome presets, tooltips and the
    palette (`Palette: PaletteDocument option`); `SpecLibraryComposer.Load` merges them into
    `SpecLibrary`, where palettes are keyed by id, so `use palette <id>` resolves there; paths
    remain only for non-unit assets (the runtime manifest, the diagram-library TOML, layout
    boards). `connect { use flow <symbol> }` binds an imported flow into the module shell and
    joins the `use <kind> <symbol>` family (`use provider <id>`, `use palette <id>`, `use <preset>`);
    it requires `as <alias>` or a full namespace name — no implicit single-flow binding; legacy
    `connect { flow "path" }` is removed together with `!include`. Open: rename `.dashspec` →
    `.dspec` when `dspec build` exists.
  trade_off: ""

alternatives:
  - id: csharp-style-using-directive
    option: C#-style `using` directive (and `using var`) for imports.
    why: >-
      Keyword `import` is already reserved in the lexer and fits scripting/declarative DSLs better;
      `use` stays for in-block binds.
  - id: per-directive-tree-scan
    option: Scan the tree for every `import` directive.
    why: >-
      Replaced by a per-compile `UnitIndex`: one directory scan per compile instead of one per
      import directive.
  - id: paths-in-document-model
    option: Carry file paths of imported units in the document model.
    why: >-
      Resolved units, not paths: no machine-specific paths in the model, and a multi-root project
      resolves the same way the authoring graph does.

invariants:
  - id: import-namespace.namespace-once
    rule: >-
      `namespace` is declared at most once in a module header.
    enforcement: test
  - id: import-namespace.kind-filtered-import-with-alias
    rule: >-
      `import <kind> from <namespace> [as alias]` pulls only units of that kind; an alias qualifies
      references.
    enforcement: test
  - id: import-namespace.import-header-only
    rule: >-
      `namespace` and `import` live only in the module header, in strict order before `runtime`;
      `import` inside `card` / `report` is an error; there is no `using` directive.
    enforcement: manual
  - id: import-namespace.namespace-optional-warn
    rule: >-
      Without `namespace` lint warns — the path-derived namespace is deprecated.
    enforcement: manual
  - id: import-namespace.duplicate-ids-after-link-are-error
    rule: >-
      Duplicate ids after link are an error.
    enforcement: manual
  - id: import-namespace.no-dual-link-model
    rule: >-
      `!include`, glob includes and `.dashinclude` bundles are removed once the import resolver
      ships; legacy `connect { flow "path" }` goes with them.
    enforcement: manual
  - id: import-namespace.resolved-units-not-paths
    rule: >-
      The document model carries resolved units, not paths; the product stdlib root is always
      added to the resolution roots.
    enforcement: manual
  - id: import-namespace.diagram-import-implies-no-data-nodes
    rule: >-
      A diagram `import` does not imply data nodes; producer ids need a `flows` import.
    enforcement: manual

supersedes:
  - language/document/modules-using-import
  - language/document/file-includes-and-stdlib
superseded_by: []
depends_on: []
related:
  - target: language/document/file-includes-and-stdlib
    kind: complements
  - target: language/document/authoring-layers
    kind: complements
  - target: language/document/document-compile-pipeline
    kind: complements
  - target: data/dataflow/report-page-data-flow
    kind: complements
  - target: language/syntax/single-unit-file-type
    kind: complements
  - target: language/document/runtime-directive
    kind: complements
  - target: presentation/layout/dashlayout-include
    kind: complements
  - target: presentation/layout/toolbar-ref-and-layout-board
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ModuleHeaderParser.fs
        member: ModuleHeaderParser.parse
      role: enforces
      invariants: [import-namespace.kind-filtered-import-with-alias]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ModuleHeaderParser.fs
        member: ModuleHeaderParser.resolveImportKind
      role: enforces
      invariants: [import-namespace.kind-filtered-import-with-alias]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ModuleImportResolver.fs
        member: ModuleImportResolver.resolve
      role: enforces
      invariants:
        - import-namespace.duplicate-ids-after-link-are-error
        - import-namespace.resolved-units-not-paths
        - import-namespace.diagram-import-implies-no-data-nodes
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ModuleImportResolver.fs
        member: ModuleImportResolver.warnMissingNamespace
      role: enforces
      invariants: [import-namespace.namespace-optional-warn]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ModuleImportGuard.fs
        member: ModuleImportGuard.rejectModuleImportInBody
      role: enforces
      invariants: [import-namespace.import-header-only]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentCompilePipeline.fs
        member: DocumentCompilePipeline.resolveImports
      role: enforces
      invariants:
        - import-namespace.no-dual-link-model
        - import-namespace.import-header-only
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentCompilePipeline.fs
        member: DocumentCompilePipeline.compileScopeFlows
      role: subject
      invariants: [import-namespace.no-dual-link-model]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/UnitIndex.fs
        member: UnitIndex.build
      role: enforces
      invariants: [import-namespace.resolved-units-not-paths]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Project/DashSpecProjectConfig.fs
        member: DashSpecProjectLocator
      role: subject
      invariants: [import-namespace.resolved-units-not-paths]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/Parsing/SpecLibraryComposer.cs
        member: SpecLibraryComposer.Load
      role: enforces
      invariants: [import-namespace.resolved-units-not-paths]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/UnitProjector.fs
        member: PaletteDocument
      role: subject
      invariants: [import-namespace.resolved-units-not-paths]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Lexing/DashSpecKeywords.fs
        member: DashSpecKeywords
      role: subject
      invariants: [import-namespace.import-header-only]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/ModuleHeaderParserTests.fs
        member: rejects duplicate namespace
      role: enforces
      invariants: [import-namespace.namespace-once]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/ModuleHeaderParserTests.fs
        member: parses namespace and kind import with alias
      role: enforces
      invariants: [import-namespace.kind-filtered-import-with-alias]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/ModuleHeaderParserTests.fs
        member: parses from namespace import block with braces and property-style alias
      role: enforces
      invariants: [import-namespace.kind-filtered-import-with-alias]
---

## Compiler shape

| Stage | Responsibility |
|-------|----------------|
| **Front** | Parse units → **symbol table** (`namespace` + `import`) → link into registries (replaces `!include`) |
| **Middle** | `DocumentCompilePipeline`: `compileScopeFlows` → document phases |
| **Back** | `DashboardDocument`, `WiringGraph`, diagnostics, optional emitted bundle |

Entry: `@dashboard` / `@tab` module (`.dashspec` today; `.dspec` rename is optional follow-up).

## `import` vs `use`

| Keyword | Where | Meaning |
|---------|-------|---------|
| **`import`** | **Module header only** | Pull symbols of a given **kind** from another **namespace** |
| **`use`** | Inside `connect`, diagram, extensions, transforms | Bind palette / presentation / provider / preset (`use palette demo_apps`, `use heatmap_tall`) |

## Module header

Immediately after `@tab` / `@dashboard` id and before `runtime` (strict order):

```text
@tab stakeholder

namespace Demo.Stakeholder

import diagrams from Demo.Stakeholder.Diagrams as stk
import layouts from Demo.Stakeholder.Layouts
import flows from Demo.Report as report_flow

runtime { … }
configuration { … }
connect { … }
report { … }
```

## `import` — by kind

Reads **what → from where → optional short name** (declarative / SQL-like, not C# `using Alias = …`):

```text
import <kind> from <namespace> [as <alias>]
```

| Part | Meaning |
|------|---------|
| `<kind>` | Unit family to import (registry below). Enables **mixed units in one file**: consumer imports only `diagrams`, not layouts/types in the same namespace. |
| `<namespace>` | Dotted logical name or stdlib root (`Std.Charts`). |
| `as <alias>` | Optional qualifier for references (`stk.activity_5min`). If omitted, default qualifier = **last segment** of `<namespace>` (e.g. `Diagrams.activity_5min`). |

**Stdlib** (replaces `!include "<presentation/…>"`):

```text
import presentations from Std.Charts as pres
```

### Kind registry (`<kind>`)

Extensible registry (like `FlowGraphKindRegistry`). v1:

| `<kind>` | Unit roots | Symbols in table |
|----------|------------|------------------|
| `diagrams` | `@diagram` | diagram ids |
| `layouts` | `@layout` | layout ids |
| `presentations` | `@presentation` | presentation ids |
| `tooltips` | `@tooltip` | tooltip ids |
| `types` | `@types` / `type` | row type ids |
| `flows` | `@flow` | flow module + **inner** `source`/`transformer` node ids for data-flow LHS |
| `palettes` | `@palette` | palette ids |

## Referencing

```text
diagram ref stk.activity_5min
```

Data flow (LHS = dashflow node; RHS = `card.<id>.<slot>` per `data/dataflow/report-page-data-flow`):

```text
import flows from Demo.Report as flow

data flow
  flow.Activity5min -> card.activity_5min.rows
end data flow
```

Diagram `import` does **not** imply data nodes; need `flows` import for producer ids.

## Mixed compilation units

A single file may declare `namespace X` and contain several `@diagram`, `@layout`, `@types`, …
blocks. Consumers choose what they need:

```text
import diagrams from Demo.Stakeholder.Shared as d
import types from Demo.Stakeholder.Shared as t
```

Only the requested kind enters that consumer's symbol table.

## Migration

| From | To |
|------|-----|
| `!include "diagrams/foo/*.dashdiagram"` | `namespace` on units + `import … diagrams from …` |
| `connect { flow "flows/x.dashflow" }` | `import flows from Demo.X as f` + `connect { use flow f }` (connect syntax follow-up) |
| Multiple extensions | Optional single extension; **not required** with namespaces |

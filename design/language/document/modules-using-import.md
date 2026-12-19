---
type: ADR
schema_version: 2
title: "Document modules: `using` / `import` instead of preprocessor `!include`"
description: >-
  Every `@`-root file is a compilation unit with an export surface, a project defines which files
  exist, and an entry module is linked from the symbols it uses instead of eagerly expanding glob
  includes.
status: superseded
implementation: >-
  Phase 1 was in code and Phase 2 (project membership) was specified when the decision was
  accepted. Migration plan of the source: Phase 0 — documentation and a lint warning on glob
  `!include` / `import`; Phase 1 — dual mode (legacy eager expand and a closure built from
  `using`); Phase 2 — new semantics by default, `*.dashproject` owns membership and a lint error on
  envelope glob; Phase 3 — removal of the preprocessor. At migration none of the named
  implementation points is found: no DocumentModuleParser, IncludeExpander, IncludeMembership,
  TryModuleInclude, ModuleIncludeState, ModuleLinker, EnvelopeAst or LinkOnlyReferencedDiagramUnits,
  no `DS-USE*` rule, no `.dashproject` file. The repository moved to the unit model of
  language/document/one-language and language/document/import-namespaces: a file is
  `module <kind> <id>`, imports are `import <kind> from <Namespace>`, `!include` and `@`-roots are
  removed. What remains of the idea: consumption is scanned by ReportReferenceScanner
  (scanReportBody, scanModuleText) and imports are resolved by ModuleImportResolver and UnitImport;
  DashboardComposer and DashboardDocument keep the resolved dictionaries. The planned file split
  (IncludeExpander → ModuleLinker, using directives in DocumentModuleParser) and the sample and
  test plan of the source are not carried into the body.
language: en-US
tags: [dashspec, adr, document]

dod:
  domain: language
  object: document
  decision: modules-using-import

boundaries:
  why: >-
    Module envelope parsing (`language/document/authoring-layers`, Layer 2) treated file attachment
    as preprocessor expansion: `!include "path"` or `import "path"` resolved a path or glob, read
    every matching file and merged it into side-effect registries. Cards consumed presets by
    symbolic reference with no explicit import edge, and every glob match was parsed eagerly, so
    one broken `.dashdiagram` in a folder glob broke the whole module; registries were confused with
    the usage graph; duplicate ids met after a flat merge; nothing told what a module depends on.
    The platform direction was a unified `import` with logical paths, deprecating document-level
    `!include` for new authoring.
  when: >-
    Applies to linking of `@`-root files into an entry `@dashboard` / `@tab` module. Not in scope:
    `extensions { import … from "…dll" }` — plugin assembly load (`language/extension-block/plugins`,
    `plugins/plugin-kernel/families-and-microkernel-host`), a different `import` namespace; the
    runtime data plane — `connect { flow "…" }`, `@flow`, nested `flow` (`data/dataflow/data-plane`,
    `data/dataflow/flow-composition-subprocess`) — unchanged except that flow and type units are
    linked via the same module graph; `include_once` and zip archives, which remain non-goals of
    `language/document/file-includes-and-stdlib`. Fragment-level `include diagram` inside a
    `.dashdiagram` stays intra-fragment composition until a follow-up unifies fragment includes
    with the same linker.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Document/ReportReferenceScanner.fs
      - src/DashSpec.Modeling.Parse/Document/ReferenceScanSkip.fs
      - src/DashSpec.Modeling.Parse/Document/ModuleImportResolver.fs
      - src/DashSpec.Modeling.Parse/Document/ModuleImportGuard.fs
      - src/DashSpec.Modeling.Parse/Document/ModuleHeaderParser.fs
      - src/DashSpec.Modeling.Parse/Document/UnitImport.fs
      - src/DashSpec.Modeling.Parse/Document/UnitIndex.fs
      - src/DashSpec.Modeling.Parse/Document/DashboardComposer.fs
    exclude:
      - src/DashSpec.Modeling.Parse/DataFlow/**

decision:
  what: >-
    Each canonical `@`-root file is a compilation unit with a defined export surface. A project
    defines the membership universe — which files exist in the authoring package. An entry module
    (`@dashboard` / `@tab` referenced from the catalog) declares what it consumes primarily through
    use sites (`report`, `connect`); the linker parses only the units needed for that consumption,
    within the universe. Explicit envelope `using` / `import` edges remain for attach — types,
    flow and layout not inferable from the report, narrowing, and IDE / review — not as a second
    copy of project membership. Preprocessor glob merge is deprecated in the module envelope with
    phased removal; glob belongs in the project file with the same semantics as today's membership
    expand: a deterministic path set with no merge order. The default rule: consumption is the
    transitive closure of use sites intersected with the project universe, and unused files in
    membership are not parsed for that entry. Explicit `using` does not replace `connect` or flow
    edges.
  trade_off: >-
    Hybrid demo specs must enumerate diagrams (or use a codemod) — more lines than one glob. The
    parser and linker need a DAG, cycle detection and duplicate diagnostics; the IDE needs
    go-to-definition, find references and a quick-fix “add using”.

alternatives: []

invariants:
  - id: module-import.consumption-closure-of-use-sites
    rule: >-
      Consumption is the transitive closure of use sites intersected with the project universe;
      unused files in membership are not parsed for that entry, so an excluded or unreferenced
      broken draft does not fail the module.
    enforcement: manual
  - id: module-import.duplicate-export-is-error
    rule: >-
      Two units of one closure exporting the same id is an error (`DS-USE003`) naming both paths;
      it is fixed by renaming an export or splitting projects.
    enforcement: manual
  - id: module-import.missing-export-is-error
    rule: >-
      A missing export is an error — `DS-USE002: unknown diagram 'foo'` — fixed in the report, the
      membership or the attach edges.
    enforcement: manual
  - id: module-import.export-ids-are-flat
    rule: >-
      Author-facing symbol spaces are flat: export ids are global within the entry module's resolved
      closure; there is no `namespace foo { }` block for DashSpec symbols, and project membership
      is not a namespace.
    enforcement: manual
  - id: module-import.membership-is-inventory
    rule: >-
      Project membership is inventory, not report DSL: it bounds which files may contribute exports
      and never pastes file contents into the dashboard.
    enforcement: manual
  - id: module-import.glob-leaves-the-envelope
    rule: >-
      Glob in the module envelope is deprecated; from Phase 2 an envelope glob is an error
      (`DS-USE001`) that points to `dashproject` or the federation project.
    enforcement: manual
  - id: module-import.using-does-not-replace-connect
    rule: >-
      `using` links diagram, layout, types and tooltip units only; it does not replace `connect`
      or flow edges.
    enforcement: manual

supersedes: []
superseded_by:
  - language/document/import-namespaces
depends_on: []
related:
  - target: language/document/file-includes-and-stdlib
    kind: constrains
  - target: language/document/authoring-layers
    kind: constrains
  - target: compiler/modeling-execution/split-fsharp
    kind: complements
  - target: data/dataflow/data-plane
    kind: complements
  - target: data/types/dashflow-type-system
    kind: complements
  - target: data/dataflow/flow-composition-subprocess
    kind: complements
  - target: language/extension-block/plugins
    kind: complements
  - target: plugins/plugin-kernel/families-and-microkernel-host
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportReferenceScanner.fs
        member: ReportReferenceScanner.scanReportBody
      role: enforces
      invariants: [module-import.consumption-closure-of-use-sites]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportReferenceScanner.fs
        member: ReportReferenceScanner.scanModuleText
      role: enforces
      invariants: [module-import.consumption-closure-of-use-sites]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ModuleImportResolver.fs
        member: ModuleImportResolver
      role: subject
      invariants:
        - module-import.consumption-closure-of-use-sites
        - module-import.using-does-not-replace-connect
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/UnitImport.fs
        member: UnitImport
      role: subject
      invariants: [module-import.consumption-closure-of-use-sites]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DashboardComposer.fs
        member: DashboardComposer
      role: subject
      invariants: [module-import.consumption-closure-of-use-sites]
---

## Vocabulary

| Term | Meaning |
|------|---------|
| **Compilation unit** | One file, one `@` root (`@dashboard`, `@tab`, `@diagram`, `@types`, `@flow`, `@layout`, …) per `language/document/file-includes-and-stdlib` |
| **Module** (document) | `@dashboard` / `@tab` envelope + its direct `using` edges + transitive units |
| **Export** | Named symbols made visible to importers (see table below) |
| **`using`** | Preferred keyword: bring exports from a unit into importers' scope (or qualified) |
| **`import`** | Accepted alias for `using` at document envelope; **canonical path form** `import "logical/or/relative/path"` |
| **Project membership** | Set of compilation-unit paths (and optional globs) for one authoring package — slnx / `Compile Include` mental model |
| **Universe** | Expanded membership: all paths after glob expand + `.dashinclude` expand; **exclude** subtracts paths |
| **Consumption** | Symbols and unit paths an entry module actually needs — derived from use sites + `connect` + explicit attach edges |

## Export surface by unit kind

| Unit root | File extension | Exported symbols (v1) |
|-----------|----------------|------------------------|
| `@diagram <id>` | `.dashdiagram` | Diagram preset id = `<id>` |
| `@types …` / `type` blocks | `.dashtype` | Each `type <Name>` |
| `@flow <id>` | `.dashflow` | Flow graph id = `<id>` (for `connect { flow … }` / cross-ref) |
| `@layout <id>` | `.dashlayout` | Layout board id = `<id>` |
| `@presentation <id>` | `.dashpresentation` | Presentation preset id |
| `@tooltip <id>` | `.dashtooltip` | Tooltip id |
| `.dashinclude` bundle | `.dashinclude` | **Deprecated** — migrate to `files` in `dashproject` or delete (`language/document/authoring-layers` follow-up) |

Stdlib paths `import "<presentation/heatmap_tall>"` (`language/document/file-includes-and-stdlib`)
resolve to built-in units with the same export rules.

## Project membership (Phase 2)

Membership is **inventory**, not report DSL. It does **not** mean “paste file contents into the
dashboard”. Operations on the set:

| Operation | Meaning |
|-----------|---------|
| **Path** | One compilation-unit file (extension optional; same rules as `SpecFragmentPaths`) |
| **Glob** | Expand to paths under a directory; `*` one level; lex sort for deterministic CI diff |
| **Exclude** | Remove paths from the current set (glob or explicit path); enables drafts in-tree without a second folder |

**Canonical surface (v1):** sidecar `*.dashproject` next to catalog / entry spec, or equivalent
**federation** `AuthoringProject` graph (`compiler/modeling-execution/split-fsharp`,
`DashSpecProject`).

```text
dashproject demo_soak
  root = "samples/demo"

  files
    diagrams/*.dashdiagram
    demo-rows.dashtype
    flows/demo-report.dashflow
    exclude diagrams/_scratch/**
  end files
end dashproject
```

- **`files` / `end files`** — positive entries only (paths or globs), one per line; no `include`
  verb required.
- **`exclude`** — optional; applied after all positive entries are expanded (MSBuild `Remove`
  style).
- **`.dashinclude`** — legacy positive bundle; migrates to `files` lines or `.dashmod` re-export
  index (optional).

Phase 1 may still list membership on the envelope (`!include` / `using "glob"`).

## How the consumer declares consumption

The **consumer** is the entry `@dashboard` or `@tab` module (the `.dashspec` catalog points at). It
does **not** re-declare the whole file list if project membership already defines the universe.

| Channel | Declares | Linker behavior |
|---------|----------|-----------------|
| **`report` body** | Diagram preset ids (`diagram <id>`), row shapes (`rows <Type>` / `input rows from <node>.<port>` scan) | Resolve ids against exports from paths in **universe**; parse only **referenced** `.dashdiagram` units when `LinkOnlyReferencedDiagramUnits` (default) |
| **`connect`** | `flow "…"`, `use palette …`, layout boards | Load linked `@flow` / layout / palette paths; flow unit may have its own internal edges |
| **Explicit attach** | `using "demo-rows.dashtype"`, `using flow "…"`, `using diagram <id> from "…"` | Required when multiple type files exist and report does not disambiguate; optional for documentation; validates id ↔ path for selective diagram attach |
| **Catalog / tab ref** | `tab … dashspec "other.dashspec"` | Child tab module has **its own** consumption closure; parent does not inherit child's diagram registry (open: shared project only) |

Explicit per-diagram `using` lines are **not** required when membership + reference scan suffice.

`LinkOnlyReferencedDiagramUnits` (default runtime) parses only report-referenced `.dashdiagram` files
from the universe; types / flow / layout units required by `connect` or explicit `using` are still
loaded.

## Namespaces and qualifiers

Export id = `@diagram <id>`, `type <Name>`, `@flow <id>`, etc. — **global within the entry module's
resolved closure**. Disambiguation when two units export the same id: **Error** (`DS-USE003`) with
both paths. Optional **qualified use** at reference sites (v1.1+), not a separate namespace system:

```text
diagram ref heatmap stakeholder.peak_apps_heatmap
```

Qualifier prefix is an **import alias or module label** (e.g. tab id / bundle name), not a nested
scope declaration. `using stakeholder as s` syntax is deferred until a real clash forces it.

The platform `LogicalPath` resolves **physical / workspace location** for a federation `import`; it
is **not** a DashSpec author namespace and must not be conflated with `diagram` preset ids.

## Envelope syntax (target)

`using` / `import` appear in the module envelope **after** `configuration`, **before** `connect` and
`report` (order preserved for readability; linker order is a DAG, not source order).

```text
@dashboard demo_soak
  runtime
    manifest = "demo.toml"
  end runtime

  configuration
    sqldialect = tsql
    palette = "palettes/demo-apps.dashpalette"
  end configuration

  using types "demo-rows.dashtype"
  # diagrams: consumed via report references; membership in demo_soak.dashproject (Phase 2)

  connect
    use palette demo_apps
    flow "flows/demo.dashflow"
    layout grid
      columns = 12
      gap = 16
    end grid
  end connect

  report
    …
  end report
end dashboard
```

**Forms (normative target):**

1. **Path import (re-export all exports of unit)** — `using "demo-rows.dashtype"` or
   `import "diagrams/peak-apps-heatmap.dashdiagram"`.
2. **Selective import** — `using diagram <id> from "relative/path.dashdiagram"` (id must match
   `@diagram` in file; linker validates).
3. **Qualified use (optional v1.1)** — `diagram ref heatmap stakeholder.peak_apps_heatmap` when
   multiple imports could clash; if omitted, unqualified id must be unique in the dependency
   closure.

**Glob in envelope (Phase 1 compat)** — same expand / link semantics as project `files`.

## Name resolution

| Use site | Rule |
|----------|------|
| `diagram … <id>` (in report) | `<id>` exported from a `.dashdiagram` in **universe**; defining unit parsed if referenced (or explicitly attached) |
| `rows <TypeName>` / row scan | `<TypeName>` from a `.dashtype` in universe (attach types file if ambiguous) |
| `connect { flow "path" }` | Links `@flow` at path (must be in universe or stdlib) |
| Duplicate export id in closure | **Error** with both defining paths |
| Missing export | **Error**: `DS-USE002: unknown diagram 'foo'` (fix report, membership, or attach) |

Resolution is **lazy**: parse only units needed for **consumption** ∩ **universe**; membership alone
does not parse every file.

## Compiler pipeline (target)

```text
LoadProject(dashproject | federation) → Universe (paths ± exclude)
ParseEnvelope(text) → EnvelopeAst (attach edges + connect + report body)
ScanConsumption(report, connect) → referenced diagram ids, row types, flow paths
SelectUnits(universe, consumption, attach) → unit paths to parse
TopologicalParse(units) → per-unit ParseDocument (existing @-root parsers)
LinkSymbols(module, units) → ResolvedModuleDiagrams, ResolvedRowTypes, …
ParseReportBody(report, linked scope)
```

`DashboardComposer` and Core `DashboardDocument` keep the same **resolved dictionaries** at the
boundary (`compiler/modeling-execution/split-fsharp`); only **how** those dictionaries are populated
changes.

## Relationship to data plane

| Layer | Linking mechanism |
|-------|-------------------|
| Diagram / layout / types / tooltips | **Document modules** (`using`) — this decision |
| Sources, transformers, wires | **`@flow`** graph inside linked flow unit (`data/dataflow/data-plane`) |
| Card inputs | Ports wired in flow + card `input` / legacy `datasource` migration |

No change: `using` does **not** replace `connect` or flow edges.

## Analyzer rules (initial set)

| Code | Severity | Condition |
|------|----------|-----------|
| `DS-USE001` | Warning → Error | Glob in `!include` / `import` |
| `DS-USE002` | Error | Unknown symbol at `diagram ref` / `rows` |
| `DS-USE003` | Error | Duplicate export in closure |
| `DS-USE004` | Error | Cycle in `using` graph |
| `DS-USE005` | Warning | `!include` deprecated |

## Open questions

1. **`.dashmod` bundle** — optional re-export index inside universe vs only `files` + consumption
   scan?
2. **Tab modules** — shared `dashproject` for catalog tree vs per-tab project; child tab closure
   independent (current decision) but shared universe default?
3. **LogicalPath** — exact mapping to the platform `import` (single resolver package shared with
   other DSLs); distinct from flat diagram/type ids.
4. **Row-type attach** — auto-load sole `.dashtype` in universe vs always require
   `using types "…"` when multiple type files exist.

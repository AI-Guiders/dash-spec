---
type: ADR
schema_version: 2
title: "Modeling vs Execution — product DSL split (F# parse)"
description: >-
  The DashSpec grammar moves into F# DashSpec.Modeling packages (parse, IR SSOT,
  validation); C# DashSpec.Execution packages keep the mechanics and only consume the IR.
status: accepted
implementation: >-
  Verified at migration. Present: DashSpec.Modeling.Core and DashSpec.Modeling.Parse (F#),
  DashSpec.Execution.Core / .Runtime / .Compilation (C#), the facade DashSpecParser.Parse,
  DashboardComposer, DashboardValidationBridge, SpecResolver, QueryCompiler,
  MatrixPayloadBuilder, the language backend DashSpecLanguageBackend with LanguageIds.Dashspec.
  The migration phases M0–M8 of the original (scaffold, Modeling.Core, parse pilot,
  Execution.Core extraction, `.dashspec` port, fragment roots, C# parser removal, validation,
  language backend) are recorded as complete in it. Drift: the DashSpec.Core shim is removed
  (no project file, no tracked sources); DashSpec.Execution.Catalog and
  DashSpec.Modeling.Validation are not in the tree; no type named DashSpecDocument was found —
  the document type is DashboardDocument in Modeling.Parse with a C# alias in
  DashSpec.Compiler.Contract; DocumentModelMapper, DocumentParseBridge, DashSpecExecutionPipeline,
  ModuleParseRegistration, DocumentModuleParser, DashboardShellParser, SpecIncludeResolver,
  LanguagePathRules and CdpLanguageResolverHost are not in the tree.
language: en-US
tags: [dashspec, adr, compiler, modeling, execution, fsharp]

dod:
  domain: compiler
  object: modeling-execution
  decision: split-fsharp

boundaries:
  why: >-
    DashSpec.Core mixed declare-time and runtime concerns in one C# assembly: hand-rolled
    recursive-descent parsers with TryKeyword chains (about 8.5k LOC), IR records with nullable
    optional children and runtime throws instead of an algebraic IR boundary, throw-on-error
    diagnostics, and parse/IR sharing a package with session builders and SQL compile inside
    the platform. F# is chosen by the language-affinity first principle (hard model → F#,
    mechanics → C#); the product-specific consequences are an algebraic block/module grammar
    (DU + exhaustive match instead of TryKeyword ladders), diagnostic accumulation (ref list,
    partial AST) instead of throw-on-error, a product-owned token lexer instead of a forced fit
    to the federation line-level BlockReader, and Host / Blazor / connectors staying idiomatic
    C# with [<CLIMutable>] or a thin mapper at the boundary.
  when: >-
    Applies inside the dash-spec repository only: the Modeling / Execution seam for the
    `.dashspec` / `.dashdiagram` / … grammar, which stays owned in-repo. Out of scope until
    Studio ships: merging `.dashspec` into federation `*.{quarry}.gdl` or GDL edition branding,
    rewriting Host, connectors or EF in F#, mandatory CDP integration, a dependency on the
    federation `BlockReader` / Authoring block kit, deleting the C# `DashboardDocument` in v1
    of the split, and any public authoring narrative.
  where:
    include:
      - src/DashSpec.Modeling.Core/**
      - src/DashSpec.Modeling.Parse/**
      - src/DashSpec.Execution.Core/**
      - src/DashSpec.Execution.Runtime/**
      - src/DashSpec.Execution.Compilation/**
      - src/DashSpec.Modeling.Language.Adapters.DashSpec/**
      - tests/DashSpec.Modeling.Parse.Tests/**
    exclude: []

decision:
  what: >-
    Package prefix (normative): `DashSpec.Modeling.*` — F#, grammar, AST SSOT, parse,
    validation, conformance vectors; `DashSpec.Execution.*` — C#, resolve, bind, session, query
    compile, runtime payloads, connectors. Dependency rule: `DashSpec.Execution.*` →
    `DashSpec.Modeling.*`; never a second authoritative AST in Execution. Surfaces and
    `DashSpec.Host` remain Execution consumers and do not own
    grammar. `DashSpec.Core` is a transitional shim (re-exports Execution + Modeling interop)
    until consumers update package refs, then removed. Modeling owns the document spine, the
    file-kind DU, `DashSpecDiagnostic`, `SourceSpan` (Modeling.Core), all parsing and lexing
    including the include graph at the parse boundary (Modeling.Parse), and optionally
    cross-file validation (Modeling.Validation, v2). There is one Modeling parse entry per
    root kind, on a product-owned lexer and token layer (`@` roots, `end kind id`,
    `end on click`, same-line properties). Execution owns `SpecResolver`, the effective model
    merge, `DashSpecWorkspaceIndex`, `DashSpecProject` orchestration, filter bind, payload
    builders, `QueryCompiler`, connectors and the surfaces; it maps Modeling IR to runtime
    DTOs and does not re-parse text except through Modeling APIs. Federation boundary is a
    reference, not a merge: no dependency on the federation block kit, no copied `GdlFragment`,
    no adoption of federation quarry names. Public API: v0 consumers (`DashSpecParser.Parse`,
    `DashboardDocument`) stay on the `DashSpec.Execution.Core` facade; the C# `DashboardDocument`
    is a projection or `[<CLIMutable>]` export, not a second SSOT. Interop: F# types cross to
    C# as `[<CLIMutable>]` records or through an explicit mapper module in Execution.Core; F#
    tests own the conformance vectors; C# integration tests stay on Execution facades.
    Migration is non-big-bang: new grammar lands in F# Modeling from the pilot phase on, C#
    parsers are touched only for bugfix until ported.
  trade_off: ""

alternatives: []

invariants:
  - id: modeling-execution.execution-depends-on-modeling
    rule: >-
      `DashSpec.Execution.*` depends on `DashSpec.Modeling.*`; there is never a second
      authoritative AST in Execution.
    enforcement: manual
  - id: modeling-execution.grammar-owned-by-modeling
    rule: >-
      Grammar, AST SSOT, parse and validation of the roots are owned by the F# Modeling
      packages; Execution does not re-parse text except through Modeling APIs.
    enforcement: manual
  - id: modeling-execution.surfaces-do-not-own-grammar
    rule: >-
      Surfaces and `DashSpec.Host` are Execution consumers and do not own grammar.
    enforcement: manual
  - id: modeling-execution.one-parse-entry-per-root
    rule: >-
      There is one Modeling parse entry per root kind on a product-owned lexer and token layer;
      no dependency on the federation line-level `BlockReader`.
    enforcement: manual
  - id: modeling-execution.facade-stable-for-consumers
    rule: >-
      v0 consumers (`DashSpecParser.Parse`, `DashboardDocument`) stay on the
      `DashSpec.Execution.Core` facade; the C# `DashboardDocument` is not a second SSOT.
    enforcement: manual
  - id: modeling-execution.fs-tests-own-conformance
    rule: >-
      F# tests own the conformance vectors (`tests/DashSpec.Modeling.Parse.Tests`); C#
      integration tests stay on `Execution.*` facades.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: compiler/modeling-execution/language-affinity
    kind: extends
  - target: host/surface-blazor/platform-surfaces-viewer-split
    kind: complements
  - target: language/document/file-includes-and-stdlib
    kind: complements
  - target: language/document/authoring-layers
    kind: complements
  - target: language/block-grammar/end-blocks-page-toolbar
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/Parsing/DashSpecParser.cs
        member: DashSpecParser.Parse
      role: enforces
      invariants: [modeling-execution.facade-stable-for-consumers]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DashboardComposer.fs
        member: DashboardComposer.parse
      role: enforces
      invariants:
        - modeling-execution.one-parse-entry-per-root
        - modeling-execution.grammar-owned-by-modeling
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DashboardValidationBridge.fs
        member: DashboardValidationBridge
      role: enforces
      invariants: [modeling-execution.grammar-owned-by-modeling]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/Diagnostics.fs
        member: SourceSpan
      role: enforces
      invariants: [modeling-execution.grammar-owned-by-modeling]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Lexing/TokenReader.fs
        member: TokenReader
      role: enforces
      invariants: [modeling-execution.one-parse-entry-per-root]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/Resolution/SpecResolver.cs
        member: SpecResolver
      role: subject
      invariants: [modeling-execution.execution-depends-on-modeling]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/QueryCompiler.cs
        member: QueryCompiler
      role: subject
      invariants: [modeling-execution.execution-depends-on-modeling]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/MatrixPayloadBuilder.cs
        member: MatrixPayloadBuilder
      role: subject
      invariants: [modeling-execution.execution-depends-on-modeling]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Language.Adapters.DashSpec/DashSpecLanguageBackend.fs
        member: DashSpecLanguageBackend
      role: subject
      invariants: [modeling-execution.surfaces-do-not-own-grammar]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/TabEmbeddedDashboardMergeTests.fs
        member: TabEmbeddedDashboardMergeTests
      role: subject
      invariants: [modeling-execution.fs-tests-own-conformance]
---

## Package layout

```text
dash-spec repo (product platform)
├── src/DashSpec.Modeling.Core          F#  IR spine, diagnostics, source spans
├── src/DashSpec.Modeling.Parse         F#  lexer, token reader, block syntax, parsers
├── src/DashSpec.Execution.Core         C#  resolve, effective model, workspace index
├── src/DashSpec.Execution.Runtime      C#  bind, QueryCompiler, MatrixPayloadBuilder, …
├── src/DashSpec.Execution.Catalog      C#  dashcatalog, git sync (when split from Host)
├── src/DashSpec.Abstractions           C#  ports (IReportSession, …) — unchanged role
├── src/DashSpec.Host                   C#  web surface — thin
└── src/DashSpec.LanguageServer         C#  LSP host → calls Modeling.Parse + Execution.Core
```

The parsers of Modeling.Parse follow the file roots of
`language/document/file-includes-and-stdlib`.

## What Modeling owns (F#)

| Package | Owns | Replaces (transitional C#) |
|---------|------|----------------------------|
| `DashSpec.Modeling.Core` | Document spine, file-kind DU, `DashSpecDiagnostic`, `SourceSpan` | `Model/*` records → F# DU + `[<CLIMutable>]` export where C# needs records |
| `DashSpec.Modeling.Parse` | All `Parsing/*`, `Lexing/*`, include graph at parse boundary | ~8.5k LOC C# parsers |
| `DashSpec.Modeling.Validation` (optional v2) | Cross-file rules, layout scope, SQL-readonly lint at declare-time | `Validation/*`, parts of `Analysis/` |

File roots:

```text
.dashspec · .dashdiagram · .dashlayout · .dashpalette · .dashpresentation
.dashtransform · .dashinclude · .dashcatalog · .dashtooltip · …
```

One Modeling parse entry per root kind; product-owned lexer + token layer (`@` roots,
`end kind id`, `end on click`, same-line properties) — richer than the federation GDL
`BlockReader` (line-level `end keyword` only).

## What Execution owns (C#)

| Package | Owns | Stays C# because |
|---------|------|------------------|
| `DashSpec.Execution.Core` | `SpecResolver`, effective model merge, `DashSpecWorkspaceIndex`, `DashSpecProject` orchestration | IO, host integration, federation `AuthoringProjectLoader` interop |
| `DashSpec.Execution.Runtime` | Filter bind, chart/matrix payload builders, diagram plugin resolution | Runtime mechanics, connector calls |
| `DashSpec.Execution.Compilation` | `QueryCompiler`, parameterized SQL | Integrates with connectors |
| `DashSpec.Connectors.*` | SqlServer, … | Unchanged |
| `DashSpec.Host` / Studio | Surfaces | `host/surface-blazor/platform-surfaces-viewer-split` |

## Federation boundary (reference, not merge)

| | Federation (Authoring Guild) | DashSpec (this repo) |
|--|------------------------------|----------------------|
| Grammar | `*.{quarry}.gdl` | `.dashspec`, `.dashdiagram`, … |
| Modeling packages | `Platform.Modeling.Gdl.*` | `DashSpec.Modeling.*` |
| Block / parse kit | `BlockReader` (line-level; catalog quarries) | **not used** — premature; own token layer |
| Project imports | `AuthoringProjectLoader` / `GdlProject` | `DashSpecProject` may keep thin C# shim → federation |
| CDP LRC | `Platform.Execution.Language` + `Adapters.Gdl` | `DashSpec.Modeling.Language.Adapters.DashSpec` (product LRC backend) |

Lexical overlap (`end keyword`, `#` comments) is coincidental, not a shared library contract.
If GDL later needs token-aware blocks (`end card id`, `@` roots), federation **may** study
DashSpec Modeling — not the other way around.

## Public API (facade)

```csharp
// Execution facade — stable for Host, Studio, tests
public static class DashSpecParser
{
    public static DashboardDocument Parse(string text, string? specDirectory = null, …)
        => DashSpecExecutionPipeline.Parse(text, specDirectory, …);
}
```

Internal flow:

```text
text ──► Modeling.Parse ──► DashSpecDocument (F#)
              │
              ▼
        Execution.Core maps ──► DashboardDocument (C# record, transitional)
               │
               ▼
        Execution.Runtime / session
```

## External references

The same Modeling / Execution seam in the federation repositories:

- [Model Guild F# ownership, GUIDERS-FSHARP-ADR-0002](https://github.com/AI-Guiders/guiders-fsharp/blob/main/docs/adr/GUIDERS-FSHARP-ADR-0002-model-guild-fsharp-ownership.md)
  — federation Modeling/Execution precedent (pattern only).
- [Authoring Guild vs product grammars, GUIDERS-ADR-0048](https://github.com/AI-Guiders/guiders-platform/blob/main/docs/adr/GUIDERS-ADR-0048-authoring-quarry-family.md)
  — the product boundary: federation does not own dashspec bodies.
- [GUIDERS-FEDERATION-CONSTITUTION](https://github.com/AI-Guiders/guiders-platform/blob/main/docs/GUIDERS-FEDERATION-CONSTITUTION.md)
  — products are not federation SSOT.

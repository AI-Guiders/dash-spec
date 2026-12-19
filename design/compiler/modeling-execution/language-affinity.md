---
type: ADR
schema_version: 2
title: "Language affinity — Modeling (F#) vs Execution (C#)"
description: >-
  First principle for placing code: hard model work (parsing, algebraic IR, graph transforms,
  conformance) goes to F#, mechanics (orchestration, session, SQL, UI, connectors, deploy) to C#.
status: accepted
implementation: >-
  State at conversion. `DashSpec.Core` is dissolved; the tree has F# `DashSpec.Modeling.Parse`,
  `DashSpec.Modeling.Core` and `DashSpec.Modeling.Language.Adapters.DashSpec`, and C#
  `DashSpec.Execution.*` and `DashSpec.Presentation`. The facade `DashSpecParser.Parse` lives in
  `DashSpec.Execution.Core` and calls `DashboardComposer.parse`; for the Host the entry is the
  port `IReportCompiler` (a direct reference to `DashSpecParser` from `DashSpec.Host` is
  forbidden by the architecture test). There is no `DashSpec.Modeling.Validation` project:
  cross-file validation lives in `DashSpec.Modeling.Parse` (`Document/DashboardValidator.fs`,
  `Document/DashboardValidationBridge.fs`, `Layout/LayoutModuleScopeValidator.fs`,
  `DataSource/SqlReadOnlyValidator.fs`, `Syntax/DashSpecRuleChecks.fs`). The federation command
  path differs from the decision (see Changed by the code in the body): `dash.catalog.gdl`, `dashspec-studio.deck.gdl`,
  `DeckIds.g.cs`, any `*.g.cs` emit and the MSBuild regen are not in the tree. The command catalog
  is the embedded `plugins/DashSpec.Plugin.Commands/Resources/dash.commands.ds` parsed through
  the native AST by the hand-written class `DashCatalog` (namespace `DashSpec.Generated`,
  `plugins/DashSpec.Plugin.Commands/Catalog/DashCatalog.Host.cs`; its comment says it replaces the
  external gdl emit). The same class holds hand-maintained tables: `PhraseSlotCommands` repeats
  the aliases and phrase literals of the embedded module together with wire ids, `WireCommandIds`
  maps the aliases to wire ids that the module does not define, `PhraseSlotLabels` holds slot
  labels — parallel constants that the decision rejected; the code keeps them (see Changed by
  the code in the body).
  `DashCatalogEmitDriftTests` keeps the name but only checks that the embedded catalog parses
  (`plugins/command-catalog/emit-drift-gate` is deprecated). The CommandPlane packages are
  referenced by `DashSpec.Plugin.Commands` only
  (`LayerDependencyTests.Surface_Blazor_and_Host_must_not_reference_CommandPlane`). The
  `validate` CLI exists (`DashSpec.Cli`); there is no Studio application project in the tree
  (Studio is the plugin `plugins/DashSpec.Plugin.Studio`). The federation emit tooling and the
  Phase I–III sequence were not re-verified.
language: en-US
tags: [dashspec, adr, modeling-execution]

dod:
  domain: compiler
  object: modeling-execution
  decision: language-affinity

boundaries:
  why: >-
    DashSpec shipped ~8.5k LOC of hand-rolled C# parsers inside `DashSpec.Core` — `TryKeyword`
    ladders, nullable IR fields, throw-on-error diagnostics. The code works, but it fights the
    language: every new construct spreads across many files, optional children become null checks,
    graph-shaped resolve blurs with session mechanics. The federation had already decided the same
    for GDL and Notations: default F# where the module is mostly discriminated unions, parse →
    validate → IR pipelines, pure graph transforms and conformance vectors; default C# Execution
    where it is mostly IO, async, UI hosts, DI, MCP, publish/subscribe, Roslyn emit.
  when: >-
    Applies when adding or extending DashSpec code, to the package seam, and to what ships as an
    application. The split is language fit — not a product topology (viewer app vs authoring app vs
    Modeling app), not a branding exercise («what DashSpec means»), not a mandate to merge
    `.dashspec` into the federation GDL. Not covered: an abstract F# vs C# argument (the decision
    records fit, not a language shootout); «Modeling apps» or deployables split by model/mechanics —
    all apps are Execution; rewriting the federation CommandPlane or slash stack inside DashSpec;
    rewriting the Host or connector runtime in F#; merging the DashSpec grammar into the federation
    GDL; Studio v0 or Host features as a substitute for the infrastructure phases.
  where:
    include:
      - src/DashSpec.Modeling.Parse/**
      - src/DashSpec.Modeling.Core/**
      - src/DashSpec.Execution.Core/**
      - src/DashSpec.Execution.Runtime/**
      - src/DashSpec.Execution.Compilation/**
      - src/DashSpec.Presentation/**
      - plugins/DashSpec.Plugin.Commands/Commands/DashboardCommandCatalogExpander.cs
      - tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
    exclude: []

decision:
  what: >-
    Hard model → F#: lexing and parsing (token layers, block syntax, include graphs at the parse
    boundary), algebraic IR (discriminated unions, exhaustive cases, invariant laws), pure graph
    transforms (effective model merge, layout scope, cross-file validation), accumulated diagnostics
    (partial AST + error list, not exception-driven control flow), conformance vectors and property
    tests. Mechanics → C#: resolve orchestration, session, SQL compile, UI, connectors, deploy.
    Package prefixes on the same seam as the federation: `DashSpec.Modeling.*` (F# — grammar, IR as
    the single source of truth, parse, validation, conformance) and `DashSpec.Execution.*` (C# —
    resolve, bind, session, query compile, runtime, surfaces), with the dependency rule
    `DashSpec.Execution.*` → `DashSpec.Modeling.*`; Execution may hold CLIMutable projections or thin
    mappers at the seam and must not fork IR shapes — never a second authoritative AST in Execution.
    Every shipped executable or surface is C# Execution and consumes Execution APIs (Host, Studio,
    Language Server, the `validate` CLI, content repos); there are no Modeling applications —
    Modeling ships as libraries. Slash commands, channels, phrase slots, keyboard grammars and the
    CommandPlane registry, execute and completion come from the federation GDL and
    `Platform.Execution.*`: the product ships its command meaning as the embedded module
    `dash.commands.ds` (read through the native AST) and thin C# glue (context expanders,
    executors) and does not reimplement the mechanics stack. The stable consumer
    surface stays on Execution: `DashSpecParser.Parse(text, specDirectory, …)`; for the Host the
    entry is now the port `IReportCompiler` (`DashSpec.Compiler.Contract`, built-in plugin
    `language_ds`), and a direct reference to `DashSpecParser` from `DashSpec.Host` is forbidden by
    the architecture test (compiler/compiler/language-ds-plugin-and-stdlib-presets,
    quality/architecture-tests/surfaces-read-ir-must-not-parse). Surfaces and product apps ship
    only after the platform infrastructure slices are green. Federation and DashSpec share the
    language affinity, not a shared parse library.
  trade_off: ""

alternatives: []

invariants:
  - id: affinity.hard-model-in-fsharp
    rule: >-
      Lexing and parsing, algebraic IR, pure graph transforms, accumulated diagnostics and
      conformance vectors live in `DashSpec.Modeling.*` (F#). New grammar lands in F# Modeling;
      growing C# parsers or nullable record fields for new grammar is rejected in review.
    enforcement: manual
  - id: affinity.mechanics-in-csharp
    rule: >-
      Resolve orchestration, session, query compile, UI, connectors and deploy live in
      `DashSpec.Execution.*` and `DashSpec.Presentation` (C#). Every deployable is C# Execution;
      there are no Modeling applications.
    enforcement: manual
  - id: affinity.execution-depends-on-modeling
    rule: >-
      `DashSpec.Execution.*` depends on `DashSpec.Modeling.*`; Execution holds no second
      authoritative AST — CLIMutable projections and thin mappers at the seam only.
    enforcement: manual
  - id: affinity.platform-command-mechanics
    rule: >-
      Slash, CommandPlane, catalog and deck mechanics come from the federation GDL and
      `Platform.Execution.*`; the product adds its meaning as the embedded command module
      `dash.commands.ds` and thin C# glue. Reimplementing CommandPlane, slash completion or
      phrase-slot algebra is rejected in review. Hand-maintained tables for wire command ids,
      phrase-slot bindings and slot labels next to the embedded module (`DashCatalog.Host.cs`)
      are accepted.
    enforcement: manual
  - id: affinity.no-shared-parse-library
    rule: >-
      Federation and DashSpec share the language affinity rule, not a shared parse library: no
      BlockReader merge across the seam.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: compiler/modeling-execution/split-fsharp
    kind: complements
  - target: host/surface-blazor/platform-surfaces-viewer-split
    kind: complements
  - target: quality/architecture-tests/surfaces-read-ir-must-not-parse
    kind: complements
  - target: compiler/compiler/language-ds-plugin-and-stdlib-presets
    kind: complements
  - target: plugins/command-catalog/emit-drift-gate
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Construct.fs
        member: Construct
      role: subject
      invariants: [affinity.hard-model-in-fsharp]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
        member: DocumentProjector.parseDocument
      role: subject
      invariants: [affinity.hard-model-in-fsharp]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/Parsing/DashSpecParser.cs
        member: DashSpecParser.Parse
      role: subject
      invariants:
        - affinity.mechanics-in-csharp
        - affinity.execution-depends-on-modeling
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/DashboardCommandCatalogExpander.cs
        member: DashboardCommandCatalogExpander
      role: enforces
      invariants: [affinity.platform-command-mechanics]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/DashboardCatalogFlavor.cs
        member: DashboardCatalogFlavor
      role: subject
      invariants: [affinity.platform-command-mechanics]
---

## First principle

```text
Hard model     → F#     parse, AST, validation, graph algebra, conformance
Mechanics      → C#     resolve orchestration, session, SQL compile, UI, connectors, deploy
```

Mechanics does not mean «everything invented in DashSpec»: the command stack is federation
mechanics consumed by the product (next section).

## Deployables — all Execution

| Deployable | Role | Modeling? |
|------------|------|-----------|
| `DashSpec.Host` | web consumption viewer | **No** — consumes Execution session |
| `DashSpec Studio` | desktop authoring viewer | **No** — consumes Execution + Presentation |
| `DashSpec.LanguageServer` | LSP host | **No** — calls Modeling APIs through Execution/LSP glue |
| `dashspec validate` (roadmap) | CLI | **No** — orchestrates Modeling.Validate via Execution CLI |
| Product repos (demo, product) | `.dashspec` content + deploy | **No** — content only; platform NuGet for runtime |

There are **no Modeling applications**. Modeling ships as **libraries** referenced by Execution.
Now: the CLI is the project `DashSpec.Cli` (it has a `validate` command); there is no Studio
application project in the tree — Studio is the plugin `plugins/DashSpec.Plugin.Studio`.
Studio deck `.gdl` chrome is federation surface authoring
([GUIDERS-ADR-0055](https://github.com/AI-Guiders/guiders-platform/blob/main/docs/adr/GUIDERS-ADR-0055-surface-wpf-guild-deck-authoring.md))
— not DashSpec grammar; still not a Modeling deployable.

## Federation GDL mechanics (normative — not product-owned)

Product apps **consume** federation Execution; they do **not** own slash or CommandPlane
infrastructure.

```text
*.{quarry}.gdl  (catalog, deck, …)
        │  parse → quarry IR          Modeling (F# target; C# Authoring transitional)
        ▼
Platform.Execution.CommandPlane.*   registry · execute · completion · constructors
        │  emit --lang=cs (optional)  →  *.g.cs partials
        ▼
DashSpec C# Execution glue           context expanders · executors · session wiring
```

| Artifact | SSOT | DashSpec at decision time | Target consumer pattern |
|----------|------|---------------------------|-------------------------|
| `dash.catalog.gdl` | federation catalog quarry | runtime parse in `DashboardCatalog` | **emit** → `DashCatalog.g.cs` + MSBuild regen ([GUIDERS-ADR-0059](https://github.com/AI-Guiders/guiders-platform/blob/main/docs/adr/GUIDERS-ADR-0059-gdl-hyperlane.md) §10) |
| `dashspec-studio.deck.gdl` | federation deck quarry | `deck emit` → `DeckIds.g.cs` done | same |
| `.dashspec` / fragments | product grammar (compiler/modeling-execution/split-fsharp) | monolith `DashSpec.Core` | `DashSpec.Modeling.*` + `DashSpec.Execution.*` |

Emit tooling at decision time (transitional, not a unified `gdlc` yet):

| Quarry | CLI | Emitter |
|--------|-----|---------|
| `.catalog` | `authoring emit` ([authoring-toolchain](https://github.com/AI-Guiders/authoring-toolchain)) | `CatalogCatalogEmitter` |
| `.deck` | `deck emit` ([DeckEmit](https://github.com/AI-Guiders/guiders-assist)) | `Surface.Wpf.CodeGen` |

**Changed by the code (no separate decision).** Was: the product ships its meaning through
`dash.catalog.gdl` / `dashspec-studio.deck.gdl`, the emit produces `*.g.cs`, and hand-maintained
constants next to the source are rejected in review. Now: none of the `.gdl` files, `DeckIds.g.cs`
or any `*.g.cs` emit is in the tree. The command catalog is the embedded
`plugins/DashSpec.Plugin.Commands/Resources/dash.commands.ds`, parsed through the native AST by the
hand-written class `DashCatalog` (`plugins/DashSpec.Plugin.Commands/Catalog/DashCatalog.Host.cs`;
its comment says it replaces the external `dash.catalog.gdl` / `gdlc emit` codegen); the emit gate
(`plugins/command-catalog/emit-drift-gate`) is deprecated. The same class holds hand-maintained
tables — `WireCommandIds`, `PhraseSlotCommands`, `PhraseSlotLabels` — the kind of constants the
decision rejected.

A unified `gdlc` is an infrastructure follow-up, not a gate for the product Execution split.
**Gate:** MSBuild/CI regen for `.catalog.gdl` → `*.g.cs` and elimination of hand-duplicated catalog
partials (`DashboardCatalogFlavor`, binding constants) that drift from the GDL.

Product-only C# (correct Execution): `DashboardCommandCatalogExpander` — binds runtime context
(reports, pages, toolbar filters) to federation command ids. **Anti-pattern:** reimplementing
CommandPlane, slash completion, or phrase-slot algebra in DashSpec.

## Symptom rule (lint for reviews)

Default placement when adding or extending DashSpec code:

| Signal in the change | Belongs in |
|----------------------|------------|
| New keyword / block / `@` root / `end kind id` | `DashSpec.Modeling.Parse` (F#) |
| New card/tab/filter **shape** in IR | `DashSpec.Modeling.Core` (F#) |
| Cross-file scope / include cycle / layout law | `DashSpec.Modeling.Parse` (F#) — `Document/DashboardValidator.fs`, `Layout/LayoutModuleScopeValidator.fs`, `DataSource/SqlReadOnlyValidator.fs`, `Syntax/DashSpecRuleChecks.fs`; there is no `DashSpec.Modeling.Validation` project |
| Effective merge orchestration, file watcher, workspace index IO | `DashSpec.Execution.Core` (C#) |
| Filter bind, matrix payload, chart plugin pick | `DashSpec.Execution.Runtime` (C#) |
| Blazor component, WPF zone, WebView2 host wiring | `DashSpec.Execution.*` or `DashSpec.Presentation` (C#) |
| New slash command / phrase / channel / binding row | the embedded module `plugins/DashSpec.Plugin.Commands/Resources/dash.commands.ds` — **not** new C# registry tables; its wire ids and slot labels — the tables in `Catalog/DashCatalog.Host.cs` |
| Command executor / runtime context expansion | product C# partial + `Platform.Execution.CommandPlane` |
| Deck zone / preset id | at decision time `*.deck.gdl` + `deck emit`; no deck gdl or deck code is in the tree (Studio is the plugin `plugins/DashSpec.Plugin.Studio`) |

- **Anti-pattern (reject in review):** growing `DashSpec.Core/Parsing/*` or nullable record fields
  for new grammar — that extends hard model in the wrong language. Now the C# parser facade lives
  in `src/DashSpec.Execution.Core/Parsing/*`.
- **Anti-pattern (reject in review):** hand-maintained catalog constants parallel to the catalog
  source. At decision time the source was `dash.catalog.gdl` (emit or runtime parse from GDL);
  now it is the embedded `dash.commands.ds`, and the tables `WireCommandIds`,
  `PhraseSlotCommands`, `PhraseSlotLabels` in `DashCatalog.Host.cs` are the exception the code
  keeps (see *Changed by the code* above).
- **Transitional:** until phase M6 of the split
  (compiler/modeling-execution/split-fsharp), bugfix-only touch of C# parsers; new grammar lands in
  F# Modeling from M2 onward.

## Sequencing: infrastructure before applications

Surfaces and product apps ship only after platform infrastructure slices are green. Studio v0 and
Host slimming are **consumers** that prove the seam, not the driver of the Modeling/Execution split.

```text
Phase I — federation GDL consumer path (DashSpec + Studio)
  I1  catalog emit: dash.catalog.gdl → DashCatalog.g.cs + MSBuild/CI regen
  I2  eliminate dual catalog maintenance (runtime-only partials vs GDL)
  I3  deck emit already done (studio); document in gdlproj/csproj wiring

Phase II — DashSpec platform split (compiler/modeling-execution/split-fsharp)
  II1 Execution.* extract from DashSpec.Core (C# — can start before F#)
  II2 DashSpec.Modeling.* scaffold M0–M2 (F# pilot quarries)
  II3 Presentation extract (host/surface-blazor/platform-surfaces-viewer-split)

Phase III — surfaces (applications)
  III1 Studio v0: Execution + Presentation + generated catalog/deck
  III2 Host slim: consumption viewer; slash from generated catalog + CommandPlane
  III3 session parity tests (Host vs Studio Preview)
```

**Gate for Phase III:** Phase I catalog emit regen **done**; Phase II at least the `Execution.*`
package split + `DashSpecParser` facade stable. A Studio WebView2 → Host URL embed is **not**
acceptable as Report Preview done (host/surface-blazor/platform-surfaces-viewer-split).

A unified `gdlc` binary and the F# catalog parse (`Platform.Modeling.Catalog`) are **parallel
infrastructure** — they improve Phase I/II but do not block I1 if `authoring emit` + an MSBuild target
suffice.

## Relationship to federation

| | Federation | DashSpec (this product) |
|--|------------|-------------------------|
| Rule | [GUIDERS-FSHARP-ADR-0002](https://github.com/AI-Guiders/guiders-fsharp/blob/main/docs/adr/GUIDERS-FSHARP-ADR-0002-model-guild-fsharp-ownership.md) §13 | **Same rule** — this decision |
| Modeling packages | `Platform.Modeling.*` | `DashSpec.Modeling.*` |
| Execution packages | `Platform.Execution.*` | `DashSpec.Execution.*` |
| Grammar | `*.{quarry}.gdl` | `.dashspec`, `.dashdiagram`, … |
| Shared library | — | **No** BlockReader merge in M0–M6 (compiler/modeling-execution/split-fsharp §4) |

## Public API (stable consumer surface on Execution)

```csharp
// Host, Studio, tests, LSP — C# only
DashSpecParser.Parse(text, specDirectory, …);
```

Now: `DashSpec.Host` does not reference `DashSpecParser` — it reads `.ds` through the port
`IReportCompiler` (`DashSpec.Compiler.Contract`; compiler/compiler/language-ds-plugin-and-stdlib-presets).

Internal path: `text → Modeling.Parse → F# IR → Execution maps → session/runtime`.

## References

- [GUIDERS-FSHARP-ADR-0002 §13](https://github.com/AI-Guiders/guiders-fsharp/blob/main/docs/adr/GUIDERS-FSHARP-ADR-0002-model-guild-fsharp-ownership.md)
  — federation F# affinity rule (precedent)
- [GUIDERS-ADR-0059](https://github.com/AI-Guiders/guiders-platform/blob/main/docs/adr/GUIDERS-ADR-0059-gdl-hyperlane.md)
  — `gdlc` emit pipeline; `*.g.cs` consumer pattern
- [GUIDERS-ADR-0047 command catalog](https://github.com/AI-Guiders/guiders-platform/blob/main/docs/adr/GUIDERS-ADR-0047-command-for-doi.md)
  — `.catalog.gdl` quarry
- [authoring-toolchain](https://github.com/AI-Guiders/authoring-toolchain) — `authoring emit` for
  catalog
- [GUIDERS-ADR-0055](https://github.com/AI-Guiders/guiders-platform/blob/main/docs/adr/GUIDERS-ADR-0055-surface-wpf-guild-deck-authoring.md)
  — Studio deck `.gdl` chrome is federation surface authoring, not DashSpec grammar
- compiler/modeling-execution/split-fsharp — package map, migration M0–M8, federation boundary
- host/surface-blazor/platform-surfaces-viewer-split — platform vs surfaces; Presentation extract

---
type: ADR
schema_version: 2
title: "Language affinity — Modeling (F#) vs Execution (C#)"
description: >-
  First principle for placing code: hard model work (parsing, algebraic IR, graph transforms,
  conformance) goes to F#, mechanics (orchestration, session, SQL, UI, connectors, deploy) to C#.
status: accepted
implementation: >-
  Checked at conversion time. `DashSpec.Core` is dissolved; the tree has F# `DashSpec.Modeling.Parse`,
  `DashSpec.Modeling.Core` and `DashSpec.Modeling.Language.Adapters.DashSpec`, and C#
  `DashSpec.Execution.*` and `DashSpec.Presentation`; `DashSpecParser.Parse` stays on Execution.
  Differences from the text: there is no `DashSpec.Modeling.Validation` project (the symptom table
  names it); the command catalog in code is the `DashCatalog` class in the Commands plugin and the
  embedded `dash.commands.ds` module read by the native AST (`DashCatalogEmitDriftTests` works with
  `DashSpec.Generated`), not the `dash.catalog.gdl` shape the text describes — how the generated part
  is produced was not checked; the CommandPlane packages are referenced by the Commands plugin only
  (architecture test). The federation emit tooling and the Phase I–III sequence were not re-verified.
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
    `Platform.Execution.*`: the product ships `.catalog.gdl` / `.deck.gdl` meaning and thin C# glue
    (context expanders, executors) and does not reimplement the mechanics stack. The stable consumer
    surface stays on Execution: `DashSpecParser.Parse(text, specDirectory, …)`. Surfaces and product
    apps ship only after the platform infrastructure slices are green. Federation and DashSpec share
    the language affinity, not a shared parse library.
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
      `Platform.Execution.*`; the product adds its `.gdl` meaning and thin C# glue. Reimplementing
      CommandPlane, slash completion or phrase-slot algebra, and hand-maintained catalog constants
      parallel to the catalog SSOT, are rejected in review.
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
| Cross-file scope / include cycle / layout law | `DashSpec.Modeling.Validation` (F#) |
| Effective merge orchestration, file watcher, workspace index IO | `DashSpec.Execution.Core` (C#) |
| Filter bind, matrix payload, chart plugin pick | `DashSpec.Execution.Runtime` (C#) |
| Blazor component, WPF zone, WebView2 host wiring | `DashSpec.Execution.*` or `DashSpec.Presentation` (C#) |
| New slash command / phrase / channel / binding row | `Catalog/*.catalog.gdl` (GDL SSOT) — **not** new C# registry tables |
| Command executor / runtime context expansion | product C# partial + `Platform.Execution.CommandPlane` |
| Deck zone / preset id | `*.deck.gdl` + `deck emit` — **not** hardcoded string constants |

- **Anti-pattern (reject in review):** growing `DashSpec.Core/Parsing/*` or nullable record fields
  for new grammar — that extends hard model in the wrong language.
- **Anti-pattern (reject in review):** hand-maintained catalog constants parallel to
  `dash.catalog.gdl` — use emit or runtime parse from GDL, not both drifting.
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

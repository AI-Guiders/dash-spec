---
type: ADR
schema_version: 2
title: "Dashflow — federation DataFlow (separate from Cockpit)"
description: >-
  DashSpec rides one stack for typed ports, `FlowGraph`, transform plugins, the Designer and the runtime —
  the DataFlow data plane; Cockpit is a later optional consumer of it, and CCU does not live in DataFlow.
status: accepted
implementation: >-
  In the tree: `FlowGraph` IR — `FlowNodeKind` (Source, Transformer, ApplyFilters, Composite),
  `FlowNode`, `FlowPort`, `FlowEdge` — and `FlowGraph.typeCheck` in
  `src/DashSpec.Modeling.Core/DataFlowGraph.fs`, built over `Graph`, `GraphValidation` and
  `GraphTraversal` from the package `AIGuiders.Platform.Modeling.Graphs` (not
  `Modeling.Ide.Session`); projection of the flow unit `module flow <id>` in `.ds` by
  `DataFlowProjector.parseModule` (src/DashSpec.Modeling.Parse/DataFlow/DataFlowProjector.fs);
  transform vocabulary declared by stdlib units
  src/DashSpec.Modeling.Parse/stdlib/transforms/{database,runtime}/*.ds and registered through
  `TransformDeclarations` (`TransformTypeEffect`); executor `DataFlowBatchExecutor.Apply`
  (src/DashSpec.Execution.Runtime/DataFlowBatchExecutor.cs). Tests:
  tests/DashSpec.Core.Tests/DataFlowBatchExecutorTests.cs,
  tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs. Not in the tree (git grep over
  src, tests, samples, plugins, connectors): a bus with `NodeStarted` / `PortDataReady` /
  `GraphInvalidated` events, `FlowRunSnapshot`, the package ids
  `AIGuiders.Platform.Modeling.DataFlow` / `AIGuiders.Platform.Execution.DataFlow`, any
  `Modeling.Cockpit.*` package, the file kinds `.dashflow` / `.dashsource`.
  Not checked: the Designer with executor preview; the phases E0–E3 are not marked in the source.
  The body keeps the names of the decision time; the current ones are marked with "Now:" lines.
language: en-US
tags: [dashspec, adr, data]

dod:
  domain: data
  object: dataflow
  decision: cockpit-separation

boundaries:
  why: >-
    The dashflow decisions (`data/dataflow/data-plane` up to `data/types/plugins`) need one stack for typed
    ports, `FlowGraph`, transform plugins, an n8n-like Designer and a runtime — without a second “studio
    engine”. Historical confusion: CIDE packaged bus + compute steps under `Cockpit/` and named compute steps
    CCU (CIDE decision 0097).
  when: >-
    Applies to the layering between the data plane and the cockpit across the federation packages and
    DashSpec. DashSpec Host (BI) consumes DataFlow directly (card slot input ← port batch, wired by
    `data flow`); cockpit wiring is not
    required for v1. Out of scope: MCP / MCPlane as part of the DataFlow design; requiring Cockpit for
    DashSpec Host refresh; using CCU as a public name in DataFlow APIs or the dashflow DSL.
  where:
    include:
      - src/DashSpec.Modeling.Core/DataFlowGraph.fs
      - src/DashSpec.Modeling.Core/TransformDeclarations.fs
      - src/DashSpec.Modeling.Parse/DataFlow/DataFlowProjector.fs
      - src/DashSpec.Modeling.Parse/DataFlow/DataFlowTypes.fs
      - src/DashSpec.Execution.Runtime/DataFlowBatchExecutor.cs
      - tests/DashSpec.Core.Tests/DataFlowBatchExecutorTests.cs
    exclude: []

decision:
  what: >-
    DataFlow and Cockpit are separate layers. DataFlow describes what data moves where and how it is
    transformed on the path (Source, Transform, typed ports, edges, bus, port batch); Cockpit — a later,
    optional consumer — is where a human/agent sees meaning (attention, CDS, instrument strips). CCU does not
    live in DataFlow: in DataFlow the compute step is a Transform; a cockpit instrument may subscribe to
    DataFlow (events + port metadata) and run its own CCU to build a strip DTO — that is integration, not
    part of the data-plane graph. Cockpit connects to DataFlow when a product needs PFD/MFD-style attention
    and does not own the graph. One model, three surfaces in DashSpec: the flow unit
    (`module flow <id>` in `.ds`; at decision time `.dashflow` / `.dashsource`), the `data flow`
    blocks of report / page / card whose links resolve to ports of that graph (at decision time
    card `input`), the n8n-like Designer and the runtime share the F# `FlowGraph` IR; preview = same
    executor;
    runtime is the DataFlow executor (DAG of sources + transforms; bus + port batches). Port typing and edge
    validation for `FlowGraph` follow the discipline of the CDP session-graph modeling, not IDE Health
    algebra. DashSpec owns the dashflow grammar, `FlowGraph` node kinds and `DashType` on ports;
    federation-owned (target) are generic DataFlow bus/event/batch contracts; `FlowGraph` parse IR is not
    put in `Modeling.Cockpit.*`. When migrating CIDE/CDP code into platform packages, rename by layer:
    DataFlow packages say Transform; Cockpit packages keep CCU where the output is a cockpit channel DTO.
  trade_off: ""

alternatives: []

invariants:
  - id: dataflow.ccu-not-in-dataflow
    rule: >-
      CCU is not part of DataFlow: the DataFlow compute step is a Transform; CCU is not a public name in
      DataFlow APIs or the dashflow DSL.
    enforcement: manual
  - id: dataflow.cockpit-does-not-own-graph
    rule: >-
      Cockpit is an optional consumer: it subscribes to DataFlow and does not own the graph; cockpit wiring
      is not required for the DashSpec Host.
    enforcement: manual
  - id: dataflow.one-ir-three-surfaces
    rule: >-
      The flow unit (`module flow <id>` in `.ds`), the `data flow` blocks of report / page / card, the
      Designer and the runtime share one `FlowGraph` IR; Designer preview uses the same executor
      (`language/syntax/single-unit-file-type`, `data/dataflow/qualified-flow-graph-kinds`).
    enforcement: manual
  - id: dataflow.flowgraph-ir-not-in-cockpit
    rule: >-
      `FlowGraph` parse IR does not live in `Modeling.Cockpit.*`.
    enforcement: manual
  - id: dataflow.edges-validated-in-modeling
    rule: >-
      An edge is proven port-compatible in Modeling; the runtime passes a batch or a cache key.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/dataflow/data-plane
    kind: complements
  - target: compiler/modeling-execution/split-fsharp
    kind: complements
  - target: data/transform/plugins
    kind: complements
  - target: plugins/abstractions/sdk
    kind: complements
  - target: data/types/dashflow-type-system
    kind: complements
  - target: language/syntax/single-unit-file-type
    kind: complements
  - target: data/dataflow/qualified-flow-graph-kinds
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/DataFlowGraph.fs
        member: FlowGraph
      role: enforces
      invariants:
        - dataflow.one-ir-three-surfaces
        - dataflow.flowgraph-ir-not-in-cockpit
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/DataFlowGraph.fs
        member: FlowEdge
      role: subject
      invariants: [dataflow.edges-validated-in-modeling]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/DataFlowProjector.fs
        member: DataFlowProjector
      role: enforces
      invariants: [dataflow.flowgraph-ir-not-in-cockpit]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/TransformDeclarations.fs
        member: TransformDeclarations
      role: enforces
      invariants: [dataflow.ccu-not-in-dataflow]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/DataFlowTypes.fs
        member: DataFlowTransformerDef
      role: subject
      invariants: [dataflow.ccu-not-in-dataflow]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DataFlowBatchExecutor.cs
        member: DataFlowBatchExecutor.Apply
      role: enforces
      invariants: [dataflow.one-ir-three-surfaces]
---

## Two layers, two vocabularies

| Layer | Question it answers | Vocabulary |
|-------|---------------------|------------|
| **DataFlow** | **What** data moves **where**, how it is **transformed** on the path | **Source**, **Transform**, typed **ports**, **edges**, **bus**, port **batch** |
| **Cockpit** (later, optional consumer) | **Where** a human/agent **sees** meaning (attention, CDS, instrument strips) | **CCU** (fold for display), **cockpit channel**, compositor, surface |

## Separation (normative)

```text
[ DataFlow ]     sources, transforms, typed ports, executor, bus, FlowRunSnapshot
      ↑
      │  (optional, later)
[ Cockpit ]      CDS, cockpit channels, CCU → instrument DTO, compositor, surface
```

- **DataFlow describes** routing and transformation of **domain payloads** (e.g. `rows R`).
- **Cockpit connects to DataFlow** when a product needs PFD/MFD-style attention — it does not own the graph.

## Terminology mapping (CIDE heritage → federation)

| CIDE / old docs | **DataFlow** (use this) | **Cockpit only** |
|-----------------|-------------------------|------------------|
| CIDE decision 0094: ingestion | **Transport** | — |
| CIDE decision 0099: DataBus | **DataFlow bus** (lifecycle + domain events) | — |
| CIDE decision 0097: **CCU** | **Transform** (plugin / builtin) | CCU = fold **for display channel** |
| “Channel” (data port) | **Port** / **edge** on `FlowGraph` | “Channel” = instrument strip |
| ProjectionGraph (event → field) | **Transform wiring** + run snapshot | cockpit **ProjectionGraph** for IDE Health |

When migrating CIDE/CDP code into platform packages, **rename by layer**: DataFlow packages say
**Transform**; Cockpit packages keep **CCU** where the output is a **cockpit channel DTO**.

## One model, three surfaces (DashSpec)

| Surface | Shared underneath |
|---------|-------------------|
| `.dashflow` / `.dashsource` / card `input` | F# **`FlowGraph` IR** + `data/types/dashflow-type-system` |
| n8n-like Designer | **Same IR**; preview = **same executor** |
| Runtime | **DataFlow executor**: DAG of sources + **transforms**; bus + port batches |

Now: the flow unit is `module flow <id>` in a `.ds` file and cards are wired by `data flow` blocks
(`language/syntax/single-unit-file-type`, `data/dataflow/qualified-flow-graph-kinds`); `.dashsource`
has no unit kind in the tree (`src/DashSpec.Modeling.Core/ImportKind.fs`).

```text
DashSpec.Modeling (F#)   compile  →  FlowGraph IR
DashSpec.Execution       run      →  source | transform use … | apply_filters
                                    →  bus + port batches + FlowRunSnapshot
Host / Designer          observe  →  snapshot + per-node schema / row preview
```

## Modeling reference (graph IR) — CDP / Ide.Session, not Cockpit.Channels

**Port typing and edge validation** for `FlowGraph` should follow the same discipline as CDP’s session graph
modeling (not IDE Health algebra):

| Reference | Repo / package | Reuse pattern |
|-----------|----------------|---------------|
| Graph DU, relations, validation, patch | `guiders-fsharp` **`AIGuiders.Platform.Modeling.Ide.Session`** (`SolutionGraph`, `GraphValidation`, `GraphPatch`, …) | How CDP models **nodes, edges, validate, diagnose** |
| Dogfood wiring | **`cdp-mcp`** (`CdpMcp` → `Modeling.Ide.Session` + `Execution.Ide.Session`; desk **bus bridge** only at runtime) | DashSpec F# IR + C# execution split (`compiler/modeling-execution/split-fsharp`) |

Now: `FlowGraph` is built over `Graph`, `GraphValidation` and `GraphTraversal` from the package
`AIGuiders.Platform.Modeling.Graphs` (`src/DashSpec.Modeling.Core/DataFlowGraph.fs`).

**DashSpec-owned:** dashflow grammar, `FlowGraph` node kinds, `DashType` on ports
(`data/types/dashflow-type-system`). **Federation-owned (target):** generic DataFlow bus/event/batch
contracts. **Do not** put `FlowGraph` parse IR in `Modeling.Cockpit.*`.

Cockpit F# (`Modeling.Cockpit.DataBus` / `ProjectionGraph`) remains relevant for **bus event catalogs** and
**cockpit-side** projection — not for BI graph modeling.

## DataFlow graph primitives (DashSpec)

| IR / runtime | Role |
|--------------|------|
| **Source** (graph node) | Connector fetch → output port `rows R` |
| **Transform** | `data/transform/plugins` plugin; N→M typed ports |
| **Edge** | Modeling proves port compatibility; runtime passes batch or cache key |
| **Sink** | Card `input`, export port, or future cockpit subscription point |
| **Bus** | `NodeStarted`, `PortDataReady`, `GraphInvalidated`, … |
| **FlowRunSnapshot** | Run status for Designer/Host — **not** CDS |

Now: the bus events (`NodeStarted`, `PortDataReady`, `GraphInvalidated`) and `FlowRunSnapshot` are not
in the tree; the transform vocabulary is declared by stdlib units
(`src/DashSpec.Modeling.Parse/stdlib/transforms/**.ds`), not hardcoded in F#.

## Federation packages (target)

| Layer | `PackageId` (introduce / migrate) |
|-------|-----------------------------------|
| Modeling | `AIGuiders.Platform.Modeling.DataFlow` (+ graph-run schema; **not** CCU types) |
| Execution | `AIGuiders.Platform.Execution.DataFlow` (bus, transport, `ITransform`, executor helpers) |

Interim: `*.Cockpit.DataBus` pins until rename; **semantics** are DataFlow.

**CIDE/CDP migration:** move bus + **transform** execution into **DataFlow**; leave **CCU + cockpit channels
+ CDS** under **Cockpit**.

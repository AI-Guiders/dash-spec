---
type: ADR
schema_version: 2
title: "Composable flows (BPMN-style subprocess)"
description: >-
  A named flow fragment with a boundary of input and output ports is referenced from the parent
  graph as one composite node; there is one `flow` keyword and one module graph — not a second
  language and not a default flow per entity.
status: accepted
implementation: >-
  In the tree: a nested `flow <id> … end flow` inside the flow unit `module flow <id>` parses into
  `DataFlowNestedFlowDef` (Id, ExternalInputs, ExternalOutputs, Sources, Transformers, Links,
  NestedFlows, InnerGraph, Diagnostics) and a
  `FlowNodeKind.Composite` node with `FlowNode.InnerFlowId`
  (src/DashSpec.Modeling.Core/DataFlowGraph.fs, src/DashSpec.Modeling.Parse/DataFlow/DataFlowTypes.fs);
  the boundary is derived by `DataFlowProjector.deriveSubprocessBoundary`
  (src/DashSpec.Modeling.Parse/DataFlow/DataFlowProjector.fs):
  inputs — unfed input ports of entry transformers, outputs — output ports of exit sources and
  transformers; a port name shared on the boundary becomes `node.port`; an unknown port gives "no
  input port '…' on nested flow '…'", a shared short name — "ambiguous … port …; use [node.port]";
  a nested flow without boundary ports is an error. Tests:
  tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs (`parse nested flow as composite
  node with parent links`, `parent short port is ambiguous when two boundary nodes share inner port
  name`, `parent qualified port targets one boundary when inner names collide`). The module closes
  with `end flow` or `end flow <id>` (both forms are in the tree). Not in the tree: the flattened
  representation, the Studio extract / collapse (phase C3), a reference to a nested flow from
  another unit (`!include` is removed by `language/document/one-language`;
  `DataFlowProjector.projectScope` reads nested flows only inside their own unit). The root
  examples with `@flow` below are kept as in the original.
language: en-US
tags: [dashspec, adr, dataflow]

dod:
  domain: data
  object: dataflow
  decision: flow-composition-subprocess

boundaries:
  why: >-
    The module data plane is a single resolved `FlowGraph`
    ([data/dataflow/data-plane](data-plane.md)): sources, transformers, wires, later
    `apply_filters` for the report slice. Authors need reuse and readability when the graph grows
    (`source -> 1 -> 2 -> 3 -> 4`): the middle segment `1 -> 2 -> 3` is a natural named subprocess
    — a BPMN collapsed subprocess — with the same semantics as the outer graph, packaged with a
    stable boundary (one logical input, one logical output) so that the parent graph can say
    `source -> example -> 4`. Before this decision there was one `@flow` per file and no way to
    reference another flow as a node in the same graph.
  when: >-
    Applies to subprocesses that live only as named `flow <id> … end flow` blocks — nested in the
    flow unit; an included file and a Studio extract are not implemented — inside the module graph;
    report and card participate through ports and `data flow`, not through an extra default
    subprocess layer. Not
    covered: a new keyword `subflow` / `end subflow`; a separate runtime engine per nested flow;
    automatic nesting of the card `datasource` into inner flows (the legacy compile-to-anonymous-source
    stays until migrated).
  where:
    include:
      - src/DashSpec.Modeling.Core/DataFlowGraph.fs
      - src/DashSpec.Modeling.Parse/DataFlow/DataFlowProjector.fs
      - src/DashSpec.Modeling.Parse/DataFlow/FlowLinkBlockParser.fs
      - src/DashSpec.Modeling.Parse/Syntax/GrammarGraphContainerRules.fs
      - tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs
    exclude: []

decision:
  what: >-
    A subprocess is a named fragment with boundary ports, authored only as `flow <id> … end flow`:
    nested in the same flow unit (or inline in a tab module body), in a separate unit (the
    `!include` form of the original is removed by `language/document/one-language`; no replacement is
    implemented), or produced by a Studio extract. "Subflow", "subprocess" and "composite flow"
    name the role; there is no `subflow` keyword and no alias surface. In the parent link list a
    flow id used where a node id is expected denotes a composite reference, not a new runtime
    node kind: outer edges attach to the boundary input / boundary output of the fragment, and
    the sugar `source -> example -> four` applies when each side has a single default port. A
    nested flow is not a different language — the same body rules as the enclosing flow; the
    block becomes a `FlowNodeKind.Composite` node in the parent graph, and the composite's ports
    are the union of the inner boundary ports (inputs: every unfed input port of an entry
    transformer; outputs: every output port of an exit node), with distinct link names
    (`alpha.alpha1` when a name is not unique on the boundary). There is one module graph: the
    module owns the graph, the report is a scope for filters, pages and toolbar, the card is a
    consumer through ports and `data flow`; there is no per-entity default flow. The resolved graph
    is still one `FlowGraph` with two equivalent representations — collapsed (composite node plus
    stored inner graph) and flattened (qualified inner ids, rewired edges, the same executor) —
    and compilation must not duplicate SQL sources when flattening.
  trade_off: ""

alternatives: []

invariants:
  - id: flow-composition.flow-is-the-only-keyword
    rule: >-
      Authoring uses `flow <id> … end flow` only; there is no `subflow` keyword or alias surface —
      "subflow" names the role, not a keyword.
    enforcement: manual
  - id: flow-composition.same-grammar-composite-node
    rule: >-
      A nested `flow <id> … end flow` uses the same rules as the enclosing flow and becomes a
      `FlowNodeKind.Composite` node in the parent graph — not a new runtime node kind and not a
      separate engine.
    enforcement: test
  - id: flow-composition.ports-are-union-of-boundary
    rule: >-
      The composite's inputs are the unfed input ports of entry transformers, its outputs the
      output ports of exit nodes; parent-facing ports are not aliased.
    enforcement: manual
  - id: flow-composition.unknown-or-ambiguous-port-is-error
    rule: >-
      An unknown port on a parent link to a nested flow and an ambiguous port name on that link
      are errors; the ambiguous case asks for the `[node.port]` form.
    enforcement: manual
  - id: flow-composition.one-graph-per-module
    rule: >-
      There is one resolved `FlowGraph` per module; report and card do not each get a hidden
      default `flow` — a named subprocess is explicit composition.
    enforcement: manual
  - id: flow-composition.no-source-duplication-when-flattening
    rule: >-
      Compilation does not duplicate SQL sources when flattening; cache keys use the logical
      `(flowNodeId, outputPort, filter snapshot)`.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/dataflow/data-plane
    kind: extends
  - target: data/types/dashflow-type-system
    kind: complements
  - target: data/transform/plugins
    kind: complements
  - target: data/dataflow/cockpit-separation
    kind: complements
  - target: language/document/file-includes-and-stdlib
    kind: complements
  - target: language/block-grammar/labeled-end-closers
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/DataFlowGraph.fs
        member: FlowNodeKind.Composite
      role: enforces
      invariants: [flow-composition.same-grammar-composite-node]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/DataFlowProjector.fs
        member: DataFlowProjector.parseModule
      role: enforces
      invariants:
        - flow-composition.ports-are-union-of-boundary
        - flow-composition.unknown-or-ambiguous-port-is-error
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/FlowLinkBlockParser.fs
        member: FlowLinkBlockParser.parseFlowBlock
      role: subject
      invariants: [flow-composition.flow-is-the-only-keyword]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs
        member: parse nested flow as composite node with parent links
      role: enforces
      invariants: [flow-composition.same-grammar-composite-node]
---

## Vocabulary vs keywords

| Term (docs / Studio) | Grammar keyword |
|----------------------|-----------------|
| **Subflow**, subprocess, composite flow | **`flow`** only — no `subflow` keyword (no alias surface) |

"Subflow" describes the **role** (named fragment with boundary ports). Authoring always uses
**`flow <id> … end flow`**
([language/block-grammar/labeled-end-closers](../../language/block-grammar/labeled-end-closers.md)).

## Three places, one IR

The examples below use the syntax at decision time; the current form — see
`language/syntax/single-unit-file-type` and `data/dataflow/data-plane`.

**1. File root** (existing form,
[language/document/file-includes-and-stdlib](../../language/document/file-includes-and-stdlib.md)):

```text
@flow stakeholder_peak
  …
end flow
```

**2. Nested named fragment** in the same file (or inline in a tab module body):

```text
@flow executive

source raw { … }

flow calendar
  transformer one { … }
  transformer two { … }
  one -> two
end flow

raw [kpi] -> [in] calendar
calendar [out] -> [in] publish

end flow executive
```

Shorthand for a link-only inner body (no new node kinds) — still closed by `end flow`:

```text
flow example
  one -> two -> three
end flow
```

(`one`, `two`, `three` are transformer/source **ids** declared inside the block or
forward-declared; the exact ordering rules follow the same port and default rules as the outer
graph.)

**3. Separate file** — reuse without nesting:

```text
!include "fragments/calendar.dashflow"   # @flow calendar inside
```

The parent graph references **`calendar`** as a composite node.

Now: `!include` is removed from the language (`language/document/one-language`); a flow unit is
imported with `import flows from <Namespace> [as alias]` and selected by `connect` / `use flow
<alias>`, and a nested flow is recognized only inside its own unit
(`DataFlowProjector.projectScope`) — referencing it as a composite from another unit is not
implemented.

## Parent graph: subprocess as one node

In the **parent** link list, a **flow id** used where a node id is expected denotes a **composite**
(subprocess reference), not a new runtime node kind:

```text
source [out] -> [in] example
example [out] -> [in] four
```

Sugar when each side has a single default port:

```text
source -> example -> four
```

Meaning:

- `example` is the **boundary** of the inner `flow example { … } end flow` (or of `@flow example`
  from an include).
- Outer edges attach to **boundary input** / **boundary output** of that fragment.

## One module graph — no mandatory "default flow" per entity

[data/dataflow/data-plane](data-plane.md) already resolves **one `FlowGraph` per tab/module**.
That is the source of truth; report and card do **not** each require a hidden nested `flow`.

| Entity | Role in data plane |
|--------|-------------------|
| **Module** | Owns the graph (`@flow` / `connect { flow … }`, nested **`flow <id>`** only when the author names a subprocess). |
| **Report** | **Scope** for filters, pages, toolbar — wiring is **nodes and edges in the module graph** (e.g. `apply_filters`), not an automatic implicit `flow report`. |
| **Card** | **Consumer**: `input from node.port` points at a port on the **same** resolved graph; diagram stays present-only. |

Now: the module owns the graph as the flow unit `module flow <id>` in `.ds`; `@flow` and
`connect { flow … }` are replaced by `import flows … as <alias>` and `connect` / `use flow <alias>`
(`language/syntax/single-unit-file-type`, `language/document/import-namespaces`); a card is wired
by `data flow` links — `input … from` is removed (`data/dataflow/report-page-data-flow`).

Optional: authors may **name** a subprocess when it helps (`flow report_filters { … } end flow`)
— that is explicit composition, not a runtime default container per entity.

**Studio** may show a *filtered view* of the same graph ("cards on this report", "nodes feeding
this card") — a **lens**, not a second flow IR.

**Why skip per-entity default flows:** it avoids merging subgraphs, duplicate ids (`card.foo` vs
module), and ambiguity about where `apply_filters` lives.

## Boundary ports of a composite

**Parent-facing ports** are not aliased. The composite node's inputs / outputs are the **union**
of inner boundary ports (the same names as inside):

| Boundary | Rule |
|----------|------|
| **Inputs** | Every **input** port on each **entry** transformer (no inner incoming edge to that node) that is not fed from inside the subprocess. |
| **Outputs** | Every **output** port on each **exit** node (source or transformer with no inner outgoing edge). |

Fork/join example — `alpha` has `alpha1`, `alpha2`; `beta` has `beta1`, `beta2`; the parent sees
all four on `example`:

```text
flow example
  transformer alpha { ports input stream alpha1: …; input stream alpha2: …; … }
  transformer beta  { ports input stream beta1: …; input stream beta2: …; … }
  transformer merge { … }
  transformer gamma { … }
  alpha -> merge
  beta -> merge
  merge -> gamma
end flow

feedA [out] -> [alpha1] example
feedB [out] -> [beta2] example
example [out] -> [in] downstream
```

Invalid: `feedA [out] -> [bar] example` → **no input port `bar` on nested flow `example`**.

Parent wiring uses the **same** link syntax as everywhere else
(`producer [out] -> [inPort] consumer`). Sugar `source -> example -> sink` only when the composite
exposes exactly one input and one output.

Inner nodes may reuse the same port name (e.g. `alpha1` on `alpha` and on `beta`). The composite
node still needs **distinct** link names, so the IR uses `alpha1` when unique on the boundary and
`alpha.alpha1` / `beta.alpha1` when not. That is not an author-facing alias layer — it is how the
union is stored.

**Ambiguous** is only on the **parent** link: `foo -> [alpha1] example` when both `alpha` and
`beta` expose `alpha1` → error; use `foo -> [alpha.alpha1] example` or `[beta.alpha1]`. Unknown
port → `no input port 'bar' on nested flow 'example'`.

Typecheck ([data/types/dashflow-type-system](../types/dashflow-type-system.md)): composite port
types match the inner ports they mirror.

**Studio extract** (phase C3) emits the inner body; the boundary port set is derived from the cut
(the same union rule).

## IR

The resolved graph is still one `FlowGraph`, with two equivalent representations (tooling picks
one; the executor accepts both):

1. **Collapsed:** composite node (`FlowNodeKind.Composite`, `InnerFlowId`) + stored inner
   `FlowGraph`; external port list = `ports` block wires.
2. **Flattened:** inner nodes renamed to stable qualified ids (`example/one`, …) and edges
   rewired — **the same executor** as today
   ([data/dataflow/cockpit-separation](cockpit-separation.md)).

Compilation **must not** duplicate SQL sources when flattening; cache keys use the logical
`(flowNodeId, outputPort, filter snapshot)` from [data/dataflow/data-plane](data-plane.md).

Parser and resolver gain a **composition** pass before `FlowGraph.typeCheck`; composite ports are
derived from the inner graph, not a second keyword layer.

## Where subprocesses live

- **Only** as **named** `flow <id> … end flow` (nested, included file, or Studio extract) inside
  the **module** graph.
- **Report / card** participate via **ports and `input`**, not via an extra default subprocess
  layer.

Card **diagram** is not a flow node. **`input from a.b`** is an edge in the report IR that
resolves to `(nodeId, port)` on the module `FlowGraph`.

Studio **extract subprocess** = selection → saved `flow <id>` with the same inner body; parent
edges rewritten to `… -> <id> -> …` using unwired port names from the cut.

## Phased delivery

| Phase | Deliverable |
|-------|-------------|
| **C0** (this decision) | Terminology, **explicit** boundary contract, parent sugar when one input and one output |
| **C1** | Parse nested `flow <id>` (same body as `@flow`); IR composite node + inner graph |
| **C2** | `!include` + reference by id; flatten + typecheck |
| **C3** | Designer extract / collapse; **propose** boundaries on cut (author commits explicit text); executor subgraph preview |

**Depends on:** card `input` wiring (done at the time of the original); graph executor beyond
source-backtrack (in progress at the time of the original).

## Example (illustrative)

```text
@flow pipeline

source ingestion {
  use provider infer
  from view demo.v_raw
  ports
    output stream raw: RawRow
  end ports
}

flow enrich
  transformer one { ports input stream in: RawRow; output stream mid: MidRow end ports … }
  transformer two { ports input stream mid: MidRow; output stream out: RichRow end ports … }
  one -> two
end flow

transformer publish {
  ports
    input stream rich: RichRow
    output stream published: RichRow
  end ports
  transform use project { … }
}

ingestion [raw] -> [in] enrich
enrich [out] -> publish

end flow pipeline
```

Equivalent parent sugar after boundary defaults exist:

```text
ingestion -> enrich -> publish
```

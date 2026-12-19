---
type: ADR
schema_version: 2
title: "Dashflow data plane: sources, transformers, card inputs"
description: >-
  Data flow is split from presentation: a source is a graph node with typed outputs, a
  transformer is a declarative step over rowsets, and a card takes its input from a node port
  instead of carrying per-card SQL.
status: accepted
implementation: >-
  In the tree: `FlowGraph` and `FlowGraph.typeCheck` (src/DashSpec.Modeling.Core/DataFlowGraph.fs);
  projection of the flow unit `module flow <id>` in `.ds` — `DataFlowProjector.parseModule`,
  `FlowLinkParser`, `FlowPortsParser`, `DataFlowProviderBridge`, `TypeInference`
  (src/DashSpec.Modeling.Parse/DataFlow); the unit is connected to a report by
  `import flows from <Namespace> as <alias>` and `connect` / `use flow <alias>`
  (src/DashSpec.Modeling.Parse/Document/DataFlowDocumentResolver.fs); runtime `DataFlowBatchExecutor`,
  `DataFlowCardDataPipeline`, `DataFlowExecutionPath`, `DataFlowPathResolver`, `DocumentFlowBinder`,
  `FlowCardExecution`, `ToZoneBatchTransform` (src/DashSpec.Execution.Runtime); transform
  declarations are stdlib units src/DashSpec.Modeling.Parse/stdlib/transforms/{database,runtime}/*.ds
  registered through `TransformDeclarations` (src/DashSpec.Modeling.Core/TransformDeclarations.fs);
  `BuiltinScalarTransforms` (src/DashSpec.Modeling.Core). Tests:
  tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs,
  tests/DashSpec.Core.Tests/DataFlowBatchExecutorTests.cs. Sample: samples/demo/flows/demo-report.ds.
  Not in the tree: `@flow` / `@source` roots, files `.dashflow` / `.dashsource`, `!include`,
  `FlowRunSnapshot`, the step ids `apply_filters`, `project`, `rename`, `limit`, `join`; Studio
  matrix authoring was not checked. `DocumentFlowBinder.MaterializeFlowCards` is kept as legacy
  materialization for documents parsed without `DocumentFlowMaterializer`. The body keeps the file
  kinds and examples of the decision time; the current form is marked with "Now:" lines.
language: en-US
tags: [dashspec, adr, dataflow]

dod:
  domain: data
  object: dataflow
  decision: data-plane

boundaries:
  why: >-
    DashSpec assumed warehouse ETL in the DB: views (`schema.v_*`) hold domain logic and the report
    displays filtered rows (`data/sql-dialect/datasource-and-dialect`); `connector` + `datasource
    view` on each card kept that story visible in one file. The product then grew BI semantics
    without a named data layer: UTC facts → reporting calendar / TZ (`LabelFormat.DisplayTimeZone`,
    `DateValueCodec`, report `date_format`) is a semantic transform, not SQL; axis order on
    formatted labels (`LabelFormat.TryParseChronological`, `MatrixPayloadBuilder`) blurs transform
    and presentation; hour / time grid gap-fill (`TimeSeriesGrid`,
    `MatrixPayloadBuilder.BuildHourGrid`) is a shape transform on the rowset; Top-N series
    (`transform series`, `presentation/card/transform-diagramlibrary`) is viz-adjacent and should
    share outputs. Result: two ETL layers (DB + Execution.Runtime), the second implicit, not
    reusable across cards, hard to review in spec or Studio.
  when: >-
    Applies to report-specific reshaping of data after acquisition: time / TZ / grain steps and
    streams reused by several cards. Stable, heavy logic stays in DB views. Not in scope: replacing
    SQL views as primary ETL; a general-purpose ETL language (Airflow/dbt) in the spec; parser
    changes in the same change as the decision; dynamic typing or reference types in the flow graph
    (`data/types/dashflow-type-system`); a compat layer that auto-compiles a card `datasource` into
    anonymous `FlowGraph` nodes. A `datasource view|sql|xlsx` declared on a card still parses
    (`language/data-source/sql-datasource-carriers`); that path does not populate `FlowGraph` and is
    not synthesized into anonymous sources — migration is to author a named `source` in the flow
    unit (`module flow <id>`) and wire the card with `data flow`.
  where:
    include:
      - src/DashSpec.Modeling.Core/DataFlowGraph.fs
      - src/DashSpec.Modeling.Core/FlowGraphKind.fs
      - src/DashSpec.Modeling.Core/BuiltinScalarTransforms.fs
      - src/DashSpec.Modeling.Core/TransformDeclarations.fs
      - src/DashSpec.Modeling.Parse/DataFlow/**
      - src/DashSpec.Execution.Runtime/DataFlowBatchExecutor.cs
      - src/DashSpec.Execution.Runtime/DataFlowCardDataPipeline.cs
      - src/DashSpec.Execution.Runtime/DataFlowExecutionPath.cs
      - src/DashSpec.Execution.Runtime/DataFlowPathResolver.cs
      - src/DashSpec.Execution.Runtime/FlowCardExecution.cs
      - src/DashSpec.Execution.Runtime/DocumentFlowBinder.cs
      - src/DashSpec.Execution.Runtime/ToZoneBatchTransform.cs
      - src/DashSpec.Abstractions/Data/DashDisplayDateTime.cs
    exclude: []

decision:
  what: >-
    Three planes: connector plugins are infrastructure (credentials, dialect —
    `data/connectors/as-plugins`); the dashflow graph holds sources, transformers and wires; report
    / sheet / card hold inputs, diagram and presentation. A source is a graph node — boundary to
    external data (`from view` / `from sql`) that declares typed outputs
    (`data/types/dashflow-type-system`) and an optional param surface with filter types; authoring
    keyword `source <id>`. A transformer has N inputs → M outputs and declarative steps (including
    time/TZ/grain). A card declares its input from `node.port` in a `data flow` block and then only
    diagram / present; a `datasource view|sql|xlsx` declared directly on the card is compiled outside
    `FlowGraph` (`language/data-source/sql-datasource-carriers`). The modeling SSOT is one
    `FlowGraph` per flow unit (`module flow <id>` in `.ds`); the unit's text and the Studio matrix
    compile to the same `FlowGraph`.
    Transform steps are plugins (`data/transform/plugins`): builtins ship with Host, heavy logic is
    a product dll with `transform use <id>`. Rule: stable, heavy logic → view in DB;
    report-specific reshape or prototype → transformer in dashflow; a transformer that outlives two
    reports or is expensive migrates to a view. Series chrome (`transform series` on a diagram; at
    decision time `.dashtransform`) is not a data transformer. Data reuse and cache keys become
    `(flowNodeId,
    outputPort, filter snapshot)` instead of per-card query compile.
  trade_off: ""

alternatives:
  - id: compat-layer-synthesizes-anonymous-sources
    option: >-
      Auto-compile the card `datasource` into anonymous `FlowGraph` nodes.
    why: >-
      Rejected: the one graph SSOT is the authored `.dashflow`; binding goes through
      `DocumentFlowBinder` only.
  - id: channel-keyword-for-source
    option: Keyword `channel` for a source node.
    why: >-
      Avoids confusion with cockpit and wire; the keyword is `source`.

invariants:
  - id: data-plane.plane-ownership
    rule: >-
      A source node owns its origin (`from view` / `from sql` / `from xlsx`, a data sink, or a
      composite join / union origin — `data/transform/db-transforms-full-coverage`), the param
      surface with filter types and typed outputs; it does not own `diagram` or filter values. A
      transformer owns steps on rowsets, not SQL connection strings. The present plane owns
      `diagram`, `presentation`, viz plugins and human labels, not ad-hoc SQL per card.
    enforcement: manual
  - id: data-plane.single-flow-graph-ir
    rule: >-
      Execution resolves a single `FlowGraph` per flow unit (`module flow <id>`); declarative text
      and the Studio matrix compile to the same IR.
    enforcement: manual
  - id: data-plane.card-input-or-datasource
    rule: >-
      A card declares its input from `node.port` in a `data flow` block, or its slot declares a
      `datasource view|sql|xlsx` that is compiled outside `FlowGraph`
      (`language/data-source/sql-datasource-carriers`); on a slot that has a `datasource` the flow
      input is not applied (`DocumentFlowBinder.MaterializeCard`).
    enforcement: manual
  - id: data-plane.provider-declaration-required
    rule: >-
      A leaf source takes its provider from `use provider <id>` or `use provider infer` on the
      source, or from the flow-level default (`provider = …` property, `defaults` block or
      `use provider` in the flow scope); a leaf source with none of them is a parse error
      (`DataFlowProjector`). `infer` binds the manifest default provider (`default_provider_id`),
      not a named manifest entry.
    enforcement: manual
  - id: data-plane.edge-port-brackets
    rule: >-
      An edge is `producer [outPort] -> [inPort] consumer`: the left bracket is the producer output
      port, the right one the consumer input port; omitted brackets resolve via defaults or the sole
      port of the node; dash count of the arrow is not semantic.
    enforcement: manual
  - id: data-plane.file-root-and-closing
    rule: >-
      A flow unit is a `.ds` file with the root `module flow <id>` (optionally `module flow <id>
      view`) and closes with the labeled `end flow` (the id is optional) —
      `language/syntax/single-unit-file-type`, `language/block-grammar/labeled-end-closers`; the
      `@flow` root and the `.dashflow` extension are removed.
    enforcement: test
  - id: data-plane.transform-steps-are-plugins
    rule: >-
      Transform steps are declared plugins (`data/transform/plugins`): the vocabulary is declared by
      stdlib units `src/DashSpec.Modeling.Parse/stdlib/transforms/**.ds` (not hardcoded in F#),
      database steps compile into the slot SQL and runtime steps run in `DataFlowBatchExecutor`
      (`data/transform/db-transforms-full-coverage`); the flow has no diagram labels — only named
      ports and wires.
    enforcement: manual
  - id: data-plane.stable-logic-migrates-to-view
    rule: >-
      Stable, heavy logic lives in a DB view; a transformer that outlives two reports or is
      expensive migrates to a view.
    enforcement: manual
  - id: data-plane.no-anonymous-source-synthesis
    rule: >-
      A card `datasource` of a pre-dashflow spec is not synthesized into anonymous source nodes;
      migration is a named `source` in `.dashflow`.
    enforcement: manual
  - id: data-plane.no-hidden-post-sql-statics
    rule: >-
      Until dashflow lands in the parser, behaviour is unchanged and any new post-SQL semantics is
      written as if it will become a named transformer step — no new hidden statics on the card
      path.
    enforcement: manual
  - id: data-plane.dashtransform-is-not-a-data-transformer
    rule: >-
      Series chrome — the `transform series` block on a diagram (at decision time
      `.dashtransform`) — is not a data transformer; data steps are `transformer` blocks inside the
      flow unit (`module flow <id>`) only.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/connectors/as-plugins
    kind: complements
  - target: data/sql-dialect/datasource-and-dialect
    kind: complements
  - target: presentation/card/transform-diagramlibrary
    kind: complements
  - target: language/card/bind-only-filters
    kind: complements
  - target: language/document/file-includes-and-stdlib
    kind: extends
  - target: language/data-source/sql-datasource-carriers
    kind: complements
  - target: language/document/authoring-layers
    kind: complements
  - target: language/block-grammar/labeled-end-closers
    kind: extends
  - target: compiler/modeling-execution/split-fsharp
    kind: complements
  - target: data/types/dashflow-type-system
    kind: extends
  - target: data/transform/plugins
    kind: extends
  - target: data/dataflow/cockpit-separation
    kind: complements
  - target: data/dataflow/flow-composition-subprocess
    kind: complements
  - target: language/syntax/single-unit-file-type
    kind: extends
  - target: language/document/one-language
    kind: complements
  - target: data/transform/port-type-inference
    kind: extends
  - target: data/transform/db-transforms-full-coverage
    kind: extends

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/DataFlowGraph.fs
        member: FlowGraph
      role: enforces
      invariants: [data-plane.single-flow-graph-ir]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/FlowPortsParser.fs
        member: FlowPortsParser
      role: enforces
      invariants: [data-plane.plane-ownership]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/FlowLinkParser.fs
        member: FlowLinkParser
      role: enforces
      invariants: [data-plane.edge-port-brackets]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/DataFlowProviderBridge.fs
        member: DataFlowProviderBridge
      role: enforces
      invariants: [data-plane.provider-declaration-required]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DataFlowBatchExecutor.cs
        member: DataFlowBatchExecutor
      role: enforces
      invariants: [data-plane.transform-steps-are-plugins]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ToZoneBatchTransform.cs
        member: ToZoneBatchTransform
      role: enforces
      invariants: [data-plane.transform-steps-are-plugins]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/BuiltinScalarTransforms.fs
        member: BuiltinScalarTransforms
      role: enforces
      invariants: [data-plane.transform-steps-are-plugins]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Data/DashDisplayDateTime.cs
        member: DashDisplayDateTime
      role: subject
      invariants: [data-plane.transform-steps-are-plugins]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/FlowCardExecution.cs
        member: FlowCardExecution
      role: enforces
      invariants: [data-plane.card-input-or-datasource]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DocumentFlowBinder.cs
        member: DocumentFlowBinder.MaterializeCard
      role: enforces
      invariants: [data-plane.card-input-or-datasource]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DocumentFlowBinder.cs
        member: DocumentFlowBinder.MaterializeFlowCards
      role: subject
      invariants: [data-plane.no-anonymous-source-synthesis]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/TransformDeclarations.fs
        member: TransformDeclarations.register
      role: enforces
      invariants: [data-plane.transform-steps-are-plugins]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs
        member: "rejects dataflow and bare flow roots"
      role: enforces
      invariants: [data-plane.file-root-and-closing]
---

## Planes

```text
[ Connector plugins ]     infrastructure (credentials, dialect) — data/connectors/as-plugins
        ↓
[ Dashflow graph ]        sources + transformers + wires (edges)
        ↓
[ Report / sheet / card ] inputs + diagram + presentation
```

| Plane | Owns | Does not own |
|-------|------|--------------|
| **DB** | Domain facts, agg, views, UTC storage | UI formats |
| **Source** (node) | `from view` / `from sql`, param surface (filter **types**), **typed** `output` | `diagram`, filter **values** |
| **Transformer** | Steps on rowsets (semantic time, aggregate, limit, …) | SQL connection strings |
| **Present** | `diagram`, `presentation`, viz plugins, human labels (`as`) | Ad-hoc SQL per card |

## IR: `FlowGraph` (Modeling SSOT)

```text
FlowGraph
├── nodes: SourceNode | TransformerNode | ApplyFiltersNode
├── edges: (producerPort → consumerPort)
└── metadata: bind names propagated to source nodes
```

| Node | Ports |
|------|-------|
| **Source** | outputs only (≥1); each port typed `rows R` (`data/types/dashflow-type-system`); optional param surface for filter types |
| **Apply filters** (report graph) | row `in` / `out` + filter value ports; wires dashboard filters explicitly |
| **Transformer** | inputs (≥1), outputs (≥1) |
| **Card** (consumer, in report IR) | inputs (≥0); each input references `(nodeId, outputPort)` + column mapping to diagram |

Authoring may be **declarative** (`.dashflow` text) or **matrix** (Studio: consumers × producer
outputs). Both compile to the same `FlowGraph`.

## File kinds (extends `language/document/file-includes-and-stdlib`)

| Extension | Root | Contents |
|-----------|------|----------|
| `.dashsource` | `@source <id>` | optional standalone source library entry |
| `.dashflow` | `@flow <id>` … `end flow` | sources, transformers, **links**; nested **`flow <child> … end flow`** subprocesses (`data/dataflow/flow-composition-subprocess`) |
| (inline) | `!include` / `connect { flow "path.dashflow" }` | same IR; no second file-root grammar in tab |

Now: every compilation unit is a `.ds` file (`language/syntax/single-unit-file-type`): the flow
unit is `module flow <id>` … `end flow`, nested `flow <id> … end flow` subprocesses stay, `!include`
is removed (`language/document/one-language`), and a report connects the unit by
`import flows from <Namespace> as <alias>` plus `connect` / `use flow <alias>` / `end connect`
(`src/DashSpec.Modeling.Parse/Document/DataFlowDocumentResolver.fs`); there is no standalone source
unit in the tree (`src/DashSpec.Modeling.Core/ImportKind.fs`).

**File root:** `@flow <id>` (same family as `@diagram`,
`language/document/file-includes-and-stdlib`); graph body closes with **`end flow`** via shared
`BlockSyntax` (`language/block-grammar/labeled-end-closers`) — not `end @flow`, not EOF.

**Authoring:** port **signatures** in `ports` … `end ports` with explicit shape:
`input stream|scalar name: Type`, `output stream name: Type` (`stream` = row batch on the wire,
`scalar` = single value UDT). Optional **`default input`** / **`default output`** name which port
links use when the edge omits `[port]` brackets (required when a node has multiple inputs or
outputs). Dashflow has **no** diagram labels — only **named ports** and **wires**. **Edges:**
`producer [outPort] -> [inPort] consumer` — bracket **left** of `-+>` is the producer **output**
port; bracket **right** is the consumer **input** port (`foo [bar] -> [poo] bazz`). Arrow is any
`-+>` (`->`, `-->`, … — **dash count is not semantic**). Omitted brackets resolve via defaults or
the sole port on the node. **Not supported:** inline `input … from node.port`, bare
`output: rows R` outside `ports`, or trailing port names after the consumer node. Scalar inputs
wire from report filters / bind (later). SQL `from view demo.v_daily` stays Accessor, outside the
graph.

Now: a transformer may omit `ports` — it gets the default ports `rows` / `rows` and inferred types
(`data/transform/port-type-inference`); a source may declare its row type and origin in the header
(`source <id>: <RowType> = View(…)`) and the provider once per flow (`provider = …` or `defaults`
block — samples/demo/flows/demo-report.ds); origin kinds also include `xlsx` and data sinks, plus
join / union composites (`data/transform/db-transforms-full-coverage`).

The examples below use the syntax at decision time; the current form — see
`language/syntax/single-unit-file-type` and `data/dataflow/qualified-flow-graph-kinds`.

```text
@flow stakeholder_peak

source utilization {
  use provider sqlserver
  from view demo.v_daily_peak
  ports
    default output utilization
    output stream utilization: UtilizationRow
  end ports
}

transformer reporting_calendar {
  ports
    default input raw
    default output localized
    input stream raw: UtilizationRow
    output stream localized: UtilizationRow
  end ports
  transform use to_zone { zone = UTC+3 }
}

utilization [utilization] -> [raw] reporting_calendar

end @flow stakeholder_peak
```

Module wiring (`language/document/authoring-layers`):

```text
connect {
  flow "flows/stakeholder.dashflow"
}
```

`.dashtransform` remains **presentation / series chrome**
(`presentation/card/transform-diagramlibrary`) — **not** a dashflow data transformer. Data steps
use `transformer` inside `.dashflow` only.

## Source (sketch grammar)

```text
type UtilizationRow
  string UserSam
  Date UsageDay
  int ConcurrentApps
end type

source utilization {
  use provider sqlserver
  from view demo.v_daily_peak_concurrent_apps_per_user
  ports
    output stream utilization: UtilizationRow
  end ports
}
```

- `from` — `view` | `sql query` | `sql file` (`language/data-source/sql-datasource-carriers`).
- **`use provider <id>`** — manifest `[providers.<id>]` (implementation assemblies under
  `connectors/` — `data/connectors/as-plugins`). **`use provider infer`** — explicit default
  (`default_provider_id`; same intent as card `datasource { infer … }`). Omission is a **parse
  error**; `infer` is reserved (not a manifest id).
- **Output** is the stable typed API for downstream transformers and card inputs.
- Filter **values** connect in the **report internal flow** (`apply_filters`), not on the source
  node.

## Transformer (sketch grammar)

```text
transformer reporting_calendar {
  ports
    default input raw
    input stream raw: UtilizationRow
    output stream localized: UtilizationRow
  end ports
  transform use to_zone { zone = UTC+3 }
}

utilization [utilization] -> [raw] reporting_calendar
```

Transform steps are **plugins** (`data/transform/plugins`): builtins (`to_zone`, `apply_filters`,
`project`, …) ship with Host; heavy logic → product dll + `transform use <id>`.

| Builtin id (illustrative) | Purpose | v1 |
|---------------------------|---------|-----|
| `to_zone` | `DateTime` UTC+0 → reporting `Date`/`Time`/`DateTime` + offset | **yes** (replaces today's `LabelFormat` + TZ) |
| `apply_filters` | Wire dashboard filter values into rowset | yes |
| `project` / `rename` | Column select/rename | yes |
| `aggregate` / `group` | Group-by measures | deferred |
| `sort` / `limit` | Top-N rowsets | deferred |
| `join` | Multi-input | deferred (IR allows N inputs) |

Now: the ids declared in the tree are `order`, `summarize` (database) and `fill_dates`, `group`,
`iana_to_timeshift`, `reduce`, `round`, `sort`, `timeshift_to_iana`, `to_zone` (runtime) —
src/DashSpec.Modeling.Parse/stdlib/transforms/; `apply_filters`, `project`, `rename`, `limit` and
`join` are not declared. The table above is the plan at decision time
(`data/transform/db-transforms-full-coverage`, `data/transform/runtime-grouping`).

## Card inputs (sketch grammar)

```text
card peak_table as "Top users" {
  input localized from reporting_calendar.localized
  diagram table {
    columns UserSam, UsageDayLocal
    formats { UsageDayLocal = date.short }
  }
}
```

- **`formats` on diagram** — present layer; chronological sort uses data-plane `sort_key` when
  present (no re-parsing `dd.MM` strings).

## Implicit transforms today → v1 target

| Current (Execution.Runtime) | Target node |
|-----------------------------|-------------|
| `LabelFormat` + `DisplayTimeZone` + report `date_format` | `transform use to_zone` (builtin plugin) |
| `TimeSeriesGrid` / hour grid fill | `transformer time_grid` (deferred; document as follow-up) |
| Per-card `datasource` (old specs) | Named **`source`** in `.dashflow` + card `input from …` (authoring migration; no IR synthesis) |
| `MatrixPayloadBuilder` axis parse of display strings | Prefer explicit sort columns from `to_zone` output |

`to_zone` emits `DashDisplayDateTime` so the present layer does not re-apply host `DisplayTimeZone`.

## Reuse trigger (authoring)

Duplicate `from view` on the same view in one module **or** a second card needs the same localized
stream → extract a **shared `source` / `transformer`** in `.dashflow` (see
`samples/demo/flows/demo-report.dashflow`; now — `samples/demo/flows/demo-report.ds`, the flow unit
`module flow demo_report`), not per-card SQL.

## Future surfaces (same runtime as text authoring)

- **Data Flow Graph** (read-only): resolved `FlowGraph` + port schemas
  (`data/types/dashflow-type-system`) + live **`FlowRunSnapshot`** from the executor.
- **Data Flow Designer** (n8n-like): palette, **typed in/out ports**, drag-wire — **mutates the
  same `FlowGraph` IR** as `.dashflow`; per-node preview invokes the **same graph executor**
  (subgraph / single node), not a mock pipeline.

Now: `FlowRunSnapshot` is not in the tree; the document graph that exists is
`DashboardDocument.WiringGraph` built by `DocumentWiringGraphBuilder.build`
(`data/dataflow/unified-graph-flow-and-routing`).

Implementation stack: the platform **DataFlow** model (transport, DataBus, **Transform** plugins,
port batches) — `data/dataflow/cockpit-separation`. Not a separate Studio engine; not MCP.

## Example (demo-oriented, illustrative)

```text
@flow stakeholder

source executive {
  from view demo.v_stakeholder_kpi_executive
  ports
    output stream kpi: StakeholderKpiRow
  end ports
}

transformer executive_local {
  ports
    default input kpi
    default output kpi_local
    input stream kpi: StakeholderKpiRow
    output stream kpi_local: StakeholderKpiRow
  end ports
  transform use to_zone { zone = UTC+3 }
}

executive [kpi] -> [kpi] executive_local

end flow stakeholder

card kpi_peak as "Peak" {
  input kpi from executive_local.kpi_local
  diagram kpi_tile { value = peak_util … }
}
```

One localized stream; many cards; SQL view unchanged.

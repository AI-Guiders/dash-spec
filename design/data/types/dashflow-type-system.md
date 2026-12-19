---
type: ADR
schema_version: 2
title: "Dashflow type system — strict static, value-only"
description: >-
  Every port of the flow graph carries a DashSpec type: primitives and nested value aggregates declared in
  `type … end type` blocks, checked at compile time in Modeling; SQL and .NET are mapping layers, not the
  language.
status: accepted
implementation: >-
  In the tree: `DashType`, `RowFieldDef`, `RowTypeDef` and `DashPrimitive` in TypeSystem.fs;
  `TypeCatalog`, `TypeProjector` (type blocks; tests also cover a table form and a property form),
  `RowTypeSchemaBridge`, `TypedRowsCompiler`. Primitives are the eight cases of `DashPrimitive`
  (`bool`, `int`, `decimal`, `string`, `duration`, `date`, `time`, `datetime`); the stdlib calendar
  aggregates of this text (`UtcOffset`, `Week`, `Month`, `Year`) and `<stdlib>/time.dashtype` are
  not found — no `.dashtype` file exists in the tree. The UTC offset rides the `datetime` wire
  value only (`DashDisplayDateTime.UtcOffsetMinutes`, src/DashSpec.Abstractions/Data). `to_zone` is a builtin transform id
  (`BuiltinScalarTransformIds.ToZone`; parameters `zone = UTC±…` or `offset_minutes`). Edge
  compatibility is a nominal check by row type name (`FlowGraph.typeCheck`, DFLOW003); there is no
  structural assignability proof. Bound columns are validated against the row type by
  `RowTypeAnalyzer.Validate` (src/DashSpec.Execution.Runtime/RowTypeAnalyzer.cs);
  `TypeCatalog.tryResolveFieldPath` has no callers. Source note (2026-10-24): the tabular present
  contract is complete — `TablePayload` carries `DashValue` cells + `TableField`, display strings
  are made by the present layer via `LabelFormat.FormatObject`, XLSX export writes numbers from
  wire cells. Not implemented: SQL column → type inference and the lock file, the
  `map <column> → <Field>` line in a source body, type plugins (data/types/plugins); the Designer
  schema preview was not checked. Changed by the code — see the paragraph "Changed by the code
  (no separate decision)" under "Time in DashSpec".
language: en-US
tags: [dashspec, adr, data]

dod:
  domain: data
  object: types
  decision: dashflow-type-system

boundaries:
  why: >-
    Today query results flow as `Dictionary<string, object?>` and diagram bindings are untyped column names.
    Runtime coercions (`LabelFormat`, `DateValueCodec`, axis sort hacks) compensate at execution time. That
    blocks compile-time wiring checks on the data flow graph, schema preview per node (Data Flow Designer) and
    safe refactor when views or columns change. The dashflow model (`data/dataflow/data-plane`) requires a
    type on every port; this decision defines that system.
  when: >-
    Applies to the flow IR, ports, transform signatures and the authoring type language of dashflow. Non-goals:
    refinement predicates (`string where non_empty`, `int where >= 0`) — not part of dashflow v1, SQL column
    metadata may be stored only as mapping annotations on inferred fields; reference / entity types, ORM
    identity, graph DB pointers; dependent types (length of list = f(n)); user-defined functions or arbitrary
    expressions in types; replacing SQL or .NET — only mapping them; generic `list` or `enum`; unbounded or
    nested arrays.
  where:
    include:
      - src/DashSpec.Modeling.Core/TypeSystem.fs
      - src/DashSpec.Modeling.Core/TypeCatalog.fs
      - src/DashSpec.Modeling.Parse/Types/TypeProjector.fs
      - src/DashSpec.Modeling.Parse/Types/RowTypeSchemaBridge.fs
      - src/DashSpec.Execution.Compilation/TypedRows/TypedRowsCompiler.cs
      - src/DashSpec.Execution.Runtime/ChartDataBuilder.cs
      - src/DashSpec.Abstractions/Data/DashValue.cs
      - tests/DashSpec.Modeling.Parse.Tests/TypeModuleParserTests.fs
    exclude: []

decision:
  what: >-
    Dashflow is strictly and statically typed and value-only. No dynamic typing in flow IR (`object`, `json`,
    “any column”); every edge (outPort → inPort) is proven compatible in Modeling at compile time, a mismatch
    is an error diagnostic with span; every source/transform output has an explicit `DashType` — SQL inference
    may propose, the shipping spec declares or locks. The type system describes values, not object identity:
    primitives, nominal nested aggregates (`type … end type`), fixed `array <primitive> <count>`,
    `optional` on a field line, `rows R` as a value snapshot stream. Canonical DashSpec types are the SSOT —
    not SQL, not .NET; time is one family of primitives (`date`, `time`, `datetime`; the UTC offset rides
    the `datetime` wire value, no `instant` primitive); SQL and .NET are mapping layers. Surface syntax is
    normative: `type … end type` blocks only.
  trade_off: ""

alternatives:
  - id: dashflow-type.sql-or-clr-names-as-authoring-ssot
    option: "T-SQL or C# type names as the authoring SSOT"
    why: >-
      Dialects disagree (`DATETIME2` vs `timestamp`, `NVARCHAR` length, timezone). Execution targets .NET,
      storage targets SQL — both map from DashSpec.
  - id: dashflow-type.separate-instant-and-local-primitives
    option: "Separate types for “UTC facts” vs “local display” (`instant`, `local_date`, `local_datetime`)"
    why: >-
      “UTC+0” is not another primitive — it is `Time` / `Date` / `DateTime` with `Offset` zero; “Local” is
      the same types with another offset.

invariants:
  - id: dashflow-type.no-dynamic-typing-in-ir
    rule: >-
      No `object`, `json` or “any column” in flow IR; untyped bags are connector-internal only until the
      source output boundary.
    enforcement: manual
  - id: dashflow-type.edge-compatibility-checked-in-modeling
    rule: >-
      Every edge (outPort → inPort) is provably compatible in Modeling (F#) at compile time; a mismatch is an
      error diagnostic with span.
    enforcement: manual
  - id: dashflow-type.output-declared-or-locked
    rule: >-
      Every source/transform output has an explicit `DashType`; SQL inference may propose a type, the shipping
      spec declares or locks it.
    enforcement: manual
  - id: dashflow-type.value-types-only
    rule: >-
      Only value types: primitives, UDT, fixed `array primitive N`, `optional`, `rows R`; no reference types,
      no unbounded or nested arrays, no opaque cursor types on ports.
    enforcement: manual
  - id: dashflow-type.primitives-closed-set
    rule: >-
      Primitives are a closed set (`bool`, `int`, `decimal`, `string`, `duration`) that grows only by ADR.
    enforcement: manual
  - id: dashflow-type.time-one-family-no-instant
    rule: >-
      Time is one family: stdlib `Date`, `Time`, `DateTime` with `UtcOffset` on the value; no `local_date`,
      `local_datetime` or `instant` in the type language; `string` masquerading as time is forbidden on
      ports.
    enforcement: manual
  - id: dashflow-type.aggregates-nominal
    rule: >-
      Aggregates are nominal value types: two types with identical fields are distinct if names differ;
      nesting to arbitrary depth.
    enforcement: test
  - id: dashflow-type.field-paths-resolved-at-compile-time
    rule: >-
      Modeling resolves field paths at compile time; an invalid path (unknown field, wrong kind for viz) is
      an error.
    enforcement: manual
  - id: dashflow-type.surface-syntax-type-blocks
    rule: >-
      All types use `type … end type` blocks; no brace-literal type forms (`record { }`, `enum { }`,
      `list<>`) in authoring.
    enforcement: test
  - id: dashflow-type.array-fixed-primitive-only
    rule: >-
      `array <primitive> <count> <FieldName>`: count is a compile-time constant, elements are primitives
      only; no unbounded or runtime-sized arrays in v1.
    enforcement: manual
  - id: dashflow-type.no-refinement-predicates
    rule: >-
      Refinement predicates (`string where non_empty`, `int where >= 0`) are not part of dashflow v1.
    enforcement: manual
  - id: dashflow-type.sql-and-dotnet-are-mapping-layers
    rule: >-
      SQL and .NET are mapping layers: SQL column metadata infers a DashSpec type, Execution maps aggregates
      at the connector boundary; CLR type names are not used in spec.
    enforcement: manual
  - id: dashflow-type.card-input-matches-rows-type
    rule: >-
      Card `input` must match `rows R`; diagram bindings reference fields of `R` with kind checks (`x`
      expects temporal kinds for time axis, etc.).
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/dataflow/data-plane
    kind: complements
  - target: data/transform/plugins
    kind: complements
  - target: data/types/plugins
    kind: complements
  - target: data/sql-dialect/datasource-and-dialect
    kind: complements
  - target: compiler/modeling-execution/split-fsharp
    kind: complements
  - target: language/document/authoring-layers
    kind: complements
  - target: presentation/card/cell-drill-tabular-payload
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/TypeSystem.fs
        member: DashType
      role: enforces
      invariants:
        - dashflow-type.no-dynamic-typing-in-ir
        - dashflow-type.primitives-closed-set
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/TypeSystem.fs
        member: RowTypeDef
      role: enforces
      invariants: [dashflow-type.aggregates-nominal]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/TypeCatalog.fs
        member: TypeCatalog
      role: subject
      invariants: [dashflow-type.field-paths-resolved-at-compile-time]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Types/TypeProjector.fs
        member: TypeProjector.parseTypeBlock
      role: enforces
      invariants: [dashflow-type.surface-syntax-type-blocks]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Types/RowTypeSchemaBridge.fs
        member: RowTypeSchemaBridge.toSchema
      role: subject
      invariants: [dashflow-type.sql-and-dotnet-are-mapping-layers]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/TypedRows/TypedRowsCompiler.cs
        member: TypedRowsCompiler.Compile
      role: enforces
      invariants: [dashflow-type.sql-and-dotnet-are-mapping-layers]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Data/DashValue.cs
        member: DashValue
      role: enforces
      invariants: [dashflow-type.value-types-only]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/TypeModuleParserTests.fs
        member: parse type block with optional fields
      role: enforces
      invariants: [dashflow-type.surface-syntax-type-blocks]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/TypeModuleParserTests.fs
        member: parse nested UDT field lines
      role: enforces
      invariants: [dashflow-type.aggregates-nominal]
---

## Value types only

The type system describes **values**, not object identity.

| Allowed | Not in v1 type system |
|---------|------------------------|
| Primitives | Reference types, `class`, entity identity |
| UDT (`type` … `end type`) | Pointer / shared mutable row handles |
| `array primitive N` on a field line | Unbounded or nested arrays (v1) |
| `optional` on a field line | `null` as a silent third state without `optional` |
| `rows R` where `R` is a UDT | Opaque cursor types on ports |

`rows R` is a **value snapshot stream** at the type level (immutable batch semantics). Execution may stream
implementation-wise; the **contract** is value-shaped.

Runtime may still use CLR values; **authoring and graph IR do not**.

## Canonical DashSpec types (SSOT — not SQL, not .NET)

**Do not** make T-SQL or C# type names the authoring SSOT. Dialects disagree (`DATETIME2` vs `timestamp`,
`NVARCHAR` length, timezone). Execution targets .NET; storage targets SQL — both **map from** DashSpec.

### Primitives (closed set, grow only by ADR)

| DashSpec | Meaning |
|----------|---------|
| `bool` | |
| `int` | 32-bit signed integer |
| `decimal` | Fixed-scale decimal (precision/scale in SQL mapping metadata when inferred) |
| `string` | Unicode text |
| `duration` | Elapsed time (not a clock reading) |

### Time in DashSpec — one family, no `instant` primitive

There is **no** separate type for “UTC facts” vs “local display”. Everything is stdlib **`Date`**, **`Time`**,
**`DateTime`** with **`UtcOffset`** on the value:

| `UtcOffset.TotalMinutes` | Meaning |
|--------------------------|---------|
| **0** | UTC frame (what SQL stores as `datetime2` / `occurred_at_utc` — clock reads **in UTC**) |
| **≠ 0** | Same types, civil frame shifted (e.g. reporting zone after builtin `to_zone` — `data/transform/plugins`) |

So **“UTC+0” is not another primitive** — it is **`Time` / `Date` / `DateTime` with `Offset` zero**. “Local”
is the **same types** with another offset (and fields adjusted when converting).

No `local_date`, `local_datetime`, or `instant` in the type language.

**Forbidden as data-plane types:** `string` masquerading as time on ports (display formatting belongs in
**present** only).

**Changed by the code (no separate decision).** Was: time is one stdlib family — `Date`, `Time`,
`DateTime` with `UtcOffset` on the value, declared in `<stdlib>/time.dashtype`. Now: `date`, `time` and
`datetime` are primitives of `DashPrimitive` (src/DashSpec.Modeling.Core/TypeSystem.fs); the UTC offset
rides the `datetime` wire value only (`DashDisplayDateTime.UtcOffsetMinutes`,
src/DashSpec.Abstractions/Data/DashDisplayDateTime.cs); no `.dashtype` file and no `UtcOffset` aggregate
exist in the tree.

### Aggregates (nested value types — not SQL `GROUP BY`)

**Aggregate** here means a **composite value type**: fields that are primitives or **other named types**, nested
to arbitrary depth (still value-only, no references).

Authoring form (aligned with dashspec `block` / `end` style):

```text
type Address
  string Street
  string House
  string City
end type

type OrderDetail
  int OrderCode
  Address CustomerAddress
end type
```

| Rule | Meaning |
|------|---------|
| Field line | `<Type> <FieldName>` — type first, then field name (PascalCase types, camelCase or PascalCase fields per style guide at parse time) |
| Nesting | Field type may be any UDT or primitive |
| Nominal | `OrderDetail` is a **name**; two types with identical fields are still distinct if names differ |
| Flat rows | SQL-shaped rows are aggregates too — all fields primitives at top level (`StakeholderKpiRow`) |

**Field paths** (for diagram bindings, transform steps, Designer):

```text
CustomerAddress.House
OrderDetail.CustomerAddress.City
```

- Inside a **card `input`** typed `rows OrderDetail`, diagram properties use paths **relative to one row**
  (default: `CustomerAddress.House`).
- Fully qualified paths (`OrderDetail.CustomerAddress.House`) are allowed when the same path is reused across
  types or in global expressions.
- Modeling resolves paths at compile time; invalid path = error (unknown field, wrong kind for viz).

**Rowset on ports:** `rows OrderDetail` — a table whose rows are `OrderDetail` values. Channel/transform
outputs use `rows <AggregateType>`.

**Surface syntax (normative):** all types use **`type` … `end type`** blocks (the block family of
`language/document/authoring-layers`). **No** brace-literal type forms (`record { }`, `enum { }`, `list<>`) in
authoring.

Optional SQL nullability: `optional string Notes` on a field line.

**No generic `list` or `enum` (v1):** “many values” for filters uses **`rows`** of a small UDT (see filter
types below) or SQL/transform.

Modeling (F#) may use an internal `DashType` DU; that is **not** an alternate authoring syntax.

**Not in the type language:** SQL `GROUP BY` / `SUM` — that is a **transform step** producing a new `rows R'`
aggregate type.

```text
type StakeholderKpiRow
  Date UsageDay
  string UserSam
  int PeakConcurrentApps
end type
```

- Definitions live in `.dashtype`, module `types { }`, or stdlib (`demo.types`).
- **Semantic types** with non-trivial behavior use **type plugins** (`data/types/plugins`); structural
  aggregates stay in `type` … `end type` blocks.
- SQL infer may propose a **flat** aggregate; authors may refactor to nested UDTs when the domain warrants it
  (no automatic nesting from dots in column names in v1).
- **SQL column → field:** source `from view` maps `user_sam` columns to aggregate fields (`UserSam` or
  explicit `map user_sam → UserSam` in source body when names differ).

### Fixed `array` (homogeneous vector)

One additional aggregate form for **fixed-length** component tuples (stdlib and advanced UDTs):

```text
type DateParts
  array int 3 YearMonthDay
end type
```

| Rule | Meaning |
|------|---------|
| Syntax | `array <primitive> <count> <FieldName>` — `count` is a compile-time constant |
| Element type | Primitives only (`int`, `bool`, …) — not `rows`, not nested `array` in v1 |
| Use | Rare; prefer named fields (`Year`, `Month`, `Day`). Vectors suit generated/stdlib glue |

No unbounded or runtime-sized arrays in v1.

### Stdlib calendar aggregates (`<stdlib>/time.dashtype`)

First-class **named** value types (block-based) in the base library — authors `import` or reference without
redefining:

```text
type UtcOffset
  int TotalMinutes
end type

type Time
  int Hour
  int Minute
  int Second
  UtcOffset Offset
end type

type Date
  int Year
  int Month
  int Day
  UtcOffset Offset
end type

type DateTime
  Date Day
  Time Clock
end type

type Week
  int Year
  int WeekNumber
end type

type Month
  int Year
  int MonthNumber
end type

type Year
  int Year
end type
```

| Type | Role |
|------|------|
| **UtcOffset** | Fixed offset from UTC (`TotalMinutes`; `0` = UTC civil frame). Authoring: **`transform use to_zone { zone = UTC±… }`** or **`offset_minutes`** — fixed offset only (no IANA / Windows zone ids in dashflow) |
| **Time** | Time of day in the frame of **`Offset`** (often paired with `Date`; alone for `time`-only SQL columns) |
| **Date** | Calendar day in the frame of **`Offset`** |
| **DateTime** | **`Date` + `Time`** (same idea as .NET `DateTime` ≈ `DateOnly` + `TimeOnly`, but nested UDTs). Modeling **requires** `Day.Offset` = `Clock.Offset` |
| **Week** | ISO week bucket in that calendar frame |
| **Month** / **Year** | Reporting grain labels on axes and group-by transforms |

The **`to_zone`** transform rewrites **`Date` / `Time` / `DateTime`** fields: same types, new `Offset` and
component values for the reporting zone. Converting **UTC+0 → Moscow** is not a type change.

Row fields from SQL UTC typically use **`DateTime`** (`Day` and `Clock` both **`Offset` 0**) on the **source**
output; after **`to_zone`**, a row may expose only **`Date UsageDay`** or **`Time PeakTime`** with reporting
offset.

#### Parallel to .NET (conceptual, not naming SSOT)

| .NET (modern) | DashSpec stdlib |
|---------------|-----------------|
| `DateOnly` | `Date` (+ `UtcOffset` on the value) |
| `TimeOnly` | `Time` (+ `UtcOffset`) |
| `DateTime` (date + time, no offset in the struct) | `DateTime` = nested **`Date Day`** + **`Time Clock`** |
| `DateTimeOffset` (instant + fixed offset) | Same **`DateTime`** when `Day.Offset` = `Clock.Offset`; zone/DST via **`to_zone`**, not a second primitive |

DashSpec does **not** use CLR type names in spec; Execution maps aggregates at the connector boundary.

Row example:

```text
type UsageDayRow
  Date UsageDay
  Time PeakTime
  int PeakConcurrentApps
end type
```

### Filter value types (separate from row types)

Filter ports use the same **`type` … `end type`** blocks (not generic collections):

```text
type UsageDateRange
  Date From
  Date To
end type

type SelectedAppNames
  string AppName
end type
```

`apply_filters` wiring: dashboard filter → port typed `UsageDateRange` or **`rows SelectedAppNames`** when the
UI is multi-select `IN` (one row per chosen value — reuses `rows`, no `list`).

`top_n` and similar: either fields on a small filter UDT or a dedicated transform parameter — not a built-in
`list`/`enum`.

Filter **application** lives in the **report internal flow** (the amendment of `data/dataflow/data-plane`),
not inside source nodes.

## SQL and .NET — mapping layers, not the language

```text
SQL column metadata  ──infer──►  DashSpec type  ──emit──►  .NET storage
                                       ▲
                                  author UDT / lock
```

### SQL → DashSpec (inference, per `@sqldialect`)

| T-SQL (illustrative) | DashSpec |
|----------------------|----------|
| `bit` | `bool` |
| `int`, `bigint` | `int` (widen rules explicit) |
| `decimal(p,s)` | `decimal` (p,s in mapping annotation) |
| `nvarchar(n)` / `varchar(n)` | `string` (n in mapping annotation) |
| `date` | `Date` (`Offset` 0 from SQL unless annotated) |
| `datetime2`, `datetimeoffset` (UTC normalized) | `DateTime` (`Offset` 0) |
| `time` | `Time` (`Offset` 0) or `duration` per column role |

Ambiguous columns (untyped `sql` ad-hoc) **must** be annotated in source output before graph wiring.

### DashSpec → .NET (Execution.Runtime)

| DashSpec | .NET (normative wire) |
|----------|------------------------|
| `bool` | `bool` |
| `int` | `int` |
| `decimal` | `decimal` |
| `string` | `string` |
| `Date` / `Time` / `DateTime` / `UtcOffset` | Execution maps to `DateOnly` / `TimeOnly` / `DateTime` or `DateTimeOffset` per field rules; composed `DateTime` expands to day + clock with matching offset |
| `optional T` | `T?` |

Authors **never** write `DateTime` in `.dashspec` / `.dashflow`.

## Ports and transforms (typed signatures)

Every node port:

```text
output kpi: rows StakeholderKpiRow
input raw: rows StakeholderKpiRow
```

Transform steps declare **type transformers** in the catalog, e.g.:

```text
to_zone: (rows R, zone, …) → rows R'
```

where `R'` is computed by Modeling rules (e.g. `DateTime` UTC+0 → `Date`/`Time` with reporting `UtcOffset`).
Invalid step chain = compile error.

**Card `input`** must match `rows R`; **diagram** bindings reference fields of `R` with kind checks (`x`
expects temporal kinds for time axis, etc.).

## Channel param surface vs filter values

Channel may declare **param surface** (names + filter **types** compatible with dashboard filters). **Values**
are wired only in **report internal flow** (`apply_filters` node). Channel `out` row type is **not**
parameterized by filter state in the type system — filtered output is a **downstream port** with the same or
narrowed `rows R` type.

---
type: ADR
schema_version: 2
title: "Typed row batch (`rows R`): wire model and analyzer rules"
description: >-
  The data plane carries typed row batches only: a schema from Modeling plus closed-set primitive
  cells, with analyzer rules that forbid untyped buffers and the legacy row API.
status: accepted
implementation: >-
  Implemented. RowTypeSchema, RowFieldSchema, DashValue, TypedDataRow, TypedRowBatch and
  DashPrimitiveKind (Bool, Int, Decimal, String, Duration, Date, Time, DateTime) live in
  src/DashSpec.Abstractions/Data; IDataSourceConnector.QueryAsync returns Task<TypedRowBatch>;
  CompiledQuery.RowSchema and RowTypeCatalog.FromDocument (over document.ResolvedRowTypeSchemas)
  exist; SqlRowMaterializer (src/DashSpec.Abstractions/Data/Acquisition, ReadRow / ReadAll) maps
  ADO readers to TypedRowBatch; DataSourceParser requires `infer` and then `rows <RowType>` on
  every datasource (view, sql, xlsx). The rules are checked by TypedRowWireAnalyzer
  (src/DashSpec.Analyzers, DSPEC031–034) next to UntypedRowBagAnalyzer (DSPEC030); the layers
  come from DashSpecLayerPaths (src/DashSpec.Analyzers/DashSpecLayerPaths.cs). RowBatch, DataRow
  and SqlInferredRow are not found under src, connectors, plugins or publishing, so DSPEC032–034
  only guard against their return. No test that runs these analyzers was found under tests/, so
  analyzer-backed rules are recorded as static-analysis. Phasing of the source: B0 — this
  decision, the rules and the TypedRowBatch model; B1 — migrate Execution / Core / Host and
  remove RowBatch; B2 — Modeling as SSOT (`type … end type`, `datasource … rows R`, RowTypeCatalog
  / CompiledQuery.RowSchema, no inference fallback). At migration the B2 pieces are present and
  SqlInferredRow is not found.
language: en-US
tags: [dashspec, adr, row-types]

dod:
  domain: data
  object: row-types
  decision: batch-analyzers

boundaries:
  why: >-
    The acquisition boundary analyzers (`quality/analyzers/data-acquisition-boundary`) removed
    `Dictionary<string, object?>` from the data plane (DSPEC030) but left CLR `object?` cells in
    `RowBatch` / `DataRow`. That is not the contract of the type system
    (`data/types/dashflow-type-system`): ports carry `rows R` with a declared row aggregate and
    DashSpec primitive cells at the wire boundary.
  when: >-
    Applies to the data plane after acquisition: Execution, connectors' query results and the
    Abstractions they share. Not in scope at B0: nested UDT cells (Address inside OrderDetail) —
    flat SQL rows only, nested wire in a later decision; `duration` / `Week` / `Month` stdlib
    instances on the wire — the kinds exist, mapping rules grow with transforms. Tests are out of
    scope for DSPEC031–034: fixtures may build via `TypedRowBatch` APIs only.
  where:
    include:
      - src/DashSpec.Abstractions/Data/**
      - src/DashSpec.Abstractions/Query/CompiledQuery.cs
      - src/DashSpec.Abstractions/Connectors/IDataSourceConnector.cs
      - src/DashSpec.Analyzers/TypedRowWireAnalyzer.cs
      - src/DashSpec.Analyzers/UntypedRowBagAnalyzer.cs
      - src/DashSpec.Execution.Runtime/RowTypeCatalog.cs
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - src/DashSpec.Modeling.Parse/DataSource/DataSourceParser.fs
    exclude:
      - tests/**

decision:
  what: >-
    The normative wire of the data plane is `TypedRowBatch`: `Schema` plus a list of `TypedDataRow`
    with ordinal-backed getters; a cell is a `DashValue` — a closed-set primitive, no `object` on
    the wire. The `RowTypeSchema` of every batch comes from Modeling (`type` … `end type`
    blocks in `module types <id>` units of `.ds` files); there is no `SqlInferredRow` or reader
    inference in connectors or Execution. `RowBatch`, `DataRow`, `object?[]` row buffers and
    `GetValueOrDefault(string)` on rows are forbidden in the data plane. Reading a `DbDataReader`,
    mapping to `DashValue` and constructing a `TypedRowBatch` is allowed only in acquisition
    materialization (`connectors/**`, `publishing/**` — the DDL write face of
    data/views/managed-views — and `Abstractions/Data/Acquisition/**`).
    `IDataSourceConnector.QueryAsync` returns a
    `TypedRowBatch` materialized with `CompiledQuery.RowSchema`. The Roslyn rules extend the
    acquisition analyzers with DSPEC031–034 at severity Error.
  trade_off: ""

alternatives: []

invariants:
  - id: row-batch.no-row-bags
    rule: >-
      No `Dictionary<string, object?>` row bags in the data plane and in Abstractions except
      Acquisition (DSPEC030).
    enforcement: static-analysis
  - id: row-batch.no-object-cells
    rule: >-
      No `object?[]` untyped cell buffers in the data plane (DSPEC031); cells are `DashValue`.
    enforcement: static-analysis
  - id: row-batch.no-legacy-materialization
    rule: >-
      No `RowBatch.Create` or other legacy materialization API in the data plane and in
      Abstractions except Acquisition (DSPEC032).
    enforcement: static-analysis
  - id: row-batch.no-legacy-row-access
    rule: >-
      No `DataRow.GetValueOrDefault` / `TryGetValue` in the data plane (DSPEC033).
    enforcement: static-analysis
  - id: row-batch.no-legacy-row-types
    rule: >-
      No type references to `RowBatch` or `DataRow` in the data plane (DSPEC034).
    enforcement: static-analysis
  - id: row-batch.acquisition-only-materialization
    rule: >-
      Reading a `DbDataReader` and mapping it to `DashValue` / `TypedRowBatch` happens only in
      acquisition materialization: `connectors/**` and `Abstractions/Data/Acquisition/**`.
    enforcement: manual
  - id: row-batch.schema-from-modeling
    rule: >-
      The `RowTypeSchema` of every batch comes from Modeling; there is no `SqlInferredRow` or
      reader inference in connectors or Execution.
    enforcement: manual
  - id: row-batch.connector-returns-typed-batch
    rule: >-
      `IDataSourceConnector.QueryAsync` returns a `TypedRowBatch` materialized with
      `CompiledQuery.RowSchema`; no reader inference.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/types/dashflow-type-system
    kind: extends
  - target: quality/analyzers/data-acquisition-boundary
    kind: extends
  - target: quality/architecture-tests/build-guards
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Analyzers/TypedRowWireAnalyzer.cs
        member: TypedRowWireAnalyzer
      role: enforces
      invariants:
        - row-batch.no-object-cells
        - row-batch.no-legacy-materialization
        - row-batch.no-legacy-row-access
        - row-batch.no-legacy-row-types
    - anchor:
        family: code
        file: src/DashSpec.Analyzers/UntypedRowBagAnalyzer.cs
        member: UntypedRowBagAnalyzer
      role: enforces
      invariants: [row-batch.no-row-bags]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Data/Acquisition/SqlRowMaterializer.cs
        member: SqlRowMaterializer.ReadRow
      role: exception
      invariants:
        - row-batch.acquisition-only-materialization
        - row-batch.no-object-cells
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Connectors/IDataSourceConnector.cs
        member: IDataSourceConnector.QueryAsync
      role: enforces
      invariants: [row-batch.connector-returns-typed-batch]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Query/CompiledQuery.cs
        member: CompiledQuery.RowSchema
      role: enforces
      invariants: [row-batch.connector-returns-typed-batch]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/RowTypeCatalog.cs
        member: RowTypeCatalog.FromDocument
      role: enforces
      invariants: [row-batch.schema-from-modeling]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataSource/DataSourceParser.fs
        member: DataSourceParser.readRowsType
      role: enforces
      invariants: [row-batch.schema-from-modeling]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Data/TypedRowBatch.cs
        member: TypedRowBatch
      role: subject
      invariants: [row-batch.no-object-cells]
---

## Normative wire (Execution, post-acquisition)

| Type | Role |
|------|------|
| **`RowTypeSchema`** | Nominal row type name + ordered `RowFieldSchema` (field name + `DashPrimitiveKind` + optional) |
| **`DashValue`** | Closed-set primitive cell (no `object` on the wire) |
| **`TypedRowBatch`** | `Schema` + `IReadOnlyList<TypedDataRow>` |
| **`TypedDataRow`** | Ordinal-backed getters (`GetInt32`, `GetString`, `GetDateTimeUtc`, …) |

**Forbidden in data plane:** `RowBatch`, `DataRow`, `object?[]` row buffers, `GetValueOrDefault(string)`
on rows.

**Allowed only in acquisition materialization** (`connectors/**`, `Abstractions/Data/Acquisition/**`):
read `DbDataReader`, map to `DashValue`, construct `TypedRowBatch`.

## Analyzer rules (Roslyn, extend `quality/analyzers/data-acquisition-boundary`)

| Id | Layer | Rule |
|----|-------|------|
| **DSPEC030** | data plane + Abstractions (except Acquisition) | No `Dictionary<string, object?>` row bags |
| **DSPEC031** | data plane | No `object?[]` (untyped cell buffers) |
| **DSPEC032** | data plane + Abstractions (except Acquisition) | No `RowBatch.Create` / legacy materialization API |
| **DSPEC033** | data plane | No `DataRow.GetValueOrDefault` / `TryGetValue` |
| **DSPEC034** | data plane | No type references to `RowBatch` or `DataRow` |

Severity: **Error**.

## Connector contract

`IDataSourceConnector.QueryAsync` returns **`TypedRowBatch`** materialized with
**`CompiledQuery.RowSchema`** (Modeling SSOT). **No** reader inference (`SqlInferredRow`).

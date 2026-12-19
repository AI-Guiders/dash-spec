---
type: ADR
schema_version: 2
title: "Semantic types as plugins"
description: >-
  Value semantics that must not grow into the DashSpec DSL — money rules, opaque ids, calendars —
  come from type plugins: DashSpec owns the structural layer and the surface contract, the plugin
  owns parsing, validation and mapping.
status: accepted
implementation: >-
  Status qualifier of the original: accepted as a concept, the loader phased. Nothing of the
  contract is in the code: `ITypePlugin`, `IValueType` and `TypeManifest` are absent from
  `src`, `tests` and `plugins`; the only mention is the plugin kind table in
  `docs/sdk/README.md`. The loading mechanism itself exists (`[[plugins.load]]` in the runtime
  TOML, `DashSpecTomlLoader`), but no plugin kind for types is registered. `import types from
  <namespace>` exists and imports the row types declared in `module types` units of that
  namespace (`ImportKind.Types`, src/DashSpec.Modeling.Core/ImportKind.fs) — plain
  `type … end type` aggregates, not plugin value types. The standard-library primitives are
  ordinary primitives of `DashPrimitive` (data/types/dashflow-type-system), not builtin type
  plugins.
language: en-US
tags: [dashspec, adr, types]

dod:
  domain: data
  object: types
  decision: plugins

boundaries:
  why: >-
    The DashSpec type system (data/types/dashflow-type-system) defines a closed standard library
    (`int`, `Date`, `DateTime`, …) and author-defined aggregates (`type … end type`) — enough for
    most row shapes and graph wiring. Some domains need value algebra that must not grow into the
    DashSpec DSL: money with currency rules, opaque ids with validation, geo, industry codes,
    custom temporal calendars, encrypted tokens. A type expression language inside `.dashflow` /
    `.dashtype` would recreate a general-purpose platform — the same anti-pattern as transforms.
    Connectors (data/connectors/as-plugins) and transforms (data/transform/plugins) already use
    plugins plus a manifest id; types can follow the same symmetry.
  when: >-
    Applies when the behaviour of a value type is non-trivial: `type use <plugin_type_id>` or
    `type Money from acme.money`. The default path stays plain aggregates in the spec; plugins
    are an escape hatch, not the default authoring path. Not covered: turning every
    `type CustomerAddress` block into a plugin (the structural user-defined type stays in the
    spec); method calls or expressions on values in `.dashflow` / `.dashspec`; reference types,
    ORM entities, or plugin types that hide their field list from Modeling.
  where:
    include:
      - docs/sdk/README.md
      - src/DashSpec.Abstractions/Plugins/**
      - src/DashSpec.Modeling.Core/TypeSystem.fs
    exclude: []

decision:
  what: >-
    Two layers that must not be collapsed. Structural: DashSpec owns `type … end type` blocks,
    field paths, `rows R`, port wiring and the compile-time graph. Semantic: DashSpec owns only
    the surface contract — the type name (id), the properties visible to bindings, and optional
    parameters on the type ref; the plugin owns parsing, validation, comparison, SQL/CLR mapping,
    calendar logic and hashing for group-by. Standard-library primitives (`Date`, `Time`,
    `UtcOffset`, …) ship as built-in type plugins with fixed ids, the same pattern as the
    built-in transform `to_zone`; authors still import the standard-library names, and the parser
    does not special-case them beyond a registry lookup. Authoring exposes the type id,
    properties, property paths and block-param literals only: methods are not callable from spec
    expressions in v1 — they exist on the plugin API for Execution and transforms, and a method
    that must appear in authoring is a transform or a named plugin operation. `TypeManifest` is
    the single source of truth for the Designer schema preview and edge compatibility; Modeling
    queries it for the graph check and may call pure plugin hooks for assignability, with no
    implicit coercion. Loading uses the same `[[plugins.load]]` as connectors and transforms;
    the registry merges built-in and external types. The strictness of the type system is
    unchanged: no `object` / `json` on ports, no user-defined functions in spec, value-only
    types, compile-time wiring with a diagnostic on mismatch.
  trade_off: ""

alternatives: []

invariants:
  - id: type-plugin.two-layers
    rule: >-
      Structural types (`type … end type`, field paths, `rows R`, port wiring, compile-time graph)
      stay with DashSpec; a type plugin owns only the semantic layer — parsing, validation,
      comparison, SQL/CLR mapping, calendar logic, hashing.
    enforcement: manual
  - id: type-plugin.methods-not-in-spec
    rule: >-
      Methods are not callable from spec expressions in v1; a method that must appear in
      authoring is a transform or a named plugin operation, not `row.Amount.Normalize()` in the
      DSL.
    enforcement: manual
  - id: type-plugin.manifest-is-the-contract
    rule: >-
      A plugin type declares a `TypeManifest` that Modeling can read without running user
      queries; a plugin cannot opt out of the manifest.
    enforcement: manual
  - id: type-plugin.literals-in-block-params-only
    rule: >-
      Plugin-defined literal syntax appears in block params only (like transform params), not in
      arbitrary expressions.
    enforcement: manual
  - id: type-plugin.no-implicit-coercion
    rule: >-
      Assignability goes through pure plugin hooks; a plugin type converts to another type only
      via an explicit transform, not by implicit coercion.
    enforcement: manual
  - id: type-plugin.strictness-unchanged
    rule: >-
      No `object` / `json` on ports; no user-defined functions in spec; plugin types are values
      with no shared mutable handles; a wiring mismatch is a diagnostic.
    enforcement: manual
  - id: type-plugin.breaking-manifest-change-is-major
    rule: >-
      A breaking manifest change is a dll major version; locked `.dashtype` and source output
      declarations detect the drift at compile time.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/types/dashflow-type-system
    kind: extends
  - target: data/connectors/as-plugins
    kind: complements
  - target: data/transform/plugins
    kind: complements
  - target: plugins/abstractions/sdk
    kind: complements

code_correspondence:
  anchors: []
---

## Two layers (do not collapse them)

| Layer | What DashSpec owns | What plugins own |
|-------|-------------------|------------------|
| **Structural** | `type` … `end type` blocks, field paths, `rows R`, port wiring, compile-time graph | — |
| **Semantic** | **Surface contract** only: type **name** (id), **properties** visible to bindings, optional **parameters** on the type ref | Parsing, validation, comparison, SQL/CLR mapping, DST/calendar logic, hashing for group-by |

**Default path:** plain aggregates in spec. **Escape hatch:** `type use <plugin_type_id>` (or
`type Money from acme.money`) when behavior is non-trivial.

Stdlib primitives (`Date`, `Time`, `UtcOffset`, …) ship as **builtin type plugins** with fixed
ids — the same pattern as the builtin transform `to_zone`. Authors still **import** stdlib names;
implementation is not special-cased in the parser beyond registry lookup.

## Authoring surface (contract)

DashSpec exposes only what Modeling and Designer need **without** executing arbitrary user code
at compile time:

| Surface | Role |
|---------|------|
| **Type id** | Registry key (`stdlib.date`, `acme.money`) |
| **Properties** | Named fields for diagram bindings and transform port schemas (`Amount`, `Currency`) |
| **Property paths** | Nested paths when the plugin declares a composite shape (`Amount.Scale`) |
| **Methods** | **Not** callable from spec expressions in v1. Methods exist on the **plugin API** for Execution / transforms (e.g. `Normalize()`, `ToReportingCurrency()`). If a method must appear in authoring, it is a **transform** (`transform use`) or a **named plugin operation** in the manifest — not `row.Amount.Normalize()` in DSL. |
| **Literals** | Plugin-defined literal syntax in **block params only** (like transform params): `currency = USD`, not arbitrary expressions |

```text
import types from acme.types

source kpi {
  from view demo.v_kpi
  output kpi: rows KpiRow
}

type KpiRow
  acme.money Revenue
  Date UsageDay
end type
```

Or sugar:

```text
type Revenue from acme.money
```

Field lines then reference **plugin types** wherever a primitive or user-defined type name is
allowed on a port.

## Plugin contract

```csharp
public interface ITypePlugin
{
    string Id { get; }
    void ConfigureServices(IServiceCollection services, IConfiguration configuration);
}

/// <summary>Metadata + behavior for one named value type.</summary>
public interface IValueType
{
    string Id { get; }
    /// <summary>Fields/kinds for Modeling — must be available without running user queries.</summary>
    TypeManifest Manifest { get; }
    bool TryParseLiteral(string literal, out object? value, out string? error);
    bool IsAssignableTo(IValueType target, AssignmentContext ctx);
    // Execution: compare, hash, map from SqlCell, map to parameter, etc.
}
```

- **`TypeManifest`** is the single source of truth for the Designer schema preview and edge
  compatibility (like `TransformSignature`).
- Modeling (F#) **queries the manifest** for the graph check; it may call **pure** plugin hooks
  for assignability (`acme.money` → `decimal` only via an explicit transform, not implicit
  coercion).

Loading: the same `[[plugins.load]]` as connectors and transforms; the registry merges builtin and
external types.

## What stays strict (the type system is unchanged in spirit)

| Still true | Reason |
|------------|--------|
| No `object` / `json` on ports | Plugins declare concrete manifests |
| No user-defined functions in spec | Logic lives in the plugin dll or a SQL view |
| Value-only | Plugin types are still values; no shared mutable handles |
| Compile-time wiring | Mismatch = diagnostic; a plugin cannot opt out of the manifest |

## DSL power budget (types)

| In spec | In type plugin |
|---------|----------------|
| Name the type on a field line, `type use`, literals in params | Validation, parsing, locale, crypto, odd SQL types |
| Property paths for bindings | Internal representation |
| `rows R` where `R` mixes stdlib and plugin fields | Row materialization at the connector boundary |

Promote to a **SQL view column** or a **builtin stdlib type** when the domain is universal; keep
a **product plugin** for one-off semantics.

## Author personas (honest split)

| Persona | Typical work | Writes C#/dll? |
|---------|----------------|----------------|
| **Report author** | `.dashspec`, cards, filters, source `from view`, graph wiring with **builtin** transform ids | No |
| **Power author** | `.dashtype`, `.dashflow`, nested user-defined types, report internal graph, runtime `[[plugins.load]]` of **vendor-shipped** packages | No — but needs platform literacy (manifest ids, signatures) |
| **Platform / product dev** | New connectors, transforms, semantic types; promotes recurring patterns into **stdlib builtins** | Yes |

**Target:** about **95%** of dashboards never load a custom type plugin. They use the stdlib
(`Date`, `Time`, `DateTime`, filters as user-defined types), builtin transforms (`to_zone`,
`apply_filters`, `project`), and **SQL views** for heavy shaping. The remaining ~5% is
product-specific semantics (money rules, proprietary codes) — that author is effectively a
**developer** or consumes a dll built by the platform team.

The success metric for the stdlib: each release shrinks the 5% by promoting stable patterns to
builtins (the same as for connectors and transforms).

## Phased delivery

| Phase | Deliverable |
|-------|-------------|
| **T0** | `ITypePlugin` / `IValueType` + `TypeManifest` in Abstractions; stdlib types registered as builtins |
| **T1** | Modeling reads manifests for port check + path validation |
| **T2** | Connector SQL infer proposes plugin types via manifest hints |
| **T3** | External `[[plugins.load]]` types; Designer shows plugin property trees |

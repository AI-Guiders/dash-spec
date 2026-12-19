---
type: ADR
schema_version: 2
title: "DashSpec SDK (plugin author surface)"
description: >-
  The plugin author surface is a versioned contract delivered as the NuGet package
  `DashSpec.Abstractions` plus docs and templates; parser, modeling and execution stay internal,
  and plugins never reference Host, Modeling or Execution.
status: accepted
implementation: >-
  Packaging is phased (original status: Accepted (packaging phased)). Phase S0 is in the
  repository: `src/DashSpec.Abstractions/DashSpec.Abstractions.csproj` is packable (`IsPackable`,
  `PackageId` = `DashSpec.Abstractions`, version 0.2.0, README packed from `docs/sdk/README.md`)
  and `docs/sdk/README.md` exists. Not found: the packages `DashSpec.Sdk` and
  `DashSpec.Sdk.Templates`, the interfaces `ITransformPlugin`, `IDataFlowTransform`, `ITypePlugin`,
  `IValueType`, a `transforms/` folder, `samples/sdk-connector/`, and manifest keys `sdk_min` /
  `sdk_max` in code (they are mentioned only in `architecture/release-manifest.json`, which
  records that the package is not published yet). `DashSpec.Abstractions` still references
  `Microsoft.AspNetCore.App`; the split into `DashSpec.Sdk.DataFlow` / `DashSpec.Sdk.Hosting`
  is not done. Connectors reference the Abstractions project in-repo.
language: en-US
tags: [dashspec, adr, abstractions]

dod:
  domain: plugins
  object: abstractions
  decision: sdk

boundaries:
  why: >-
    Connectors already depend on `DashSpec.Abstractions` in-repo (`connectors/DashSpec.Connector.*`).
    Transforms and semantic types (`data/transform/plugins`, `data/types/plugins`) add more
    plugin surfaces. Report authors stay on stdlib (about 95%); platform developers need a
    stable, versioned contract outside the monorepo — not project references to
    `src/DashSpec.Core`. Without an explicit SDK boundary, plugin authors accidentally reference
    Host, Modeling, or Execution internals and break on every refactor.
  when: >-
    Applies to what is shipped to plugin authors — connector, transform, type and host-extension
    plugins — and to the public contract `DashSpec.Abstractions`. Not covered: shipping Modeling
    F# or the parser as NuGet for "custom language extensions"; an SDK that allows arbitrary spec
    eval or scripting of host APIs without tier review (`PluginTier` stays for host extensions).
  where:
    include:
      - src/DashSpec.Abstractions/DashSpec.Abstractions.csproj
      - src/DashSpec.Abstractions/Connectors/IConnectorPlugin.cs
      - src/DashSpec.Abstractions/Connectors/IDataSourceConnector.cs
      - src/DashSpec.Abstractions/Query/CompiledQuery.cs
      - src/DashSpec.Abstractions/Plugins/PluginTier.cs
      - docs/sdk/README.md
      - connectors/**
    exclude: []

decision:
  what: >-
    DashSpec SDK = NuGet-delivered contracts + docs/templates, not a fork of the platform.
    Shipped to plugin authors: plugin interfaces + DTOs (queries, manifests, registries), the
    documented manifest TOML (`[[plugins.load]]`), semver + changelog for breaking interface
    changes, templates + sample projects. Internal, not in SDK: parser, `.dashspec` AST, F#
    Modeling, Host Blazor UI / layout / filters UI, execution graph runner, SQL compiler;
    builtin implementations may only reference the SDK. Host and builtins implement SDK types;
    they do not re-export Core/Modeling types to plugins. Package layout: `DashSpec.Abstractions`
    (`IConnectorPlugin`, `IDataSourceConnector`, `CompiledQuery`, …; to add `ITransformPlugin`,
    `IDataFlowTransform`, `ITypePlugin`, `IValueType`, shared manifest DTOs), meta package
    `DashSpec.Sdk` (reference to Abstractions + README link; optional future
    `DashSpec.Sdk.Analyzers`), later `DashSpec.Sdk.Templates` (`dashspec-connector`,
    `dashspec-transform`, `dashspec-type`, `dashspec-host-extension`). Versioning: SDK semver
    tracks the `DashSpec.Abstractions` assembly version, aligned with the Host major on a
    breaking plugin API change; a plugin dll declares its supported SDK range in the manifest
    (optional v1.1): `sdk_min = "0.2"`, `sdk_max = "0.x"`; the report spec version is
    independent of the SDK — authors on stdlib never pin the SDK. Documentation surface is a
    single entry, `docs/sdk/README.md`: which interface for which plugin kind; manifest + folder
    layout; local F5; do not reference `DashSpec.Core`, `DashSpec.Modeling.*`,
    `DashSpec.Execution.*` from product plugins. Delivery is phased S0–S3 (table below).
  trade_off: >-
    The public API is only the Abstractions XML docs plus this decision; everything else is an
    implementation detail, so plugin authors get a narrow surface and host-API scripting stays
    behind tier review. Until the future package split, `DashSpec.Abstractions` carries the
    `Microsoft.AspNetCore.App` reference needed by host extension plugins.

alternatives: []

invariants:
  - id: sdk.contracts-only
    rule: >-
      The SDK ships plugin interfaces + DTOs, the documented manifest and semver; parser,
      `.dashspec` AST, F# Modeling, Host Blazor UI, execution graph runner and SQL compiler are
      internal.
    enforcement: manual
  - id: sdk.no-core-reexports
    rule: >-
      Host and builtins implement SDK types and do not re-export Core/Modeling types to plugins;
      product plugins do not reference `DashSpec.Core`, `DashSpec.Modeling.*`,
      `DashSpec.Execution.*`.
    enforcement: manual
  - id: sdk.semver-tracks-abstractions
    rule: >-
      SDK semver tracks the `DashSpec.Abstractions` assembly version and aligns with the Host
      major on a breaking plugin API change.
    enforcement: manual
  - id: sdk.spec-version-independent
    rule: >-
      The report spec version is independent of the SDK; authors on stdlib never pin the SDK.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/connectors/as-plugins
    kind: complements
  - target: data/transform/plugins
    kind: complements
  - target: data/types/plugins
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/DashSpec.Abstractions.csproj
      role: enforces
      invariants: [sdk.contracts-only]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Connectors/IConnectorPlugin.cs
        member: IConnectorPlugin
      role: subject
      invariants: [sdk.contracts-only]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Connectors/IDataSourceConnector.cs
        member: IDataSourceConnector
      role: subject
      invariants: [sdk.contracts-only]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Query/CompiledQuery.cs
        member: CompiledQuery
      role: subject
      invariants: [sdk.contracts-only]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/PluginTier.cs
        member: PluginTier
      role: subject
      invariants: [sdk.no-core-reexports]
---

## Product split

| Ship to plugin authors | Internal (not in SDK) |
|------------------------|------------------------|
| Plugin interfaces + DTOs (queries, manifests, registries) | Parser, `.dashspec` AST, F# Modeling |
| Documented manifest TOML (`[[plugins.load]]`) | Host Blazor UI, layout, filters UI |
| Semver + changelog for breaking interface changes | Execution graph runner, SQL compiler |
| Templates + sample projects | Builtin implementations (may **reference** SDK only) |

## NuGet packages (v1 layout)

| Package | Contents | Consumer |
|---------|----------|----------|
| **`DashSpec.Abstractions`** | `IConnectorPlugin`, `IDataSourceConnector`, `CompiledQuery`, …; **add** `ITransformPlugin`, `IDataFlowTransform`, `ITypePlugin`, `IValueType`, shared manifest DTOs | All plugin dlls |
| **`DashSpec.Sdk`** (meta) | `PackageReference` to `DashSpec.Abstractions` + README link; optional future `DashSpec.Sdk.Analyzers` | `dotnet new` projects |
| **`DashSpec.Sdk.Templates`** (later) | `dashspec-connector`, `dashspec-transform`, `dashspec-type`, `dashspec-host-extension` | Platform dev CLI |

Repo mapping:

```text
src/DashSpec.Abstractions/     → pack as DashSpec.Abstractions
connectors/DashSpec.Connector.*  → reference SDK package (or ProjectReference in monorepo only)
transforms/ (future)             → same pattern as connectors/
```

## Documentation surface

Single entry: `docs/sdk/README.md` (RU + EN later):

- which interface for which plugin kind;
- manifest + folder layout (`connectors/`, `transforms/`, `plugins/`);
- local F5: copy dll next to Host or `[[plugins.load]]`;
- **do not reference** `DashSpec.Core`, `DashSpec.Modeling.*`, `DashSpec.Execution.*` from
  product plugins.

## Future package split (non-blocking)

`DashSpec.Abstractions` today references `Microsoft.AspNetCore.App` for Host extension plugins
(`IDashSpecPlugin`, viz). When transform/type plugins land, consider:

| Package | Purpose |
|---------|---------|
| `DashSpec.Sdk.DataFlow` | Transforms + types + row DTOs — **no** ASP.NET |
| `DashSpec.Sdk.Hosting` | Card/viz/endpoint contributors |

Meta `DashSpec.Sdk` references both. The monorepo can merge until download size hurts.

## Phased delivery

| Phase | Deliverable |
|-------|-------------|
| **S0** | This decision; `IsPackable` + `PackageId` on `DashSpec.Abstractions`; `docs/sdk/README.md` |
| **S1** | CI `dotnet pack` artifact; publish to GitHub Packages / internal feed; connectors sample uses PackageReference in optional `samples/sdk-connector/` |
| **S2** | Transform/type interfaces in Abstractions; `dotnet new` templates |
| **S3** | `DashSpec.Sdk.Testing` — in-memory harness to run one transform against fixture rows (no full Host) |

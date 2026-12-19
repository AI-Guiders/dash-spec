---
type: ADR
schema_version: 2
title: "DashSpec SDK (plugin author surface)"
description: >-
  The plugin author surface is a versioned contract — `DashSpec.Abstractions`, packable as a NuGet
  package — plus docs and templates; parser, modeling and execution stay internal: the contract is
  the only thing promised to plugin authors outside the repository, while the plugins that ship
  with the repository also reference internal projects.
status: accepted
implementation: >-
  In the repository: `src/DashSpec.Abstractions/DashSpec.Abstractions.csproj` is packable
  (`IsPackable`, `PackageId` = `DashSpec.Abstractions`, `Version` 0.2.0 on its own line while the
  product is at `VersionPrefix` 0.5.1 in `Directory.Build.props`); `docs/sdk/README.md` exists and
  is packed as the package README. Publishing to NuGet is deferred by `host/release/boundary`
  (`nuget.status = deferred` in `architecture/release-manifest.json`): the connectors
  (`connectors/DashSpec.Connector.SqlServer`, `.Postgres`, `.WitDb`) and the plugin template
  `templates/dashspec-extension` (`dotnet new dashspec-extension`) take the contract by
  `ProjectReference`. They reference
  `DashSpec.Abstractions` alone as an assembly (the connectors also import the build-time
  analyzers `DashSpec.Analyzers`); no test or analyzer checks this. Plugins under `plugins/**` that ship with the repository do reference internal projects
  (`DashSpec.Execution.*`, `DashSpec.Modeling.*`, `DashSpec.Viz`, …) — see the paragraph
  "Changed by the code" under "Product split". Not implemented: the packages `DashSpec.Sdk`,
  `DashSpec.Sdk.Templates`, `DashSpec.Sdk.Analyzers`, `DashSpec.Sdk.Testing`; the interfaces
  `ITransformPlugin`, `IDataFlowTransform`, `ITypePlugin`, `IValueType` (named only in
  `docs/sdk/README.md`); a `transforms/` folder; `samples/sdk-connector/`; the manifest keys
  `sdk_min` / `sdk_max` (named only in `architecture/release-manifest.json` and
  `docs/RELEASING.md`); the split into `DashSpec.Sdk.DataFlow` / `DashSpec.Sdk.Hosting` —
  `DashSpec.Abstractions` still carries `FrameworkReference` to `Microsoft.AspNetCore.App`.
  The repository has no CI workflow, so phases S1–S3 of the delivery table have not started;
  S0 is done.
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
      - templates/dashspec-extension/**
    exclude: []

decision:
  what: >-
    DashSpec SDK = NuGet-delivered contracts + docs/templates, not a fork of the platform.
    Shipped to plugin authors: plugin interfaces + DTOs (queries, manifests, registries), the
    documented manifest TOML (`[[plugins.load]]`), semver + changelog for breaking interface
    changes, templates + sample projects. Internal, not in SDK: parser, `.ds` unit AST, F#
    Modeling, Host Blazor UI / layout / filters UI, execution graph runner, SQL compiler.
    Host and builtins implement SDK types. The SDK-only rule binds what is delivered to plugin
    authors outside the repository: the contract `DashSpec.Abstractions` is the only project
    they reference, as the connectors and the plugin template `templates/dashspec-extension`
    do. Plugins that ship with the repository (`plugins/**`) are platform code and reference
    internal projects as they need (`DashSpec.Execution.*`, `DashSpec.Modeling.*`,
    `DashSpec.Viz`, …); none of them references `DashSpec.Host`. Package layout:
    `DashSpec.Abstractions` (`IConnectorPlugin`, `IDataSourceConnector`, `CompiledQuery`, …;
    to add `ITransformPlugin`, `IDataFlowTransform`, `ITypePlugin`, `IValueType`, shared manifest
    DTOs), meta package `DashSpec.Sdk` (reference to Abstractions + README link; optional future
    `DashSpec.Sdk.Analyzers`), later `DashSpec.Sdk.Templates` (`dashspec-connector`,
    `dashspec-transform`, `dashspec-type`, `dashspec-host-extension`). Versioning: SDK semver
    is the `DashSpec.Abstractions` assembly version on its own line, bumped by semver only when
    the contract itself changes (`host/release/boundary`); a plugin dll declares its supported
    SDK range in the manifest (optional v1.1): `sdk_min = "0.2"`, `sdk_max = "0.x"`; the report
    spec version is independent of the SDK — authors on stdlib never pin the SDK. Documentation
    surface is a single entry, `docs/sdk/README.md`: which interface for which plugin kind;
    manifest + folder layout; local F5; do not reference `DashSpec.Core`, `DashSpec.Modeling.*`,
    `DashSpec.Execution.*` from a plugin built outside the repository. Delivery is phased
    S0–S3 (table below).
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
      `.ds` unit AST, F# Modeling, Host Blazor UI, execution graph runner and SQL compiler are
      internal.
    enforcement: manual
  - id: sdk.no-core-reexports
    rule: >-
      Host and builtins implement SDK types. A plugin built outside the repository references
      `DashSpec.Abstractions` only — not `DashSpec.Core`, `DashSpec.Modeling.*`,
      `DashSpec.Execution.*` or `DashSpec.Host`; the connectors and the template
      `templates/dashspec-extension` are the in-repo examples. Plugins under `plugins/**` that
      ship with the repository may reference internal projects; none of them references
      `DashSpec.Host`.
    enforcement: manual
  - id: sdk.semver-tracks-abstractions
    rule: >-
      SDK semver is the `DashSpec.Abstractions` assembly version on its own line, bumped by
      semver only when the contract itself changes (`host/release/boundary`); it does not follow
      the product version.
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
  - target: host/release/boundary
    kind: complements
  - target: language/document/module-kinds-by-plugins
    kind: complements
  - target: plugins/viz/vertical-viz-plugins
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: xml
        file: src/DashSpec.Abstractions/DashSpec.Abstractions.csproj
      role: subject
      invariants: [sdk.contracts-only, sdk.semver-tracks-abstractions]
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
      invariants: [sdk.contracts-only]
    - anchor:
        family: xml
        file: connectors/DashSpec.Connector.SqlServer/DashSpec.Connector.SqlServer.csproj
      role: subject
      invariants: [sdk.no-core-reexports]
    - anchor:
        family: xml
        file: templates/dashspec-extension/MyProduct.DashSpec.csproj
      role: subject
      invariants: [sdk.no-core-reexports]
    - anchor:
        family: xml
        file: plugins/DashSpec.Plugin.Studio/DashSpec.Plugin.Studio.csproj
      role: exception
      invariants: [sdk.no-core-reexports]
---

## Product split

Now: the unit file type is `.ds` and its AST is `DashSpecAst`
(`src/DashSpec.Modeling.Parse/Syntax/DashSpecAst.fs`; `language/syntax/single-unit-file-type`).

| Ship to plugin authors | Internal (not in SDK) |
|------------------------|------------------------|
| Plugin interfaces + DTOs (queries, manifests, registries) | Parser, `.dashspec` AST, F# Modeling |
| Documented manifest TOML (`[[plugins.load]]`) | Host Blazor UI, layout, filters UI |
| Semver + changelog for breaking interface changes | Execution graph runner, SQL compiler |
| Templates + sample projects | Builtin implementations (may **reference** SDK only) |

**Changed by the code (no separate decision).** Was: builtin implementations may reference the
SDK only; Host and builtins do not re-export Core/Modeling types to plugins; product plugins do
not reference `DashSpec.Core`, `DashSpec.Modeling.*`, `DashSpec.Execution.*`. Now:
`DashSpec.Abstractions` alone is referenced as an assembly by the connectors
(`connectors/**/*.csproj`; they also import the build-time analyzers `DashSpec.Analyzers`), the
template `templates/dashspec-extension/MyProduct.DashSpec.csproj` and the plugins
`DashSpec.Plugin.Admin`, `.Links`, `.ViewSwitch`. The other plugins under `plugins/**` reference
internal projects: `plugins/viz/DashSpec.Plugin.Viz.Builtins/DashSpec.Plugin.Viz.Builtins.csproj`
— `DashSpec.Execution.Runtime`, `DashSpec.Presentation`, `DashSpec.Viz`;
`plugins/DashSpec.Plugin.Studio/DashSpec.Plugin.Studio.csproj` — the Execution, Modeling,
CodeCenter, Composition, Presentation and Surface.Blazor projects;
`plugins/DashSpec.Plugin.Git/DashSpec.Plugin.Git.csproj` (tier `product`) —
`DashSpec.Execution.Core`, `DashSpec.Compiler.Contract`. The remaining plugins
(`Commands`, `Export`, `GraphRender`, `Input`, `Filter.Builtins`, `Stack.Radzen`, `Viz.ECharts`,
`Viz.Radzen`) reference internal projects too. A module-kind plugin references
`Modeling.Parse` by decision (`language/document/module-kinds-by-plugins`); the viz contract
`DashSpec.Viz` exposes the Modeling type `CardDefinition` to viz plugins
(`src/DashSpec.Viz/ModelAliases.cs`, `plugins/viz/vertical-viz-plugins`). No plugin references
`DashSpec.Host`, and no test or analyzer checks any of this.

## NuGet packages (v1 layout)

| Package | Contents | Consumer |
|---------|----------|----------|
| **`DashSpec.Abstractions`** | `IConnectorPlugin`, `IDataSourceConnector`, `CompiledQuery`, …; **add** `ITransformPlugin`, `IDataFlowTransform`, `ITypePlugin`, `IValueType`, shared manifest DTOs | All plugin dlls |
| **`DashSpec.Sdk`** (meta) | `PackageReference` to `DashSpec.Abstractions` + README link; optional future `DashSpec.Sdk.Analyzers` | `dotnet new` projects |
| **`DashSpec.Sdk.Templates`** (later) | `dashspec-connector`, `dashspec-transform`, `dashspec-type`, `dashspec-host-extension` | Platform dev CLI |

Now: the repository has one template — `templates/dashspec-extension`
(`dotnet new dashspec-extension`), a host-extension plugin that references `DashSpec.Abstractions`
by project reference. It is not packed as `DashSpec.Sdk.Templates`, and the four template names of
the table do not exist.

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

Now: S0 is in the repository. S1–S3 have not started — the contract is not published
(`host/release/boundary` defers NuGet publishing until the first external plugin author), the
repository has no CI workflow, and the transform/type interfaces, the template packages and
`DashSpec.Sdk.Testing` are absent.

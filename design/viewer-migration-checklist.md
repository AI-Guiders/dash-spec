---
type: Note
title: "viewer migration checklist (Host -> Surface.Blazor)"
status: "working document"
language: en-US
tags: [dashspec, note, viewer, migration, surface-blazor]
related:
  - host/surface-blazor/separation-and-contract-testing
  - host/surface-blazor/as-plugins-bff
---
# viewer migration checklist (Host -> Surface.Blazor)

## Current state (`develop` after B3.6)

- `DashSpec.Surface.Blazor` — **viewer surface** (dashboard `.razor`, `Commands/*`, session/presentation/rendering, `MainLayout` + interactive pages).
- **Host shell** — `App.razor`, `Routes.razor`, `Admin.razor`; `AddDashSpecHostAsync` / `UseDashSpecHost`; product bootstrap, adapters, endpoints.
- **UI RCL** — `DashSpec.Presentation` (filter chrome); viewer UI root is Surface, not Host.
- **Viewer plugins** — `DashSpec.Viewer`; Host loaders + product builtins only.
- **Product** — bootstrap, DB, git/catalog, connectors, EF — `DashSpec.Host` (no Presentation ref).

Goal **B3 canon**: viewer surface testable and packaged without treating Host as the UI root.

## Blocker discovered (2026-10-07)

A naive `git mv` of Components + Commands + Presentation into Surface breaks **`Surface → must not → Host`** because viewer code directly references:

- `DashSpec.Host.Plugins` / `Builtins`
- `DashSpec.Host.Services.Dev`, `Diagnostics`, `Settings`, `Git`
- `DashSpecHostContext`, `DashSpecParseOptionsProvider`

**Order matters:** extract plugin/catalog **ports** before moving `.razor` trees.

## Checklist (all required for B3 «без partial»)

| Step | Deliverable | Proof |
|------|-------------|--------|
| **B3.1** | `ICardRenderer`, `IDashboardSession` in `DashSpec.Viz.Platform` (extend `IReportSession`); loader via `IReportSpecBootstrap` / `ReportBootstrapResult`; `CatalogBootstrap` / `CatalogSourceState` in `DashSpec.Core.Catalog`; `IHostPathResolver`, `IViewerRuntimeContext` in `DashSpec.Abstractions.Hosting` | **Done** (`develop`): Host aliases + `ViewerRuntimeContextAdapter`; build + Host.Tests + Arch + L3 |
| **B3.2** | `DashSpec.Viewer` + `DashSpec.Viewer.Plugins` (registries, bootstrap, builtins); `IViewerPluginHost` in `Abstractions.Viewer`; Host keeps loaders + product builtins (`Diagnostics`, `OnClickInteractionService`) | **Done** (`develop`): Arch `Viewer_must_not_reference_Host` + `Surface_Blazor_must_not_reference_Host`; Surface refs Viewer |
| **B3.3** | `DashSpec.Surface.Blazor` → `Sdk.Razor`; move `Components/`, `Commands/`, `Services/Presentation`, `Services/Rendering`, `DashboardSessionService` | **Done** (`develop`): Host keeps `App`/`Routes`/`Admin` |
| **B3.4** | Host `Program`: `AddDashSpecBlazorViewerShell` + `AddDashSpecBlazorViewerSession` + `AddDashSpecHostViewerPlatform` (adapters only) + deploy services | **Done**: `AddDashSpecHostAsync` + `UseDashSpecHost` |
| **B3.5** | Arch: `Host_must_not_reference_Presentation`; existing `Surface_Blazor_must_not_reference_Host` | **Done** (local): Host dropped `DashSpec.Presentation` ref; `FilterLargeListOptions` SSOT in Core |
| **B3.6** | Smoke: `DashSpec.Host.E2E` (Playwright `/` + demo soak) | **Done**: 5/5 E2E; `ViewerHostSmokeTests` + `JavaScriptSmokeTests` green |

## Non-goals

- Product specs (Forge soak only).
- `DashSpec.Surface.Bff` (`host/surface-blazor/as-plugins-bff`, phase S2).

## Definition of done (goal close)

All checklist rows **B3.1–B3.6** green; the B3 line in the header of `host/surface-blazor/separation-and-contract-testing` updated to **Implemented** (not partial).

## Observed at migration (2026-12)

- The B3.2 proof test `Viewer_must_not_reference_Host` is not found in `tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs`; `Surface_Blazor_must_not_reference_Host` and `Host_must_not_reference_Presentation` are there.
- `FilterLargeListOptions` exists in two projects: `src/DashSpec.Execution.Runtime/FilterLargeListOptions.cs` and `src/DashSpec.Presentation/Filters/FilterLargeListOptions.cs`.
- The B3.1 interfaces `ICardRenderer`, `IDashboardSession`, `IReportSpecBootstrap`, `ReportBootstrapResult`, `IHostPathResolver`, `IViewerRuntimeContext` are in the tree; `CatalogBootstrap` / `CatalogSourceState` are in `src/DashSpec.Execution.Core/Parsing` (no project file named `DashSpec.Core.Catalog` is in the tree).

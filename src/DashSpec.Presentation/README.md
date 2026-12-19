# DashSpec.Presentation

Shared Blazor Razor Class Library for **DashSpec.Host** (web viewer) and **DashSpec Studio** (Report Preview).

## Status

Phase **II3** scaffold ([host/surface-blazor/platform-surfaces-viewer-split](../../design/host/surface-blazor/platform-surfaces-viewer-split.md) — Package map, [compiler/modeling-execution/language-affinity](../../design/compiler/modeling-execution/language-affinity.md) — infrastructure before applications).

| Milestone | Scope |
|-----------|-------|
| **Now** | RCL shell + `RichTextView` (Creole-subset, [language/rich-text/creole-subset](../../design/language/rich-text/creole-subset.md)) |
| **Next** | Extract chart/card/filter components from Host |
| **Gate** | Studio v0 references this package — not `DashSpec.Host` |

## Consumers

- `DashSpec.Host` — consumption viewer shell (thin)
- `dash-spec-studio` — desktop authoring + Report Preview (Phase III1)

Session parity (same spec → same payload hash) is enforced via `IReportPreviewSession` in `DashSpec.Abstractions` and Execution.Runtime session extract — not WebView2 embed of Host URL.

See [DASHSPEC-II3-presentation-scaffold.md](../design/DASHSPEC-II3-presentation-scaffold.md).

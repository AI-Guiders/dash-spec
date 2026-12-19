# DASHSPEC-II3: Presentation package scaffold

| | |
|---|---|
| **Status** | Active |
| **Date** | 2026-09-14 |
| **Phase** | II3 ([compiler/modeling-execution/language-affinity](compiler/modeling-execution/language-affinity.md)) |
| **Relates to** | [host/surface-blazor/platform-surfaces-viewer-split](host/surface-blazor/platform-surfaces-viewer-split.md) · [STUDIO-WAVE-A-CDP-HANDOFF](https://github.com/AI-Guiders/dash-spec-studio/blob/main/design/STUDIO-WAVE-A-CDP-HANDOFF.md) Track B |

## Goal

Create `DashSpec.Presentation` as the shared UI home for Host + Studio before component extract. Studio must not reference `DashSpec.Host`.

## Shipped (this slice)

| Artifact | Role |
|----------|------|
| `src/DashSpec.Presentation/` | net10.0 Razor Class Library shell (`PresentationPlaceholder.razor`) |
| `DashSpec.slnx` | project wired |
| `IReportPreviewSession` | Abstractions port stub for Report Preview + parity fingerprint |
| Package README | consumer map + ADR pointers |
| `RichTextView.razor` | Creole-subset inline markup ([language/rich-text/creole-subset](language/rich-text/creole-subset.md)); extracted from Host |
| `DashSpec.Host` → `DashSpec.Presentation` | `ProjectReference`; card titles + heatmap/matrix axis/legend labels use shared component |

## Deferred (follow-up slices)

| Item | Why deferred |
|------|--------------|
| `IReportSession` full port | `IDashboardSession` still Host-local; move with Execution.Runtime session extract (II1) |
| Chart/card/filter extract | Requires Host slimming + Studio v0 wiring (Phase III) |
| Studio project reference | Track A (gdlc/deck) merges before Presentation refs |
| WebView2 → Host URL | Explicit anti-pattern per host/surface-blazor/platform-surfaces-viewer-split |

## Dependency rule

```text
DashSpec.Presentation  →  DashSpec.Abstractions, DashSpec.Execution.Runtime (CreoleSubset)
DashSpec.Host            →  DashSpec.Presentation
dash-spec-studio         →  DashSpec.Presentation + Execution.* (Phase III1)
```

Presentation does **not** reference Host.

## Acceptance gate (Phase III1)

- Studio Report Preview renders via shared Presentation + Execution session
- Session parity test: same `.dashspec` → same `GetPayloadFingerprintAsync()` in Host and Studio

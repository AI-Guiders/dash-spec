---
type: ADR
schema_version: 2
title: "Host UI copy — SSOT and build-time freeze"
description: >-
  User-facing copy of the Host shell lives once — an English key in `DashboardLocalizer`,
  translations in the `HostStrings` resources — and a source guard plus a per-file Cyrillic
  baseline turn inline copy into a build failure.
status: accepted
implementation: >-
  Implemented. `DashboardLocalizer` wraps `IStringLocalizer<HostStrings>` (`T(key)`,
  `T(key, args…)`); `HostStrings.resx` and `HostStrings.ru.resx` are in
  `src/DashSpec.Surface.Blazor/Resources`. The guard `ARCH-0077-CYRILLIC-INLINE`
  (architecture/host-source-guards.json; scope `src/DashSpec.Surface.Blazor/Components`,
  `src/DashSpec.Host/Components`, `plugins/DashSpec.Plugin.Admin/Components`) is run by
  `HostSourceGuardTests`; the baseline `architecture/host-ui-cyrillic-baseline.json` (8 files) is
  checked by `HostUiCopyBaselineTests` (three conditions, plus an entry whose file has no Cyrillic
  left). At bootstrap `RequestCultureProviders` is cleared and
  `CultureInfo.DefaultThreadCurrentUICulture` is set
  (`src/DashSpec.Host/Configuration/DashSpecHostApplicationBuilderExtensions.cs`). Plugins that
  ship copy carry their own resources: `ExportStrings` (Export), `FilterStrings` (Filter.Builtins),
  `VizStrings` (Viz.Builtins), `EChartsVizStrings` (ECharts), `RadzenVizStrings` (Radzen);
  `IVizCardToolbarLocalizer` is gone. Outside this decision: the repository rule file
  `.cursor/rules/host-ui-copy-governance.mdc` still names `DashboardLocalizer.cs` (`_en` + `_ruMap`)
  as the place to add strings, while strings are added to the `HostStrings` resources.
language: en-US
tags: [dashspec, adr, host]

dod:
  domain: host
  object: host
  decision: ui-copy-ssot

boundaries:
  why: >-
    User-facing strings were duplicated as inline Cyrillic in Blazor (`Components/Dashboard`,
    `Components/Pages`) while `DashboardLocalizer` already held ru/en maps keyed by English
    phrases. Agents and PRs often "fix" UX by editing razor literals — shortening, rewording, or
    mixing languages without review.
  when: >-
    Applies to user-facing copy in the Razor components of the Host shell and to the UI copy a
    plugin carries with it. Plugin metadata (`DisplayName`, action descriptions such as
    `"Export card data as CSV"`) is not localized: it stays English by convention in all plugins,
    and visible captions (e.g. `Export CSV`) come from the plugin's own resources (`ExportStrings`).
    Not a goal: banning English
    literals in razor — English keys in `T("...")` are fine. Long-form docs (e.g. `Help.razor`)
    are legacy debt tracked in the baseline until migrated to markdown + localizer or resource
    files.
  where:
    include:
      - src/DashSpec.Surface.Blazor/Services/Localization/DashboardLocalizer.cs
      - src/DashSpec.Surface.Blazor/Resources/HostStrings.resx
      - src/DashSpec.Surface.Blazor/Resources/HostStrings.ru.resx
      - src/DashSpec.Host/Configuration/DashSpecHostApplicationBuilderExtensions.cs
      - architecture/host-source-guards.json
      - architecture/host-ui-cyrillic-baseline.json
      - tests/DashSpec.Architecture.Tests/HostUiCopyBaselineTests.cs
      - tests/DashSpec.Architecture.Tests/HostSourceGuardTests.cs
    exclude: []

decision:
  what: >-
    The shell chrome copy has one source of truth. The key is the English phrase — a stable API,
    e.g. `Localizer.T("Apply")`; translations live in `Resources/HostStrings.resx` (neutral =
    English) and `Resources/HostStrings.ru.resx`, with the `HostStrings` marker type full name as
    the resource base name. No new user-facing literals in `Components/Dashboard`,
    `Components/Pages`, `Components/Layout`; titles and labels from the loaded document stay in
    spec data, not hardcoded in chrome. Two build-time checks freeze it: a source guard forbids
    Cyrillic in scoped `.razor` files unless the file is on the allowlist (legacy files only), and
    a per-file baseline of lines containing Cyrillic fails the build when a file with Cyrillic is
    not in the baseline, when its count increases, or when its count decreases without a baseline
    update in the same PR. A plugin carries its own copy in `<plugin>/Resources/<Plugin>Strings.resx`
    plus `<Plugin>Strings.ru.resx` (English neutral, Russian a literary translation authored in
    the plugin); plugin copy never sits in `HostStrings`, and there is no host-side indirection.
    The host language (`[presentation].language`) is authoritative: `RequestCultureProviders` is
    cleared so a browser `Accept-Language` cannot override it. Copy is not paraphrased,
    abbreviated or "improved" in code without the operator; a wording change updates localizer
    and baseline in one PR.
  trade_off: ""

alternatives: []

invariants:
  - id: ui-copy.no-inline-cyrillic
    rule: >-
      No new user-facing literals in `Components/Dashboard`, `Components/Pages`,
      `Components/Layout`: Cyrillic in the scoped `.razor` files is forbidden unless the file is
      on the allowlist (legacy files only).
    enforcement: static-analysis
  - id: ui-copy.baseline-only-shrinks
    rule: >-
      The build fails if a file has Cyrillic but is not in the baseline, if its count increases,
      or if its count decreases without a baseline update in the same PR.
    enforcement: test
  - id: ui-copy.english-key-stable-api
    rule: >-
      The key is the English phrase (a stable API); translations live in the `HostStrings`
      resources.
    enforcement: manual
  - id: ui-copy.spec-labels-not-hardcoded
    rule: >-
      Titles and labels from the loaded document stay in spec data, not hardcoded in chrome.
    enforcement: manual
  - id: ui-copy.plugin-copy-in-plugin-resources
    rule: >-
      A plugin carries its own UI copy in its `<Plugin>Strings` resources; plugin copy never sits
      in `HostStrings`, and there is no host-side indirection for it.
    enforcement: manual
  - id: ui-copy.host-language-authoritative
    rule: >-
      The host language is authoritative: `RequestCultureProviders` is cleared so browser
      `Accept-Language` cannot override it.
    enforcement: manual
  - id: ui-copy.operator-approves-wording
    rule: >-
      UI copy is not paraphrased, abbreviated or "improved" in code without the operator; a
      wording change updates localizer and baseline in one PR. Allowlist and baseline entries
      shrink over time; growing the baseline is a deliberate, reviewed act.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: quality/architecture-tests/build-guards
    kind: complements
  - target: presentation/localization/report-culture-defaults
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Localization/DashboardLocalizer.cs
        member: DashboardLocalizer.T
      role: enforces
      invariants: [ui-copy.english-key-stable-api]
    - anchor:
        family: code
        file: src/DashSpec.Host/Configuration/DashSpecHostApplicationBuilderExtensions.cs
        member: DashSpecHostApplicationBuilderExtensions
      role: enforces
      invariants: [ui-copy.host-language-authoritative]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/HostSourceGuardTests.cs
        member: HostSourceGuardTests
      role: enforces
      invariants: [ui-copy.no-inline-cyrillic]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/HostUiCopyBaselineTests.cs
        member: HostUiCopyBaselineTests
      role: enforces
      invariants:
        - ui-copy.baseline-only-shrinks
        - ui-copy.no-inline-cyrillic
---

## SSOT for shell chrome copy

| Layer | Rule |
|-------|------|
| **Keys** | English phrase (stable API), e.g. `Localizer.T("Apply")` |
| **Translations** | `Resources/HostStrings.resx` (neutral = English) + `Resources/HostStrings.ru.resx` — resource base name = `HostStrings` marker type full name |
| **Razor** | No new user-facing literals in `Components/Dashboard`, `Components/Pages`, `Components/Layout` |
| **Spec-driven labels** | Titles/labels from the loaded document stay in spec data, not hardcoded in chrome |

## Enforcement (CI / `dotnet test`)

1. **Source guard** `ARCH-0077-CYRILLIC-INLINE` in `architecture/host-source-guards.json`.
   Cyrillic in scoped `.razor` files is forbidden **unless** the file is on the scope allowlist
   (legacy files only). **New** components cannot add inline Cyrillic at all. Scope today:
   `src/DashSpec.Surface.Blazor/Components`, `src/DashSpec.Host/Components`,
   `plugins/DashSpec.Plugin.Admin/Components` (run by `HostSourceGuardTests`).
2. **Baseline** `architecture/host-ui-cyrillic-baseline.json`. Per-file count of lines containing
   Cyrillic. Build fails if:
   - a file has Cyrillic but is **not** in the baseline (new inline copy);
   - count **increases** (changed copy without approval);
   - count **decreases** but baseline was not updated in the same PR (forces explicit migration
     commits).

Shrinking the baseline is the intended path when moving strings into `DashboardLocalizer`.

## Agent / operator process

- **Do not** paraphrase, abbreviate, or "improve" UI copy in code without the operator.
- **Do** add the English key + both locales to `HostStrings.resx` / `HostStrings.ru.resx`, then
  wire `Localizer.T(...)` in razor.
- To change wording or add inline text: **stop and ask the operator**; only after agreement,
  update localizer and baseline in one PR.

Cursor rule: `.cursor/rules/host-ui-copy-governance.mdc` (this repo).

## Plugins are vertical slices

A plugin carries everything it needs, including its UI copy.

| | |
|---|---|
| **Resources** | `<plugin>/Resources/<Plugin>Strings.resx` (neutral = English) + `<Plugin>Strings.ru.resx`; marker type name = resource base name |
| **Wiring** | Plugin Razor libraries add `<FrameworkReference Include="Microsoft.AspNetCore.App" />` and inject `IStringLocalizer<PluginStrings>` (host `AddLocalization` supplies the factory) |
| **Neutral locale** | English; Russian is a literary translation authored in the plugin, not machine-translated |
| **Host contract** | No host-side `IVizCardToolbarLocalizer`-style indirection: plugin copy never sits in `HostStrings` |

## Localization mechanics (Blazor Server)

- `DashboardLocalizer` wraps `IStringLocalizer<HostStrings>`; `T(key)` is the stable API,
  `T(key, args…)` formats resx placeholders (`{0}`…).
- Culture: `AddLocalization` + `RequestLocalizationOptions` (supported ru-RU / en-US / en-GB) +
  `UseRequestLocalization`. Blazor Server circuits render on pool threads, so host bootstrap also
  sets `CultureInfo.DefaultThreadCurrentUICulture`.
- Host language (`[presentation].language`,
  [presentation/localization/report-culture-defaults](../../presentation/localization/report-culture-defaults.md))
  is authoritative: `RequestCultureProviders` is cleared so a browser `Accept-Language` cannot
  override it.
- Plugins resolve their own resources (`IStringLocalizer<PluginStrings>`); the host-side
  `IVizCardToolbarLocalizer` indirection was removed.

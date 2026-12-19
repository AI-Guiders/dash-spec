---
type: ADR
schema_version: 2
title: "CCL locale typed value input (DashSpec adapter)"
description: >-
  DashSpec Host adapts the platform command-completion decision: culture comes from the request instead of a
  hardcoded ru-RU, date constructors take a typed locale value stream, and the wire SSOT stays
  `DateFilterPresets` at execute time.
status: accepted
implementation: >-
  Implemented in the commands plugin and the Blazor surface. `DashboardCultureAmbient` takes the culture
  from the request (`IRequestCultureFeature`) and falls back to `CultureInfo.CurrentCulture`.
  `DashboardSlashConstructorHost.CreateCompletionOptions` hands the registry, the segment provider, the
  culture ambient, the anchor date and the locale prefix-arm profile (`LocaleDatePrefixArmProfile` over
  `CommandPlaneCultureAdapter`) to the platform completion. `DateConstructorSegmentProvider` takes only
  month names from the ambient culture; week, month-week and quarter labels are Russian literals. Tab (or
  Ctrl+Space) accepts a completion (`DashboardFilterCommandKeys.IsAcceptCompletion`). `ReadyWire` is a
  property of the platform guidance; the palette and the command bar commit it on Enter
  (`DashboardCommandPalette.razor`, `DashboardFilterCommandBar.razor`). `SlashCompletionOptions`,
  `ReadyWire`, `ValueConstructorRegistry`, `ValueConstructorNavigator` and `ArgConstructorSession` come
  from the NuGet packages `AIGuiders.Platform.Execution.CommandPlane.*` 0.32.4 referenced by the plugin;
  they are not declared in this repository. At execute time `DateFilterPresets.TryResolve` also accepts
  a locale-typed day or range next to the wire tokens. No test of the culture ambient, the segment
  provider or the constructor host exists under `tests/`. The source decision has no context section;
  the boundary fields restate what its decision says.
language: en-US
tags: [dashspec, adr, presentation]

dod:
  domain: presentation
  object: commands
  decision: ccl-locale-typed-value-input

boundaries:
  why: >-
    The source decision records no context section. The motivation stated inside the decision: culture must
    come from the request (`IDashboardCultureAmbient` — request culture, not hardcoded ru-RU), and the month
    labels of date constructors must follow the ambient culture.
  when: >-
    Applies to the DashSpec Host adapter of the platform decision (typed value input in the dashboard command
    line). Not covered: the execute-time wire format — wire SSOT remains `DateFilterPresets` at execute time.
  where:
    include:
      - plugins/DashSpec.Plugin.Commands/Commands/Constructors/DashboardSlashConstructorHost.cs
      - plugins/DashSpec.Plugin.Commands/Commands/CommandPlaneCultureAdapter.cs
      - plugins/DashSpec.Plugin.Commands/Commands/Constructors/DateConstructorSegmentProvider.cs
      - plugins/DashSpec.Plugin.Commands/Commands/DateFilterPresets.cs
      - plugins/DashSpec.Plugin.Commands/Components/DashboardCommandPalette.razor
      - plugins/DashSpec.Plugin.Commands/Components/DashboardFilterCommandBar.razor
      - src/DashSpec.Surface.Blazor/Commands/DashboardCultureAmbient.cs
    exclude: []

decision:
  what: >-
    DashSpec Host adapts GUIDERS-ADR-0037: `IDashboardCultureAmbient` — request culture, not hardcoded
    ru-RU. `DashboardSlashConstructorHost` wires `SlashCompletionOptions` (registry + segment provider +
    culture). CCL: Tab completes path; locale date stream after path; constructor session survives arg-tail
    typing. `DateConstructorSegmentProvider` uses ambient culture for month labels. `ReadyWire` from
    platform guidance commits on Enter without wire memorization. Wire SSOT remains `DateFilterPresets` at
    execute time.
  trade_off: ""

alternatives: []

invariants:
  - id: ccl-locale.request-culture-not-hardcoded
    rule: >-
      `IDashboardCultureAmbient` supplies the request culture; ru-RU is not hardcoded.
    enforcement: manual
  - id: ccl-locale.month-labels-follow-ambient-culture
    rule: >-
      `DateConstructorSegmentProvider` uses the ambient culture for month labels.
    enforcement: manual
  - id: ccl-locale.constructor-session-survives-arg-tail-typing
    rule: >-
      Tab completes the path, a locale date stream follows the path, and the constructor session survives
      arg-tail typing.
    enforcement: manual
  - id: ccl-locale.ready-wire-commits-on-enter
    rule: >-
      `ReadyWire` from platform guidance commits on Enter without wire memorization.
    enforcement: manual
  - id: ccl-locale.wire-ssot-date-filter-presets
    rule: >-
      Wire SSOT remains `DateFilterPresets` at execute time.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related: []

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Commands/DashboardCultureAmbient.cs
        member: IDashboardCultureAmbient
      role: enforces
      invariants: [ccl-locale.request-culture-not-hardcoded]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/Constructors/DashboardSlashConstructorHost.cs
        member: DashboardSlashConstructorHost.CreateCompletionOptions
      role: enforces
      invariants: [ccl-locale.constructor-session-survives-arg-tail-typing]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/Constructors/DateConstructorSegmentProvider.cs
        member: DateConstructorSegmentProvider
      role: enforces
      invariants: [ccl-locale.month-labels-follow-ambient-culture]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Components/DashboardCommandPalette.razor
        member: ReadyWire
      role: enforces
      invariants: [ccl-locale.ready-wire-commits-on-enter]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/DateFilterPresets.cs
        member: DateFilterPresets
      role: enforces
      invariants: [ccl-locale.wire-ssot-date-filter-presets]
---

## Source decision

The adapted decision is GUIDERS-ADR-0037 of the platform command-completion library; it lives outside this
repository and is named here only to show what the DashSpec adapter follows.

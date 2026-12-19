---
type: ADR
schema_version: 2
title: "Report culture as locale SSOT"
description: >-
  The report block sets `defaults.culture` to a specific BCL culture name; labels, named
  format presets and the display calendar week resolve from that culture, so the product is
  not tied to a single locale's display rules.
status: accepted
implementation: >-
  Verified at migration. Present: DashSpecCultures.Parse and StartOfCalendarWeek,
  LabelFormat.ResolveReportCulture and SetReportDefaults, FormatCulturePresets.ResolveCulture,
  NormalizeStoredLanguage in the Host settings service; tests DashSpecCulturesTests (specific
  names accepted, empty rejected, calendar week from the culture's first day). Not verified:
  the one-row settings patch that upgrades stored `ru` / `en`, the shipped
  `language = "ru-RU"` setting, and a test for the rejection of a neutral name such as `ru`.
language: en-US
tags: [dashspec, adr, presentation, localization, culture]

dod:
  domain: presentation
  object: localization
  decision: report-culture-defaults

boundaries:
  why: >-
    Date/time labels, number grouping, calendar week alignment and filter slash parsing must
    not assume a single product locale (e.g. Russian `dd.MM`). BCL `CultureInfo` already
    encodes short/long date and time patterns, first day of week, and number formats.
  when: >-
    Applies to the presentation locale of a report: labels, named format presets and the
    display calendar. Out of scope: per-user culture override in the session toolbar (future);
    ICU-style weekend/holiday sets beyond BCL and the work calendar
    (`compiler/resolution/report-time-basis-and-work-calendar`); replacing the wire/storage
    parsers (`DateValueCodec`) — the data plane may add `parse_date` in dashflow separately.
  where:
    include:
      - src/DashSpec.Execution.Runtime/DashSpecCultures.cs
      - src/DashSpec.Execution.Runtime/LabelFormat.cs
      - src/DashSpec.Execution.Runtime/FormatCulturePresets.cs
      - src/DashSpec.Host/Services/Settings/HostSettingsService.cs
      - tests/DashSpec.Core.Tests/DashSpecCulturesTests.cs
    exclude: []

decision:
  what: >-
    The report block may set `defaults.culture` to a specific BCL culture name (`ru-RU`,
    `en-US`, `en-GB`, …). Neutral shorthand (`ru`, `en`) is rejected (`DashSpecCultures.Parse`).
    Host bootstrap `[presentation].language` and `@host` `configuration.language` use the same
    rule; the shipped settings set `ru-RU` explicitly. Legacy stored values `ru` and `en` are
    upgraded to `ru-RU` / `en-US` on host bootstrap (`NormalizeStoredLanguage` + one-row
    settings patch). Precedence of the presentation locale: 1 `defaults.culture` on the loaded
    dashboard document; 2 Host UI culture (`[presentation].language` / request localization);
    3 `CultureInfo.CurrentCulture` only when neither report nor host culture is available (e.g.
    unit tests without ambient culture). Runtime entry points: `LabelFormat.ResolveReportCulture()`
    / `FormatCulturePresets.ResolveCulture`. Named format presets `date.short`, `date.full`,
    `time.short`, `datetime.short`, `date.iso`, `datetime.iso` resolve patterns from the
    effective culture (not hardcoded Russian templates); `system` uses the host UI culture for
    general (`G` / `d`) formatting. `date_format` / `time_format` / `datetime_format` remain
    escape hatches for ISO wire formats or explicit corporate patterns; authors who only set
    `culture` should omit them. Gantt weekly ticks and similar UI align to
    `culture.DateTimeFormat.FirstDayOfWeek` (`DashSpecCultures.StartOfCalendarWeek`) — a display
    calendar, not `work_days`.
  trade_off: ""

alternatives: []

invariants:
  - id: report-culture.specific-culture-name
    rule: >-
      `defaults.culture` and the Host language settings accept a specific BCL culture name
      (`ru-RU`, `en-US`, `en-GB`, …).
    enforcement: test
  - id: report-culture.neutral-shorthand-rejected
    rule: >-
      Neutral shorthand (`ru`, `en`) is rejected by `DashSpecCultures.Parse`.
    enforcement: manual
  - id: report-culture.precedence-report-then-host-then-ambient
    rule: >-
      Presentation locale precedence: `defaults.culture`, then Host UI culture, then
      `CultureInfo.CurrentCulture` only when neither is available.
    enforcement: manual
  - id: report-culture.presets-resolve-from-culture
    rule: >-
      Named format presets resolve their patterns from the effective culture; `date_format` /
      `time_format` / `datetime_format` are escape hatches, not required.
    enforcement: manual
  - id: report-culture.calendar-week-from-culture
    rule: >-
      Display calendar week aligns to `culture.DateTimeFormat.FirstDayOfWeek`, separate from
      `work_days` of the work calendar.
    enforcement: test
  - id: report-culture.stored-language-normalized
    rule: >-
      Stored `ru` / `en` language values are upgraded to `ru-RU` / `en-US` on host bootstrap.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: compiler/resolution/report-time-basis-and-work-calendar
    kind: complements
  - target: host/host/presentation-layering
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DashSpecCultures.cs
        member: DashSpecCultures.Parse
      role: enforces
      invariants:
        - report-culture.specific-culture-name
        - report-culture.neutral-shorthand-rejected
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DashSpecCultures.cs
        member: DashSpecCultures.StartOfCalendarWeek
      role: enforces
      invariants: [report-culture.calendar-week-from-culture]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/LabelFormat.cs
        member: LabelFormat.ResolveReportCulture
      role: enforces
      invariants: [report-culture.precedence-report-then-host-then-ambient]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/LabelFormat.cs
        member: LabelFormat.SetReportDefaults
      role: subject
      invariants: [report-culture.precedence-report-then-host-then-ambient]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/FormatCulturePresets.cs
        member: FormatCulturePresets.ResolveCulture
      role: enforces
      invariants: [report-culture.presets-resolve-from-culture]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/Settings/HostSettingsService.cs
        member: NormalizeStoredLanguage
      role: enforces
      invariants: [report-culture.stored-language-normalized]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DashSpecCulturesTests.cs
        member: Parse_accepts_specific_culture_names
      role: enforces
      invariants: [report-culture.specific-culture-name]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DashSpecCulturesTests.cs
        member: StartOfCalendarWeek_uses_culture_first_day
      role: enforces
      invariants: [report-culture.calendar-week-from-culture]
---

## Syntax

```text
defaults {
  culture = "en-GB"
}
```

Tests that assert locale-sensitive output set `defaults.culture` or
`LabelFormat.SetReportDefaults`.

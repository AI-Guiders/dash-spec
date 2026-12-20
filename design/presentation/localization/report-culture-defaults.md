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
  State as of today. Present: `DashSpecCultures.Parse`, `DashSpecCultures.NormalizeStoredLanguage`
  and `DashSpecCultures.StartOfCalendarWeek` (`src/DashSpec.Execution.Runtime/DashSpecCultures.cs`),
  `LabelFormat.ResolveReportCulture`, `LabelFormat.SetReportDefaults`,
  `FormatCulturePresets.ResolveCulture`. The stored `[presentation] language` row is normalized on
  read, and the legacy `ru` / `en` row is rewritten in place on host bootstrap
  (`src/DashSpec.Host/Services/Settings/HostSettingsOverlayService.cs`,
  `MigrateLegacyPresentationLanguage`, `UpdatedBy = "culture-migration"`). The shipped host module
  sets `language = "ru-RU"` (`samples/demo/demo.ds`); `DashSpecCultures.BootstrapDefaultName` is
  `ru-RU`; `src/DashSpec.Host/appsettings.json` has no `language` key. Tests
  (`tests/DashSpec.Core.Tests`): `DashSpecCulturesTests` — `Parse_accepts_specific_culture_names`,
  `Parse_accepts_normalized_shorthand`, `Parse_rejects_empty`,
  `NormalizeStoredLanguage_upgrades_legacy_shorthand`, `StartOfCalendarWeek_uses_culture_first_day`;
  `FormatCulturePresetsTests` — `ResolveCulture_prefers_report_over_ui`,
  `Date_short_preset_follows_culture`, `Report_culture_overrides_host_ui_for_presets`;
  `DashboardParseTests.Parse_report_format_defaults_block_sets_format_defaults` reads `culture`
  from a `defaults` block. No test for: rejection of a region-less name other than `ru` / `en`
  (e.g. `de`), the third precedence level (ambient `CultureInfo.CurrentCulture`), and the
  settings-row rewrite. Changed by the code — the paragraph below "Syntax".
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
      - src/DashSpec.Host/Services/Settings/HostSettingsOverlayService.cs
      - tests/DashSpec.Core.Tests/DashSpecCulturesTests.cs
      - tests/DashSpec.Core.Tests/FormatCulturePresetsTests.cs
    exclude: []

decision:
  what: >-
    The report block may set `defaults.culture` to a specific BCL culture name (`ru-RU`,
    `en-US`, `en-GB`, …). The shorthand `ru` / `en` is upgraded to `ru-RU` / `en-US` inside
    `DashSpecCultures.Parse`; an empty name or any other name without a region is rejected.
    Host bootstrap `[presentation].language` (TOML) and the `language` property of the host
    module (`module host`) use the same rule; the shipped host module sets `ru-RU` explicitly.
    Stored values `ru` and `en` are upgraded to `ru-RU` / `en-US` on host bootstrap
    (`NormalizeStoredLanguage` + the one-row settings rewrite). Precedence of the presentation
    locale: 1 `defaults.culture` on the loaded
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
  - id: report-culture.shorthand-upgraded-to-specific
    rule: >-
      The shorthand `ru` / `en` is upgraded to `ru-RU` / `en-US` by `DashSpecCultures.Parse`;
      an empty name or another name without a region is rejected.
    enforcement: test
  - id: report-culture.precedence-report-then-host-then-ambient
    rule: >-
      Presentation locale precedence: `defaults.culture`, then Host UI culture, then
      `CultureInfo.CurrentCulture` only when neither is available.
    enforcement: manual
  - id: report-culture.presets-resolve-from-culture
    rule: >-
      Named format presets resolve their patterns from the effective culture; `date_format` /
      `time_format` / `datetime_format` are escape hatches, not required.
    enforcement: test
  - id: report-culture.calendar-week-from-culture
    rule: >-
      Display calendar week aligns to `culture.DateTimeFormat.FirstDayOfWeek`, separate from
      `work_days` of the work calendar.
    enforcement: manual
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
        - report-culture.shorthand-upgraded-to-specific
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DashSpecCulturesTests.cs
        member: Parse_accepts_normalized_shorthand
      role: enforces
      invariants: [report-culture.shorthand-upgraded-to-specific]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DashSpecCulturesTests.cs
        member: Parse_rejects_empty
      role: enforces
      invariants: [report-culture.shorthand-upgraded-to-specific]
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
        file: src/DashSpec.Execution.Runtime/DashSpecCultures.cs
        member: DashSpecCultures.NormalizeStoredLanguage
      role: enforces
      invariants: [report-culture.stored-language-normalized]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/Settings/HostSettingsOverlayService.cs
        member: MigrateLegacyPresentationLanguage
      role: enforces
      invariants: [report-culture.stored-language-normalized]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DashSpecCulturesTests.cs
        member: NormalizeStoredLanguage_upgrades_legacy_shorthand
      role: enforces
      invariants: [report-culture.stored-language-normalized]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FormatCulturePresetsTests.cs
        member: ResolveCulture_prefers_report_over_ui
      role: enforces
      invariants: [report-culture.precedence-report-then-host-then-ambient]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FormatCulturePresetsTests.cs
        member: Date_short_preset_follows_culture
      role: enforces
      invariants: [report-culture.presets-resolve-from-culture]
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
report
  title = "T"
  defaults
    culture = "en-GB"
  end defaults
end report
```

The block form is the current one: `culture` is read from a `defaults` block inside the report
(test `Parse_report_format_defaults_block_sets_format_defaults`,
`tests/DashSpec.Core.Tests/DashboardParseTests.cs`); the keyword pair `default` / `end default`
is accepted as well.

**Changed by the code (no separate decision).** Was: neutral shorthand (`ru`, `en`) is rejected by
`DashSpecCultures.Parse`. Now: `DashSpecCultures.Parse` first calls
`DashSpecCultures.NormalizeStoredLanguage` (`src/DashSpec.Execution.Runtime/DashSpecCultures.cs`),
which turns `ru` → `ru-RU` and `en` → `en-US`; an empty name or another name without a region
still throws (`Parse_accepts_normalized_shorthand`, `Parse_rejects_empty`).

Tests that assert locale-sensitive output set `culture` in a `defaults` block or call
`LabelFormat.SetReportDefaults`.

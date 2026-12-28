---
type: ADR
schema_version: 2
title: "Report time basis (calendar vs working) and work calendar v1"
description: >-
  A report chooses its time semantics with `time_basis`: calendar time (default) or working
  hours inside a simple organization work calendar; in v1 the working mode only clips rows in
  SQL (`time_apply = clip`).
status: accepted
implementation: >-
  Implemented for TSQL only: `WorkWindowSql.TryBuildWorkClipPredicate`, called from
  `QueryCompiler.Compile` and `QueryCompiler.TryCompileCardFieldDomainQuery`, returns no predicate
  for any other dialect — and also none when `work_time_column` or the work calendar is missing.
  `time_apply` values `measure` and `both` are parsed and stored (`ReportTimePolicyParser.ParseApply`);
  no SQL measure path exists. The work calendar is read from the spec `configuration`
  (`ReportTimePolicyParser`), from the optional Host TOML section `[report_time]`
  (`ReportTimeTomlSection`) and from the `report_time` section of the Host settings
  (`HostSettingsSections.SectionReportTime`). Defaults used by the predicate builder: `work_start`
  `09:00`, `work_end` `18:00`, `work_days` `mon,tue,wed,thu,fri`; `time_basis` accepts `working`
  and the alias `work` (`ReportTimePolicyParser.ParseBasis`). Tests: `QueryCompilerTests`
  (`Compile_working_time_basis_appends_work_window_predicate`,
  `Parse_configuration_reads_time_basis_and_work_column`,
  `Parse_section_configuration_accepts_work_time_column`) and the F# test
  `ModelBehaviorTests` (`working time clips only when the apply mode and time column require it`).
  The host overlay and the non-TSQL no-op have no dedicated tests.
language: en-US
tags: [dashspec, adr, resolution]

dod:
  domain: compiler
  object: resolution
  decision: report-time-basis-and-work-calendar

boundaries:
  why: >-
    License-usage and operations dashboards often need the same period grain (day / week / month
    / year) but different semantics: wall-clock calendar time versus working hours inside a
    simple organization calendar. Consumers (for example demo dashspecs) declare defaults; the
    host may override organization-wide settings.
  when: >-
    Applies to report queries whose effective `time_basis` is `working`. Out of scope in v1:
    holidays, transfers, per-user calendars, a session toolbar override (future `К|Р`), any
    session override in the precedence, the SQL measure path, and dialects other than TSQL (no-op
    until implemented).
  where:
    include:
      - src/DashSpec.Execution.Compilation/WorkWindowSql.cs
      - src/DashSpec.Execution.Compilation/ReportTimePolicyResolver.cs
      - src/DashSpec.Execution.Compilation/ReportTimePolicyParser.cs
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - src/DashSpec.Modeling.Parse/Document/ReportPolicyTypes.fs
      - src/DashSpec.Modeling.Parse/Document/ReportTimePolicyParser.fs
      - src/DashSpec.Host/Configuration/ReportTimeTomlSection.cs
      - tests/DashSpec.Core.Tests/QueryCompilerTests.cs
    exclude: []

decision:
  what: >-
    `time_basis`: `calendar` (default) — existing behaviour, date filters apply to the bound
    datetime/date columns only; `working` — queries additionally clip rows to configured work
    windows (v1: clip only in SQL; `measure` for utilization denominators is reserved).
    `time_apply` (v1): `clip` — append work-window predicates in `QueryCompiler` (implemented);
    `measure` / `both` — parsed and stored, SQL measure path deferred. The work calendar is
    declared inline in the spec `configuration` and/or in the host `report_time` settings (WitDB
    section). Precedence: host `report_time` settings (and optional TOML `[report_time]`) overlay
    the spec `configuration`; the spec `configuration` provides dashboard defaults; session
    override — not in v1. SQL (TSQL): when the effective basis is `working` and `time_apply` is
    `clip` or `both`, `QueryCompiler` ANDs a predicate on `work_time_column` using
    `AT TIME ZONE 'UTC' AT TIME ZONE '<windows id>'`, a weekday mask and the local time range;
    other dialects: no-op until implemented. The feature lives in dash-spec; consumer repos only
    set `configuration` / host settings. Month/year aggregates still use calendar period
    boundaries from the date filters; working mode filters events inside those boundaries.
  trade_off: >-
    Working mode filters events inside calendar period boundaries: month and year aggregates keep
    calendar boundaries, and working-time proration is not available (`measure` is reserved for
    it). Authors must set `work_time_column` when enabling `time_basis = working`, and the
    predicate exists only for TSQL.

alternatives: []

invariants:
  - id: report-time.calendar-default
    rule: >-
      `calendar` is the default `time_basis`; date filters apply to the bound datetime/date
      columns only.
    enforcement: manual
  - id: report-time.working-clips-in-sql
    rule: >-
      With the effective basis `working` and `time_apply` `clip` or `both`, `QueryCompiler` ANDs a
      work-window predicate on `work_time_column` (`AT TIME ZONE 'UTC' AT TIME ZONE '<windows id>'`,
      weekday mask, local time range).
    enforcement: test
  - id: report-time.measure-deferred
    rule: >-
      `measure` / `both` are parsed and stored; the SQL measure path is not part of v1.
    enforcement: manual
  - id: report-time.host-overlays-spec
    rule: >-
      Host `report_time` settings (and optional TOML `[report_time]`) overlay the spec
      `configuration`; the spec `configuration` provides dashboard defaults; there is no session
      override in v1.
    enforcement: manual
  - id: report-time.non-tsql-noop
    rule: >-
      Dialects other than TSQL get no work-window predicate until implemented.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related: []

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/WorkWindowSql.cs
        member: WorkWindowSql.TryBuildWorkClipPredicate
      role: enforces
      invariants:
        - report-time.working-clips-in-sql
        - report-time.non-tsql-noop
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/QueryCompiler.cs
        member: QueryCompiler.Compile
      role: enforces
      invariants: [report-time.working-clips-in-sql]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/ReportTimePolicyResolver.cs
        member: ReportTimePolicyResolver.ResolveEffective
      role: enforces
      invariants: [report-time.host-overlays-spec]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/ReportTimePolicyParser.cs
        member: ParseApply
      role: enforces
      invariants: [report-time.measure-deferred]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportTimePolicyParser.fs
      role: subject
      invariants: [report-time.host-overlays-spec]
    - anchor:
        family: code
        file: src/DashSpec.Host/Configuration/ReportTimeTomlSection.cs
      role: subject
      invariants: [report-time.host-overlays-spec]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/QueryCompilerTests.cs
        member: Compile_working_time_basis_appends_work_window_predicate
      role: enforces
      invariants: [report-time.working-clips-in-sql]
---

## Work calendar v1 (keys)

Inline in the spec `configuration` and/or in the host `report_time` settings (WitDB section):

| Key | Meaning |
|-----|---------|
| `work_timezone` | IANA or Windows TZ id for the local work window |
| `work_start` / `work_end` | `HH:mm` local inclusive start, exclusive end (defaults `09:00` / `18:00`) |
| `work_days` | `mon,tue,wed,thu,fri` (ISO weekday names; this list is the default) |
| `work_time_column` | SQL column/expression (UTC `datetime2`) evaluated for work clipping |

## `time_basis` and `time_apply`

- `time_basis`: `calendar` (default) — existing behaviour; `working` — queries additionally
  **clip** rows to the configured work windows.
- `time_apply` (v1): `clip` — append work-window predicates in `QueryCompiler`;
  `measure` / `both` — parsed and stored, SQL measure path deferred.

## Precedence

1. Host `report_time` settings (and optional TOML `[report_time]`) overlay spec `configuration`.
2. Spec `configuration` provides dashboard defaults.
3. Session override — not in v1.

---
type: ADR
schema_version: 2
title: "Date filter grain constructors"
description: >-
  Week, month, quarter and month-week grains of the date filter are wire grammar tokens and
  virtual picker sub-modes backed by value constructors, replacing static enum presets in CCL.
status: accepted
implementation: >-
  Implemented in the commands plugin (`DateFilterPresets`, `DateConstructorCatalog`,
  `DateConstructorSegmentProvider`, `DashboardCommandCatalogBuilder`); the command catalog tail
  line matches the text. The tests named in the original (month-week bounds, constructor emit →
  execute) were not found in the repository: the plugin has no test project.
language: en-US
tags: [dashspec, adr, commands]

dod:
  domain: presentation
  object: commands
  decision: date-filter-grain-constructors

boundaries:
  why: >-
    The day-level range constructor (presentation/commands/date-filter-value-constructor) covers
    only `date_range`, while users filter by week, month and quarter grains — common in license
    analytics. Static presets overlap with guided constructors: grain constructors + free text
    replace enum presets in CCL. Nested grains are also needed (“2-я неделя месяца” vs “26-я неделя
    года (ISO)”); these are virtual picker sub-modes — separate `ArgConstructorBinding` rows that
    enter a shorter constructor tree, not flat enum presets.
  when: >-
    Applies to the wire grammar of the date filter (`DateFilterPresets`) and to the CCL argument
    entry for date filters. Month-week rule (v1): week 1 = days 1–7, week 2 = 8–14, …, last week
    truncated to month end. Not in v1 (same binding pattern, product only): decade of a month
    (`YYYY-MM-Dn`), half-month / half-year, rolling “last N days” as an instant row.
  where:
    include:
      - plugins/DashSpec.Plugin.Commands/Commands/DateFilterPresets.cs
      - plugins/DashSpec.Plugin.Commands/Commands/Constructors/**
      - plugins/DashSpec.Plugin.Commands/Commands/DashboardCommandCatalogBuilder.cs
      - plugins/DashSpec.Plugin.Commands/Commands/DashboardCommandCatalogExpander.cs
      - plugins/DashSpec.Plugin.Commands/Commands/DashboardFilterCommandAcceptance.cs
      - src/DashSpec.Execution.Runtime/DateValueCodec.cs
    exclude: []

decision:
  what: >-
    Wire grammar: `today` → single day; `YYYY-Www` → ISO week Mon..Sun (`ISOWeek`), week of year;
    `Www` → ISO week in the current year; `YYYY-MM-Mn` → n-th 7-day block of the month from day 1
    (n = 1..5); `YYYY-MM` → full calendar month; `YYYY-Qn` / `Qn` → calendar quarter; `from..to` →
    explicit day range. `last-week` / `last-month` remain for script compatibility only. In CCL
    every grain is a virtual picker sub-mode: its own `ArgConstructorBinding` row (`date_today`,
    `date_week`, `date_month_week`, `date_month`, `date_quarter`, `date_range`) that enters a
    dedicated composite/leaf catalog id — leaf ids `week_grain`, `month_week_grain`, `month_grain`,
    `quarter_grain`, `date` with the segments listed below; the platform itself is unchanged.
  trade_off: >-
    Enum presets leave CCL: grains are reached through constructors and free text, and
    `last-week` / `last-month` survive only for script compatibility.

alternatives: []

invariants:
  - id: date-grain.wire-grammar
    rule: >-
      The date filter resolves `today`, `YYYY-Www` (ISO week of year), `Www` (ISO week of the current
      year), `YYYY-MM-Mn` (n-th 7-day block of the month), `YYYY-MM`, `YYYY-Qn` / `Qn` and
      `from..to`.
    enforcement: manual
  - id: date-grain.month-week-is-seven-day-block
    rule: >-
      Month week is a 7-day block from day 1: week 1 = days 1–7, week 2 = 8–14, …, last week
      truncated to month end.
    enforcement: manual
  - id: date-grain.grains-are-constructor-rows
    rule: >-
      Each grain is a separate `ArgConstructorBinding` row (virtual picker sub-mode) entering its
      own constructor tree; grains are not flat enum presets.
    enforcement: manual
  - id: date-grain.month-week-segment-after-year-and-month
    rule: >-
      The `month_week` segment is offered after year and month are picked.
    enforcement: manual
  - id: date-grain.legacy-presets-compat-only
    rule: >-
      `last-week` / `last-month` remain for script compatibility only.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/commands/filter-command-palette
    kind: complements
  - target: presentation/commands/date-filter-value-constructor
    kind: extends

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/DateFilterPresets.cs
        member: DateFilterPresets.TryResolve
      role: enforces
      invariants:
        - date-grain.wire-grammar
        - date-grain.month-week-is-seven-day-block
        - date-grain.legacy-presets-compat-only
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/Constructors/DateConstructorCatalog.cs
        member: DateConstructorCatalog.MonthWeekGrainLeafId
      role: enforces
      invariants: [date-grain.grains-are-constructor-rows]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/DashboardCommandCatalogExpander.cs
        member: DashboardCommandCatalogExpander
      role: enforces
      invariants: [date-grain.grains-are-constructor-rows]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/Constructors/DateConstructorSegmentProvider.cs
        member: DateConstructorSegmentProvider.GetSegmentSuggestions
      role: enforces
      invariants: [date-grain.month-week-segment-after-year-and-month]
---

## Wire grammar (`DateFilterPresets`)

| Token | Resolves to |
|-------|-------------|
| `today` | single day |
| `YYYY-Www` | ISO week Mon..Sun (`ISOWeek`) — **week of year** |
| `Www` | ISO week in **current year** |
| `YYYY-MM-Mn` | **n-th 7-day block of month** from day 1 (`n`=1..5) |
| `YYYY-MM` | full calendar month |
| `YYYY-Qn` / `Qn` | calendar quarter |
| `from..to` | explicit day range |

Month-week rule (v1): week 1 = days 1–7, week 2 = 8–14, … last week truncated to month end.

`last-week` / `last-month` remain for script compat only.

## CCL arg entry — virtual picker sub-modes (constructors)

```text
argTail = picker+constructor:+date_today+date_week+date_month_week+date_month+date_quarter+date_range
```

| Virtual row | id | Sub-mode | Wire example |
|-------------|-----|----------|--------------|
| **Сегодня** | `date_today` | instant | `today` |
| **Неделя года…** | `date_week` | год → ISO-неделя | `2026-W26` |
| **Неделя месяца…** | `date_month_week` | год → месяц → n-я неделя | `2026-08-M2` |
| **Месяц…** | `date_month` | год → месяц | `2026-07` |
| **Квартал…** | `date_quarter` | год → Q1..Q4 | `2026-Q1` |
| **Период…** | `date_range` | day tree from..to | `2026-08-01..2026-09-15` |

**Pattern:** each row = `ArgConstructorBinding` (virtual picker entry) → dedicated composite/leaf
catalog id. Platform unchanged ([slash value constructors, §6](https://github.com/AI-Guiders/guiders-platform/blob/main/docs/adr/GUIDERS-ADR-0035-slash-value-constructors.md)).

## Leaf defs

| Leaf | Segments | Wire |
|------|----------|------|
| `week_grain` | year, week | `{year}-W{week}` |
| `month_week_grain` | year, month, month_week | `{year}-{month}-M{month_week}` |
| `month_grain` | year, month | `{year}-{month}` |
| `quarter_grain` | year, quarter | `{year}-{quarter}` |
| `date` | year, month, day | `{year}-{month}-{day}` |

## Future virtual sub-modes (not v1)

Same binding pattern — product-only:

- декада месяца (`YYYY-MM-Dn`)
- половина месяца / полугодие
- rolling “последние N дней” as instant row

---
type: ADR
schema_version: 2
title: "Date filter value constructor (CCL)"
description: >-
  Date filters get a guided value constructor in the command line: a composite arg tail offers
  presets and a `date_range` constructor whose wire output passes the existing preset parser
  unchanged.
status: accepted
implementation: >-
  Implemented in `plugins/DashSpec.Plugin.Commands`. The descriptor with the tail
  `picker+constructor:+date_today+date_week+date_month_week+date_month+date_quarter+date_range`
  and its `ArgConstructorBinding` rows is built by `DashboardCommandCatalogExpander.DateFilter`. The
  catalog nodes are registered in `DateConstructorCatalog.Register`: leaf `date`; leaves
  `week_grain`, `month_week_grain`, `month_grain`, `quarter_grain` and composites `date_week`,
  `date_month_week`, `date_month`, `date_quarter` (added by
  `presentation/commands/date-filter-grain-constructors`); composite `date_range`. `date_today` is
  an instant entry without a definition. The navigator and the session are platform types
  (`ValueConstructorNavigator`, `ArgConstructorSession`) created in `DashboardSlashConstructorHost`;
  no DashSpec `DateConstructorNavigator` or `DateRangeValueConstructor` exists. The display format
  is the `DisplayPattern` of each leaf in the catalog (`{day}.{month}.{year}` for `date`). Not
  implemented: `date_single` (optional), `date_year` (v1.1), and the `date_preset` enum with the
  preset rows `last-week` / `last-month` in CCL — they left CCL with the grain decision and stay
  resolvable only in `DateFilterPresets.TryResolve`. The commands plugin has no test project: no
  test in `tests/` covers the constructor, so every invariant is manual. Waves: the tail and the CCL
  integration are done (`DashboardFilterCommandAcceptance`); the test wave (W2a) is not; of W3 only
  `date_month` exists. By the text the work depends on the platform's first wave (constructor types +
  session): DashSpec implements the constructors after that lift, with an optional local spike
  beforehand.
language: en-US
tags: [dashspec, adr, commands]

dod:
  domain: presentation
  object: commands
  decision: date-filter-value-constructor

boundaries:
  why: >-
    The filter command palette defines the date command wire grammar and the Host preset table
    (`DateFilterPresets`). CCL date filters use `picker:enum:date_preset` — only `today`,
    `last-week`, `last-month` appear in the dropdown. Users must remember wire formats
    (`YYYY-MM`, `2026-08-01..2026-08-31`) to set arbitrary ranges from the command line. Toolbar
    date widgets already provide calendar UX; CCL should offer guided assembly, not format
    documentation in hints. The guiders-platform defines platform value constructors; DashSpec is
    the first product adapter.
  when: >-
    Applies to date filter descriptors on the toolbar command line: v1 ships `date` + `date_range`
    constructors on all toolbar date filters. Not in v1: a calendar popover widget in CCL
    (the constructor stays list-driven steps); changing toolbar date widget behaviour; a new date
    grammar in `.dashspec`; MCP/agent driving constructor steps (agents emit wire tokens); a
    display-format override via the spec chrome block.
  where:
    include:
      - plugins/DashSpec.Plugin.Commands/Commands/**
      - plugins/DashSpec.Plugin.Commands/Components/DashboardCommandPalette.razor
      - plugins/DashSpec.Plugin.Commands/Components/DashboardFilterCommandBar.razor
    exclude: []

decision:
  what: >-
    Composite arg tail on date filter descriptors: `argTail = picker+constructor:…` replaces
    `picker:enum:date_preset`. Since `presentation/commands/date-filter-grain-constructors` the tail
    is `picker+constructor:+date_today+date_week+date_month_week+date_month+date_quarter+date_range`:
    `today` is an instant entry with an immediate wire token, the grain rows and `date_range` (period →
    `YYYY-MM-DD..YYYY-MM-DD`) are constructor rows in the same suggestion table
    (`presentation/commands/filter-command-palette`); the preset rows `last-week` / `last-month` are
    no longer offered in CCL. Display vs wire (Russian locale default): the user sees
    `31.08.2026 .. 15.09.2026` (display format `dd.MM.yyyy` — the `DisplayPattern` of the `date` leaf
    in `DateConstructorCatalog`), the wire is `yyyy-MM-dd..yyyy-MM-dd` — matching existing
    `DateFilterPresets.TryResolve`
    and `DateDefaultRange`. The constructor MUST NOT add a second parser: the emitted wire MUST
    pass `SelectDateFilterCommand` unchanged. The constructor hierarchy is a tree of reusable
    constructors, not flat steps: `date` is a leaf (segments year → month → day, wire
    `yyyy-MM-dd`), `date_range` a composite (slots `from`→`date`, `to`→`date`, wire `{from}..{to}`),
    `date_single` = root slot `[date]` only. Grain-aware variants (v1.1) derive truncated leaves
    from `date` without duplicating the range tree (`date_month` → `YYYY-MM`, `date_year` →
    `YYYY`). CCL UX rules: the arg entry shows presets + «Период…» (Range) + the free-text path;
    an accepted preset is runnable immediately (Enter executes); an accepted Range enters the tree
    at `from` → the `date` leaf, the breadcrumb reflects depth (`select › filter › Дата ›
    31.08.2026 .. 15.09.`); Escape cancels the constructor and returns to the picker phase;
    backspace at a step boundary is a platform step back (W2), v1 may reset the constructor; the
    command session is host scoped with the constructor draft isolated from the page tree, and
    highlight targets follow the filter id during construction — no card re-render.
  trade_off: ""

alternatives:
  - id: dash-spec-only-constructor-peel
    option: A DashSpec-only constructor peel that bypasses the platform value constructors.
    why: >-
      DashSpec is the first adapter of the platform constructors; the constructor tree and session
      come from the platform, and the work waits for its first wave (types + session).
  - id: teach-wire-format-in-arg-hint
    option: Teaching `YYYY-MM-DD` in `ArgHint` instead of a constructor row.
    why: >-
      CCL should offer guided assembly, not format documentation in hints.
  - id: reparse-display-buffer-in-command
    option: Re-parsing the display buffer in `SelectDateFilterCommand`.
    why: >-
      The command stays wire only: the constructor must not add a second parser, and the emitted
      wire must pass the command unchanged.

invariants:
  - id: date-constructor.composite-arg-tail
    rule: >-
      Date filter descriptors carry a composite arg tail (`picker+constructor:…`); `date_today` keeps
      its immediate wire token and constructor rows appear in the same suggestion table — the grain
      rows were added by `presentation/commands/date-filter-grain-constructors`.
    enforcement: manual
  - id: date-constructor.wire-matches-presets
    rule: >-
      The constructor emits wire `yyyy-MM-dd..yyyy-MM-dd` that passes `DateFilterPresets.TryResolve`
      and `SelectDateFilterCommand` unchanged.
    enforcement: manual
  - id: date-constructor.no-second-parser
    rule: >-
      The constructor adds no second parser; the display buffer is never re-parsed in
      `SelectDateFilterCommand`.
    enforcement: manual
  - id: date-constructor.tree-of-reusable-constructors
    rule: >-
      Constructors form a tree of reusable nodes — the `date` leaf and the `date_range` composite
      that reuses it — not flat steps; grain leaves derive from `date` without duplicating the
      range tree.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/commands/filter-command-palette
    kind: complements
  - target: presentation/commands/date-filter-grain-constructors
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/Constructors/DateConstructorCatalog.cs
        member: DateConstructorCatalog.Register
      role: enforces
      invariants:
        - date-constructor.tree-of-reusable-constructors
        - date-constructor.composite-arg-tail
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/Constructors/DateConstructorSegmentProvider.cs
        member: DateConstructorSegmentProvider.GetSegmentSuggestions
      role: subject
      invariants: [date-constructor.tree-of-reusable-constructors]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/Constructors/DashboardSlashConstructorHost.cs
        member: DashboardSlashConstructorHost
      role: subject
      invariants: [date-constructor.tree-of-reusable-constructors]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/DashboardCommandCatalogBuilder.cs
        member: DashboardCommandCatalogBuilder.Build
      role: enforces
      invariants: [date-constructor.composite-arg-tail]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/DashboardCommandCatalogExpander.cs
        member: DashboardCommandCatalogExpander.DateFilter
      role: enforces
      invariants: [date-constructor.composite-arg-tail]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/DashboardCommandSession.cs
        member: DashboardCommandSession
      role: subject
      invariants: [date-constructor.no-second-parser]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/DateFilterPresets.cs
        member: DateFilterPresets.TryResolve
      role: enforces
      invariants: [date-constructor.wire-matches-presets]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/SelectDateFilterCommand.cs
        member: SelectDateFilterCommand
      role: enforces
      invariants:
        - date-constructor.no-second-parser
        - date-constructor.wire-matches-presets
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Components/DashboardCommandPalette.razor
        member: DashboardCommandPalette
      role: subject
      invariants: [date-constructor.composite-arg-tail]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Components/DashboardFilterCommandBar.razor
        member: DashboardFilterCommandBar
      role: subject
      invariants: [date-constructor.composite-arg-tail]
---

## Composite arg tail on date filter descriptors

Replace:

```text
argTail = picker:enum:date_preset
```

with:

```text
argTail = picker+constructor:date_preset+date_range
```

| Entry | Kind | Effect |
|-------|------|--------|
| `today`, `last-week`, `last-month` | preset | immediate wire token (unchanged) |
| `date_single` (optional) | constructor | single day → `YYYY-MM-DD` |
| `date_range` | constructor | period → `YYYY-MM-DD..YYYY-MM-DD` |

Virtual constructor rows appear in the same suggestion table as presets
(`presentation/commands/filter-command-palette`).

Now: `presentation/commands/date-filter-grain-constructors` replaced this tail with
`picker+constructor:+date_today+date_week+date_month_week+date_month+date_quarter+date_range`;
`date_preset`, `date_single` and the preset rows `last-week` / `last-month` are not in the catalog
(`DashboardCommandCatalogExpander.DateFilter`).

## Display vs wire (Russian locale default)

| Phase | User sees | Wire (ArgTail) |
|-------|-----------|----------------|
| Range start | `31.08.2026` | `2026-08-31` |
| Separator | ` .. ` | `..` |
| Range end | `15.09.2026` | `2026-09-15` |
| **Ready** | breadcrumb | `2026-08-31..2026-09-15` |

Display format: **`dd.MM.yyyy`** (Host chrome default; overridable later via spec chrome block —
non-goal v1). Wire format: **`yyyy-MM-dd..yyyy-MM-dd`** — matches existing `DateFilterPresets.TryResolve`
and `DateDefaultRange`.

Now: the display format is the `DisplayPattern` of the `date` leaf in `DateConstructorCatalog.Register`
(`plugins/DashSpec.Plugin.Commands/Commands/Constructors/DateConstructorCatalog.cs`); the grain
leaves carry their own display patterns.

## Constructor hierarchy (not flat steps)

A tree of reusable constructors, per the platform's value constructors
([guiders-platform, slash value constructors](https://github.com/AI-Guiders/guiders-platform/blob/main/docs/adr/GUIDERS-ADR-0035-slash-value-constructors.md)):

```text
Arg entry
├── Free text                        ← always available
├── today / last-week / …            ← presets
└── Range                            ← root composite
    ├── Date (from)                  ← child composite → leaf `date`
    │   ├── Year
    │   ├── Month
    │   └── Day
    ├── ..                           ← separator (auto)
    └── Date (to)                    ← same `date` leaf reused
        ├── Year
        ├── Month
        └── Day
```

DashSpec registers two catalog nodes:

| Id | Shape | Role |
|----|-------|------|
| `date` | leaf | segments: year → month → day; wire `yyyy-MM-dd` |
| `date_range` | composite | slots: `from`→`date`, `to`→`date`; wire `{from}..{to}` |

`date_single` (optional) = root slot `[date]` only — same leaf, no range wrapper.

### Grain-aware variants (v1.1)

Truncated **leaf** defs derived from `date` — the range tree is not duplicated:

| Grain | Leaf id | Segments | Wire |
|-------|---------|----------|------|
| `month` | `date_month` | year → month | `YYYY-MM` |
| `year` | `date_year` | year | `YYYY` |

v1 ships `date` + `date_range` on all toolbar date filters.

## Implementation map (as designed)

| Component | Role |
|-----------|------|
| `DateConstructorCatalog` | bundled `date` leaf + `date_range` composite defs |
| `DateConstructorNavigator` | DashSpec calendar rules (valid days, year window) — optional custom navigator |
| `DashboardCommandCatalogBuilder` | composite arg tail + constructor descriptor block |
| `DateFilterPresets` | **unchanged** — SSOT wire parse at Execute |
| `SelectDateFilterCommand` | **unchanged** |
| `DashboardFilterSlashCompletion` | delegate constructor phase to platform session when active |
| `DashboardCommandSession` | host scoped session; constructor draft isolated from page tree |

## Quarry wave

| Wave | Scope |
|------|-------|
| **W1** | Platform value constructors, wave W1 (guiders-platform) |
| **W2** | `DateRangeValueConstructor` + catalog composite tail + CCL integration |
| **W2a** | Tests: step emit → `TryExecute` → `FilterState` |
| **W3** | Grain-aware `date_month` / `date_year` constructors |

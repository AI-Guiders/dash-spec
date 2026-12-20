---
type: ADR
schema_version: 2
title: "Structured tabular sources: file, inline column and static carriers"
description: >-
  Proposed extension: a tabular carrier parallel to the SQL view / file — a CSV or JSON file, an
  inline column of the parent row, or static inline data — decoded by a connector and handed to
  the same table build path as SQL rows.
status: draft
implementation: >-
  Proposed, not accepted; nothing of it is in the tree: `datasource file`, `format json|csv`,
  `ITabularSource`, an inline column of the parent row and static inline data are absent from
  `src/`, `plugins/`, `connectors/`, `tests/` and `samples/`. The parser and lint for
  `datasource file` + `format` that the source decision plans after the cell drill pilot do not
  exist. SQL carriers are parsed and resolved in the files listed under `boundaries.where`;
  `DataSourceParser` has no callers under `src/` and `plugins/`.
language: en-US
tags: [dashspec, adr, language, data-source]

dod:
  domain: language
  object: data-source
  decision: structured-sources

boundaries:
  why: >-
    Authors asked whether drill/detail could be fed from prepared structured data (JSON, CSV) so
    the Host only decodes and hands rows to a diagram — same as SQL, without a second presentation
    path.
  when: >-
    Applies to feeding a diagram from prepared structured data. Non-goals (v1): arbitrary nested
    JSON → multiple diagrams without schema; Host interpreting demo-specific `host:user` text
    formats.
  where:
    include:
      - src/DashSpec.Modeling.Parse/DataSource/DataSourceParser.fs
      - src/DashSpec.Execution.Core/Parsing/SqlDataSourceResolver.cs
    exclude: []

decision:
  what: >-
    A tabular carrier parallel to the SQL view / file
    (`language/data-source/sql-datasource-carriers`): a CSV or JSON file
    (`datasource file "…" format json|csv`), an inline column of the parent row (a JSON array
    parsed into rows for the child card, selection-scoped), and static inline data for rare demos
    and tests.
  trade_off: ""

alternatives: []

invariants:
  - id: structured-sources.same-table-path
    rule: >-
      The Host decodes the carrier, validates column names and passes rows to the same
      `BuildTable` / viz path; there is no CSV/JSON-specific UI in Host — only connector and
      Execution.
    enforcement: manual
  - id: structured-sources.columns-match-table-bindings
    rule: >-
      Column names of a carrier must match `table` diagram bindings.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/card/cell-drill-tabular-payload
    kind: complements
  - target: language/data-source/sql-datasource-carriers
    kind: extends

code_correspondence:
  anchors: []
---

## Carriers (sketch)

| Carrier | Authoring (sketch) | Host / connector |
|---------|-------------------|------------------|
| **sql view / query** | today | connector SQL → rows |
| **file csv / json** | `datasource file "drill/peaks.json" format json` | read + schema map → rows |
| **inline column** | parent row column `drill_json` | parse JSON array → rows for child card (selection-scoped) |
| **static inline** | rare demos / tests | embedded in spec or resource |

JSON shape (illustrative, not final grammar):

```json
[
  { "host_name": "WS-001", "user_sam": "user01" }
]
```

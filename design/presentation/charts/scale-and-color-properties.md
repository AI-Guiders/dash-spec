---
type: ADR
schema_version: 2
title: "Diagram scale and color properties"
description: >-
  Presentations and diagram blocks accept `y_max`, `color_mode = single`, `default` and `colors`,
  so the scale and colors of a chart are declared in the spec.
status: accepted
implementation: >-
  Verified at migration. Present: `y_max`, `color_mode`, `valueAxisMax`; the parts the decision
  assigns to "Core" now live in DashSpec.Execution.Runtime. No test was found for the
  presentation scale properties.
language: en-US
tags: [dashspec, adr, presentation, charts]

dod:
  domain: presentation
  object: charts
  decision: scale-and-color-properties

boundaries:
  why: >-
    Stakeholder UX exposed a DSL gap: utilization chart scale/colors wrong.
  when: >-
    Applies to the authoring surface of diagram presentation.
  where:
    include:
      - src/DashSpec.Execution.Runtime/ChartChromeProperties.cs
      - src/DashSpec.Execution.Runtime/ChartColorResolver.cs
      - src/DashSpec.Execution.Runtime/ChartPresentation.cs
    exclude: []

decision:
  what: >-
    Presentation: `.dashpresentation` / diagram get `y_max`, `color_mode = single`, `default`,
    `colors`.
  trade_off: ""

alternatives: []

invariants:
  - id: presentation.scale-and-color-properties
    rule: >-
      `.dashpresentation` and the diagram block accept `y_max`, `color_mode = single`,
      `default` and `colors`.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related: []

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartChromeProperties.cs
        member: y_max
      role: enforces
      invariants: [presentation.scale-and-color-properties]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartColorResolver.cs
        member: color_mode
      role: subject
      invariants: [presentation.scale-and-color-properties]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartPresentation.cs
        member: valueAxisMax
      role: subject
      invariants: [presentation.scale-and-color-properties]
---

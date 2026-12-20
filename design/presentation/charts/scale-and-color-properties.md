---
type: ADR
schema_version: 2
title: "Diagram scale and color properties"
description: >-
  Presentations and diagram blocks accept `y_max`, `color_mode = single`, `default` and `colors`,
  so the scale and colors of a chart are declared in the spec.
status: accepted
implementation: >-
  Verified against the code. `y_max` (alias `value_axis_max`) is read into
  `ChartPresentation.ValueAxisMax` by `ChartPresentation.FromProperties` (a percent scale defaults
  to 100) and doubles as the percent cap (`ChartChromeProperties.TryGetPercentCap`); `color_mode`,
  `default` and `colors` are read by `ChartColorResolver.ResolveScheme` (`color_mode = single` —
  one fill for every series and label). The properties are merged from the diagram block, a
  presentation preset and the inline `presentation` block (`ChartChromeProperties.Merge`); a
  presentation preset is now a `module presentation <id>` unit, not a `.dashpresentation` file.
  Tests: `ResolveChartPresentation_merges_nested_presentation_y_max_for_utilization_bar`,
  `CategoryChartPayloadBuilder_marks_bars_over_percent_cap_red` (presentation `y_max`,
  `color_mode`, `default`), `Parse_diagram_chrome_use_registers_module_presentation_presets`
  (SpecModulesTests). Not found: a test for an inline `colors` list on the presentation block.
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
      - tests/DashSpec.Core.Tests/ChartRuntimeTests.cs
      - tests/DashSpec.Core.Tests/SpecModulesTests.cs
    exclude: []

decision:
  what: >-
    The diagram block, a presentation preset (`module presentation <id>`) and the card
    `presentation` block get `y_max` (alias `value_axis_max`), `color_mode = single`, `default`,
    `colors`.
  trade_off: ""

alternatives: []

invariants:
  - id: presentation.scale-and-color-properties
    rule: >-
      The diagram block and the presentation (preset or inline) accept `y_max`, `color_mode = single`,
      `default` and `colors`.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/category-chart/bar-reference-markers
    kind: complements
  - target: presentation/card/chart-chrome-merge
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartChromeProperties.cs
        member: ChartChromeProperties.TryGetPercentCap
      role: enforces
      invariants: [presentation.scale-and-color-properties]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartColorResolver.cs
        member: ChartColorResolver.ResolveScheme
      role: enforces
      invariants: [presentation.scale-and-color-properties]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartPresentation.cs
        member: ChartPresentation.FromProperties
      role: enforces
      invariants: [presentation.scale-and-color-properties]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ChartRuntimeTests.cs
        member: ResolveChartPresentation_merges_nested_presentation_y_max_for_utilization_bar
      role: enforces
      invariants: [presentation.scale-and-color-properties]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ChartRuntimeTests.cs
        member: CategoryChartPayloadBuilder_marks_bars_over_percent_cap_red
      role: enforces
      invariants: [presentation.scale-and-color-properties]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SpecModulesTests.cs
        member: Parse_diagram_chrome_use_registers_module_presentation_presets
      role: enforces
      invariants: [presentation.scale-and-color-properties]
---

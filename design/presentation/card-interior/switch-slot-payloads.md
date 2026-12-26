---
type: ADR
schema_version: 2
title: "Switch slot — one diagram slot with several payloads"
description: >-
  A diagram slot can be a switch: one placement in the interior board, several payloads, and the
  active one is picked by what was clicked — addressed as `slot.payload` in click and flow targets.
status: accepted
implementation: >-
  Implemented and checked against the code. Parsing: `CardParser.parsePayloadBlock` →
  `CardDiagramSlotBuilder.addPayload` (a classic slot mixed with payload lines raises); the head
  payload feeds `Diagram` in `CardDiagramSlotBuilder.build`. Dotted click targets are validated in
  `CardParser` (slot declared, payload declared on it; a bare slot name on a switch slot raises
  `rule.ScopeMismatch.drill_switch_slot`); dotted flow targets — `CardInteriorFlowResolver` →
  `CardDiagramSlotBuilder.applyPayloadFlowInput`; `CardDrillSlotTargets.Resolve` folds the sources
  per slot. Runtime: `HeatmapCellFilterResolver.BuildOverlay` sets `TargetPayload`;
  `CardRenderService.RenderSecondarySlotsAsync` picks the active payload and renders the awaiting
  result without a query (`AwaitingSource` is `"switch"` when several sources fill the slot —
  `CardVizHost`); a switch slot is wired when every payload has a flow input
  (`ReportScopeDataFlowApplicator.validateCards`). Tests: `switch slot parses payloads with dotted
  click and flow targets` (SourcedClickParseTests),
  `CardDrillSlotTargets_switch_slot_collects_sources_from_dotted_targets` (CardClickBehaviourTests).
  Not covered by tests: the classic / payload mix error, the bare-slot-name error, the awaiting
  branch, the wiring check. Report-scope `data flow` keeps slot-level targets
  (`CardDataFlowTargets.expectCardSlot`: the target "must be card.<cardId>.<slotRef>"); a payload
  suffix after the slot is cut off by `CardDataFlowTargets.tryCardSlot` — no loud error and no
  dedicated test for it.
language: en-US
tags: [dashspec, adr, card-interior]

dod:
  domain: presentation
  object: card-interior
  decision: switch-slot-payloads

boundaries:
  why: >-
    A heatmap card with two drill tables needed two interior slots (`drill`, `app_drill`) because the
    model allowed one diagram per slot. Side by side with the map, both cells sat empty most of the
    time, each with its own awaiting hint (live pain: the `peak_concurrent_proxy` heatmap card,
    2026-10-26). The tables are not two independent facts — they are one drill zone whose content
    depends on what was clicked: a cell → the at-peak table, an axis label → the users-by-app table.
  when: >-
    Applies to a diagram slot whose content depends on the click. A slot is either classic or a
    switch slot, never both. The operator's sketch keeps two cells visible at all times — the map
    never goes anywhere, the second cell is itself a switch between tables — so an in-cell
    replacement of the diagram is rejected. Not in this slice: editor intelligence (completion and
    go-to-definition) for `slot.payload`; dotted report-scope flow targets.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Card/CardDiagramSlotBuilder.fs
      - src/DashSpec.Modeling.Parse/Card/CardInteriorFlowResolver.fs
      - src/DashSpec.Modeling.Parse/Card/CardTypes.fs
      - src/DashSpec.Modeling.Parse/Card/CardParser.fs
      - src/DashSpec.Modeling.Parse/Document/ReportScopeDataFlowApplicator.fs
      - src/DashSpec.Modeling.Parse/Document/CardDataFlowTargets.fs
      - src/DashSpec.Execution.Runtime/CardCellDrillOverlay.cs
      - src/DashSpec.Execution.Runtime/CardDrillSlotTargets.cs
      - src/DashSpec.Execution.Runtime/CardInteriorLayoutCompactor.cs
      - src/DashSpec.Execution.Runtime/ClickBindingAnalyzer.cs
      - src/DashSpec.Execution.Runtime/HeatmapCellFilterResolver.cs
      - src/DashSpec.Surface.Blazor/Services/Rendering/CardRenderService.cs
      - tests/DashSpec.Modeling.Parse.Tests/SourcedClickParseTests.fs
      - tests/DashSpec.Core.Tests/CardClickBehaviourTests.cs
      - tests/DashSpec.Core.Tests/ClickGraphTests.cs
    exclude: []

decision:
  what: >-
    One slot, N payloads: `diagram ref <slot>` followed by `payload <name> <diagram>` lines; a slot
    is either classic (`diagram ref <slot> <name>`) or a switch slot (payload lines), never both —
    the mix raises. The head payload feeds the classic `Diagram` field, so kind resolution, the
    awaiting state and every consumer that does not know about payloads keep working; payload
    diagrams resolve to an imported diagram or a preset id only (no inline kind blocks); slot-level
    wiring stays slot-level — routes (`filter -> [port] slot`) land in `BoundFilters` for every
    payload. Addressing is `slot.payload`: click targets and module-flow links accept it; the slot
    part must be a declared slot and the payload part must be declared on it; a bare slot name on a
    switch slot is ambiguous and is a parse error (the author must pick a payload); report-scope
    flow (`card.<id>.<slot>`) keeps slot-level granularity in v1, and a dotted target there is to
    fail with the loud target error (`card.<cardId>.<slotRef>`,
    `CardDataFlowTargets.expectCardSlot`; the payload suffix is not rejected yet — see
    `implementation`). Runtime: the active payload rides
    the existing per-card click state (`CardCellDrillOverlay.TargetPayload`, beside `TargetSlot`) —
    session state, the plane stays immutable; last click wins, no per-payload chrome; a drill switch
    slot with no overlay or a stale payload name renders the awaiting hint without executing a
    query (the combined text when several sources fill one slot, `AwaitingSource = "switch"`); the
    coverage rule is unchanged — a switch slot is one slot with one placement, payloads never appear
    on the board; a switch slot is wired when every payload has a flow input or the slot carries a
    real `DataSource`.
  trade_off: ""

alternatives:
  - id: board-pipe-in-cell-swap
    option: "Board pipe `[ heatmap|drill ]` (in-cell swap of the diagram for the table)"
    why: >-
      Solved a different problem (space), replaced the map, and needed a back affordance the sketch
      did not have.
  - id: swap-into-on-slot
    option: "`swap into <slot>` on the slot"
    why: Same replacement semantics; conflated where it lives with what it is.
  - id: switch-modifier-in-click-rows
    option: "`switch` modifier inside `on click` rows"
    why: >-
      Repeats the target per row; mixes what to put with where it goes in one table.
  - id: two-slots-shared-cell
    option: Keep two slots and a shared board cell.
    why: >-
      Coverage and placer would need a new two-tokens-one-cell concept — a bigger grammar change
      than payloads.

invariants:
  - id: switch-slot.classic-or-switch
    rule: >-
      A slot is either classic or a switch slot (payload lines), never both; the mix raises.
    enforcement: manual
  - id: switch-slot.head-payload-feeds-diagram
    rule: >-
      The head payload feeds the classic `Diagram` field; payloads never appear on the interior
      board (one slot, one placement).
    enforcement: test
  - id: switch-slot.sources-fold-into-slot
    rule: >-
      Click targets and module-flow links accept `slot.payload`; `CardDrillSlotTargets` collects all
      sources per slot — dotted targets fold into their slot.
    enforcement: test
  - id: switch-slot.bare-slot-name-is-error
    rule: >-
      The slot part must be a declared slot and the payload part must be declared on it; a bare
      slot name on a switch slot is a parse error.
    enforcement: manual
  - id: switch-slot.active-payload-in-click-state
    rule: >-
      The active payload rides the per-card click state (`CardCellDrillOverlay.TargetPayload`); last
      click wins; the plane stays immutable.
    enforcement: manual
  - id: switch-slot.awaiting-without-query
    rule: >-
      A drill switch slot with no overlay or a stale payload name renders the awaiting hint without
      executing a query.
    enforcement: manual
  - id: switch-slot.wired-when-every-payload-fed
    rule: >-
      A switch slot is wired when every payload has a flow input or the slot carries a real
      `DataSource`.
    enforcement: manual
  - id: switch-slot.report-scope-stays-slot-level
    rule: >-
      Report-scope flow keeps slot-level granularity in v1; dotted targets there fail with a loud
      error.
    enforcement: manual
  - id: switch-slot.drill-into-another-card
    rule: >-
      A drill may name a slot of another card — `card.<card>.<slot>[.<payload>]`; the card must be
      on the dashboard and must declare the slot and the payload the way the clicked card would;
      the overlay and the interior-slot refresh go to that card.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/card/cell-drill-tabular-payload
    kind: complements
  - target: presentation/card-interior/multi-slot
    kind: extends
  - target: presentation/card-click/sourced-clicks
    kind: extends
  - target: presentation/layout/assembled-slot-plane
    kind: complements
  - target: data/dataflow/report-page-data-flow
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardDiagramSlotBuilder.fs
        member: CardDiagramSlotBuilder.addPayload
      role: enforces
      invariants: [switch-slot.classic-or-switch]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardDiagramSlotBuilder.fs
        member: CardDiagramSlotBuilder.build
      role: enforces
      invariants: [switch-slot.head-payload-feeds-diagram]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardInteriorFlowResolver.fs
        member: CardInteriorFlowResolver
      role: enforces
      invariants: [switch-slot.sources-fold-into-slot]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardDrillSlotTargets.cs
        member: CardDrillSlotTargets.Resolve
      role: enforces
      invariants: [switch-slot.sources-fold-into-slot]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardCellDrillOverlay.cs
        member: CardCellDrillOverlay.SetTargetPayload
      role: enforces
      invariants: [switch-slot.active-payload-in-click-state]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/HeatmapCellFilterResolver.cs
        member: HeatmapCellFilterResolver.BuildOverlay
      role: enforces
      invariants: [switch-slot.active-payload-in-click-state]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Rendering/CardRenderService.cs
        member: CardRenderService.RenderSecondarySlotsAsync
      role: enforces
      invariants:
        - switch-slot.active-payload-in-click-state
        - switch-slot.awaiting-without-query
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportScopeDataFlowApplicator.fs
        member: ReportScopeDataFlowApplicator.validateCards
      role: enforces
      invariants: [switch-slot.wired-when-every-payload-fed]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/CardDataFlowTargets.fs
        member: CardDataFlowTargets.expectCardSlot
      role: subject
      invariants: [switch-slot.report-scope-stays-slot-level]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardParser.fs
        member: CardParser.parse
      role: subject
      invariants: [switch-slot.bare-slot-name-is-error]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/SourcedClickParseTests.fs
        member: switch slot parses payloads with dotted click and flow targets
      role: enforces
      invariants:
        - switch-slot.head-payload-feeds-diagram
        - switch-slot.sources-fold-into-slot
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardClickBehaviourTests.cs
        member: CardDrillSlotTargets_switch_slot_collects_sources_from_dotted_targets
      role: enforces
      invariants: [switch-slot.sources-fold-into-slot]
---

## One slot, N payloads

```text
diagram ref drill
  payload peak_table  peak_concurrent_proxy_drill_table
  payload users_table peak_concurrent_app_users_table
```

## Addressing: `slot.payload`

```text
on click
  | source        | drill             | set                       |
  | cell          | drill.peak_table  | usage_date=x, app_name=y  |
  | category item | drill.users_table | app_name=y                |
end click

data flow
  at_peak_tz [rows] -> [rows] drill.peak_table
  users_by_app_tz [rows] -> [rows] drill.users_table
end data flow
```

## Pilot

The `peak_concurrent_proxy` card: `[ heatmap:3 drill:1 ]`, one switch slot, both tables in one cell;
verified live (awaiting → `Запуски: AVEVA E3D` → cell click → `AspenTech · 21.10`).

## Drill into another card

**Дополнено по коду.** Цель клика может называть слот другой карточки — `drill table
card.<card>.<slot>[.<payload>]` в `on <source> click`, и так же в `action flow` карточки
(`<slot> [click] -> [<payload>] card.<card>.<slot>`):

```text
action flow
  __diagram__ [click] -> [users] card.detail.detail
end action flow
```

У цели из другой карточки нет ячейки, из которой берутся значения, и клик по диаграмме целиком
координат не несёт (`ClickSurface.needsSet`), поэтому `set` для неё не обязателен; клик по элементу
(`click.<element>`) по-прежнему пишется как `on <element> click` со своим `set`. Цель проверяется по
всему отчёту в `ClickBindingAnalyzer.Validate`: карточка есть на дашборде, слот объявлен, payload
объявлен; голое имя слота с payload — ошибка. Слот этой же карточки проверяется там же, где и
раньше (`CardParser`). Оверлей и обновление слотов после клика уходят в карточку-цель
(`DashboardPageController.ApplyCardClickNavigationAsync`). Карточка знает, какие её слоты наполняют
клики других карточек (`CardDrillSlotTargets.Resolve(document, card)`), — до первого клика такой
слот показывает подсказку. На графе это event-ребро из слота нажатой карточки в слот цели, порт
приёмника — payload (`DocumentWiringGraphBuilder.lowerCardClicks`).

Тесты: `ClickGraphTests` — разбор `action flow` и `on diagram click`, необязательный `set`, ошибки
цели, поверхности цели, event-рёбра и `WiringGraph.validate`; `CardClickBehaviourTests` — список
целей слота. Тестами не покрыты: маршрут оверлея в контроллере и ветка отрисовки.

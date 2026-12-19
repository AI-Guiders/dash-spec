---
type: ADR
schema_version: 2
title: "Fullscreen detail payload (без Other)"
description: >-
  Fullscreen-режим показывает полный срез без агрегата Other: рядом с payload карточки строится
  detail-payload без transform, с отдельными DOM id и адаптивной высотой.
status: accepted
implementation: >-
  Механизм реализован и закрыт тестами: у `ChartCardPayload` и `MatrixCardPayload` есть расширение
  `Detail`, `CardRenderResult.ForView(detailView)` подменяет payload для detail-вида, DOM id
  получают суффикс `:detail`, высота detail-вида считается в `ChartHeightStyle` (для bar:
  `labels × 26 + 64`, потолок 2400; минимум 420). На момент переезда код расходится с текстом в
  именах и деталях: типов `DetailChart` / `DetailMatrix` нет — это свойство `Detail` тех же
  payload; компонентов `CardVisualization.razor` и `MatrixCanvasCardViz` нет — fullscreen-режим
  рисует `DashboardCardView.razor`; формула высоты матрицы `rows × 22 + 96` и использование
  detail payload в CSV-экспорте в коде не найдены (`CsvExportActionHandler` работает с
  `context.Table`); условие «строить detail только если transform применён
  (`seriesTransform != null`)» при переезде не проверялось.
language: ru-RU
tags: [dashspec, adr, card]

dod:
  domain: presentation
  object: card
  decision: fullscreen-detail-payload

boundaries:
  why: >-
    `transform series` сворачивает хвост категорий/серий в агрегат **Other**. Это уместно в
    компактной карточке, но: Other — не измерение (клик/drill ломается); fullscreen раньше только
    увеличивал canvas, не меняя payload; физически на fullscreen влезает больше категорий — режим
    «подробнее» должен показывать полный срез без Other.
  when: >-
    Применяется к карточке с `transform series`, открытой в fullscreen (режим Detail). Не входит:
    refetch с другим SQL `chart_top` — fullscreen не меняет filter/query; spec keyword
    `max_expanded` — follow-up при необходимости; deprecate Other в card view — остаётся opt-in
    через transform.
  where:
    include:
      - src/DashSpec.Viz/CardRenderResult.cs
      - src/DashSpec.Viz/CardVizRenderContext.cs
      - src/DashSpec.Viz/ChartHeightStyle.cs
      - src/DashSpec.Viz/DashboardVizDomIds.cs
      - src/DashSpec.Execution.Runtime/ChartFamily.cs
      - src/DashSpec.Execution.Runtime/MatrixFamily.cs
      - src/DashSpec.Execution.Runtime/IDetailViewPayload.cs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardCardView.razor
      - tests/DashSpec.Core.Tests/DataFamilyBuilderTests.cs
    exclude: []

decision:
  what: >-
    Два слоя данных на карточке: card (pulse) — payload `Chart` / `Matrix` с `transform series` как
    в spec; fullscreen (detail) — detail-payload без transform (null). Host строит detail-payload
    только если transform применён (`seriesTransform != null`). Host wiring:
    `CardRenderResult.ForView(detailView: true)` подменяет Chart/Matrix на detail-версии; fullscreen
    modal открывает карточку с `DetailView=true`; отдельные DOM id (суффикс `:detail`) — card и
    modal сосуществуют без конфликта canvas; CSV export использует detail payload, если есть.
    Adaptive chrome (parity с DetailTier): horizontal bar — `height ≈ categories × 26px + 64`,
    потолок 2400px, прокрутка тела; matrix — `height ≈ rows × 22px + 96`, потолок 2400px; line /
    dense — минимальная высота 420–480px в detail. `presentation.height` остаётся базой для card;
    detail расширяет, не сужает. Expand = все категории из уже загруженных rows, кликабельные, с
    catalog colors; Other остаётся только в card view, не в detail/export.
  trade_off: ""

alternatives: []

invariants:
  - id: fullscreen-detail.detail-payload-without-other
    rule: >-
      Detail-вид показывает полный срез без transform; Other остаётся только в card view.
    enforcement: test
  - id: fullscreen-detail.detail-only-when-transform-applied
    rule: >-
      Detail-payload строится только если transform применён (`seriesTransform != null`).
    enforcement: manual
  - id: fullscreen-detail.no-refetch-in-fullscreen
    rule: >-
      Fullscreen не меняет filter/query и не делает refetch; expand = все категории из уже
      загруженных rows.
    enforcement: manual
  - id: fullscreen-detail.separate-dom-ids
    rule: >-
      Card и fullscreen modal сосуществуют с отдельными DOM id (суффикс `:detail`).
    enforcement: manual
  - id: fullscreen-detail.detail-extends-not-shrinks
    rule: >-
      `presentation.height` — база для card; detail расширяет высоту, не сужает.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/card/transform-diagramlibrary
    kind: complements
  - target: presentation/charts/declared-presentation-properties
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Viz/CardRenderResult.cs
        member: CardRenderResult.ForView
      role: enforces
      invariants: [fullscreen-detail.detail-payload-without-other]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartFamily.cs
        member: ChartCardPayload.ForView
      role: enforces
      invariants: [fullscreen-detail.detail-payload-without-other]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/MatrixFamily.cs
        member: MatrixCardPayload.ForView
      role: enforces
      invariants: [fullscreen-detail.detail-payload-without-other]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/IDetailViewPayload.cs
        member: IDetailViewPayload
      role: subject
      invariants: [fullscreen-detail.detail-only-when-transform-applied]
    - anchor:
        family: code
        file: src/DashSpec.Viz/CardVizRenderContext.cs
        member: CardVizRenderContext.EffectiveCard
      role: enforces
      invariants: [fullscreen-detail.detail-payload-without-other]
    - anchor:
        family: code
        file: src/DashSpec.Viz/DashboardVizDomIds.cs
        member: DashboardVizDomIds.ChartDomId
      role: enforces
      invariants: [fullscreen-detail.separate-dom-ids]
    - anchor:
        family: code
        file: src/DashSpec.Viz/ChartHeightStyle.cs
        member: ChartHeightStyle.Resolve
      role: enforces
      invariants: [fullscreen-detail.detail-extends-not-shrinks]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardCardView.razor
        member: DashboardCardView
      role: subject
      invariants: [fullscreen-detail.separate-dom-ids]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DataFamilyBuilderTests.cs
        member: Chart_payload_shows_the_detail_chart_in_the_detail_view_only
      role: enforces
      invariants: [fullscreen-detail.detail-payload-without-other]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DataFamilyBuilderTests.cs
        member: Matrix_payload_shows_the_detail_matrix_in_the_detail_view_only
      role: enforces
      invariants: [fullscreen-detail.detail-payload-without-other]
---

## Два слоя данных на card

| View | Payload | Transform |
|------|---------|-----------|
| **Card (Pulse)** | `Chart` / `Matrix` | `transform series` как в spec |
| **Fullscreen (Detail)** | `DetailChart` / `DetailMatrix` | **без** transform (null) |

## Adaptive chrome (parity с DetailTier)

- **Horizontal bar:** `height ≈ categories × 26px + 64`, потолок 2400px; прокрутка тела.
- **Matrix:** `height ≈ rows × 22px + 96`, потолок 2400px.
- **Line / dense:** минимальная высота 420–480px в detail.

`presentation.height` — база для card; detail расширяет, не сужает.

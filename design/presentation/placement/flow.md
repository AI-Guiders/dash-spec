---
type: ADR
schema_version: 2
title: "Поток размещения (поверхности фильтров)"
description: >-
  `placement flow` — отдельный квалифицированный блок для того, где появляются виджеты фильтров
  (якоря `report`, `page.<id>`, `card.<id>`), слой Studio отдельно от `wire` и `data`.
status: accepted
implementation: >-
  Внедрено. Фазы `data` → `placement` → `route` объявлены в `DocumentCompilePipeline.ScopeFlows`
  (`ReportScopeDataFlowApplicator.apply`, `ReportScopePlacementApplicator.apply`,
  `ReportScopeFlowApplicator.apply`); якоря разбирают `FlowPlacementAnchors.tryPlacementAnchor` и
  `FilterPlacementTargets.expectPlacementTarget`. Понижение вызывает те же функции, что маршруты
  тулбара: `ReportScopeFlowApplicator.applyToolbarToDashboard`, `applyToolbarToPage`,
  `applyCardToolbarFilter`. Тесты: `ReportScopePlacementTests` («placement flow wires filters to
  report and card»), `FilterFlowSynthesisTests`, `ReportScopeWiringGraphTests`. Синтаксис
  `placement flow … end placement flow` подтверждён тестами; в `samples/` блок не используется —
  образцы (`samples/demo/demo-soak.ds`, `demo-analytics.ds`) пишут `show flow` с целями
  `[toolbar] chrome.dashboard`. Ошибки или предупреждения на `show flow` в коде нет. Поле `why`
  переписано из самого решения (в оригинале раздела с контекстом не было).
language: ru-RU
tags: [dashspec, adr, placement]

dod:
  domain: presentation
  object: placement
  decision: flow

boundaries:
  why: >-
    Место, где появляется виджет фильтра, задавалось синтаксисом chrome и тулбара (`show flow`) — тем
    же блоком, что и прочие маршруты. Для Studio нужно отдельное объявление слоя размещения —
    отдельно от `wire` и `data`.
  when: >-
    Применяется к новым спекам: виджеты фильтров размещаются через `placement`. `show flow` остаётся
    legacy-синтаксисом chrome/тулбара и маршрутов, не связанных с размещением.
  where:
    include:
      - src/DashSpec.Modeling.Core/FlowPlacementAnchors.fs
      - src/DashSpec.Modeling.Parse/Document/FilterPlacementTargets.fs
      - src/DashSpec.Modeling.Parse/Document/ReportScopePlacementApplicator.fs
      - src/DashSpec.Modeling.Parse/Document/DocumentCompilePipeline.fs
      - tests/DashSpec.Modeling.Parse.Tests/ReportScopePlacementTests.fs
    exclude: []

decision:
  what: >-
    `placement flow` — отдельный квалифицированный блок для того, где появляются виджеты фильтров
    (слой Studio, отдельный от `wire` и `data`). Короткие якоря: `report`, `page.<id>`, `card.<id>`
    (не `chrome.*`). Понижение даёт те же поля рантайма, что и маршруты тулбара (`DashboardFilters`,
    `LocalFilters`, доска тулбара страницы). Порядок фаз в `DocumentCompilePipeline.ScopeFlows`:
    data → placement → route (show/wire/action).
  trade_off: >-
    Блок `placement flow` живёт рядом с `show flow`: две записи размещения, пока `show flow` не убран из языка.

alternatives: []

invariants:
  - id: placement-flow.dedicated-block
    rule: >-
      `placement flow` — отдельный квалифицированный блок с якорями `report`, `page.<id>`,
      `card.<id>`.
    enforcement: test
  - id: placement-flow.same-runtime-fields
    rule: >-
      Понижение потока размещения даёт те же поля рантайма, что и маршруты тулбара
      (`DashboardFilters`, `LocalFilters`, доска тулбара страницы).
    enforcement: manual
  - id: placement-flow.phase-order
    rule: В конвейере компиляции области фазы идут в порядке data → placement → route.
    enforcement: manual
  - id: placement-flow.show-flow-is-legacy
    rule: >-
      `show flow` — legacy-синтаксис chrome/тулбара и маршрутов без размещения; новые спеки
      используют `placement`.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/dataflow/qualified-flow-graph-kinds
    kind: complements
  - target: language/document/dashboard-shell-wiring-pipeline
    kind: complements
  - target: language/document/document-compile-pipeline
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/FlowPlacementAnchors.fs
        member: FlowPlacementAnchors.tryPlacementAnchor
      role: enforces
      invariants: [placement-flow.dedicated-block]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/FilterPlacementTargets.fs
        member: FilterPlacementTargets.expectPlacementTarget
      role: enforces
      invariants: [placement-flow.dedicated-block]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportScopePlacementApplicator.fs
        member: ReportScopePlacementApplicator.apply
      role: enforces
      invariants: [placement-flow.same-runtime-fields]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentCompilePipeline.fs
        member: DocumentCompilePipeline.ScopeFlows.apply
      role: enforces
      invariants: [placement-flow.phase-order]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/ReportScopePlacementTests.fs
        member: placement flow wires filters to report and card
      role: enforces
      invariants: [placement-flow.dedicated-block]
---

## Пример

```text
placement flow
  usage_date -> report
  app_name -> card.events_detail
end placement flow
```

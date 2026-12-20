---
type: ADR
schema_version: 2
title: "Click `set` follows the filter's declared scope"
description: >-
  Область фильтра при click `set` определяется по исходной карточке, после чего
  обновляется только принадлежащее этой области состояние и нужные карточки.
status: accepted
implementation: >-
  Внедрено. Область выбирает `CardClickFilterScopeResolver.Resolve`: фильтр из `LocalFilters`
  исходной карточки — `CardLocal`, любой другой — `Session`; `CardClickRefreshPlanner.Plan`
  возвращает вид обновления (`None`, `Report`, `CardLocal`, `CardInteriorSlots`), Surface его
  выполняет (`DashboardPageController.ApplyCardClickNavigationAsync`,
  `DashboardRefreshCoordinator.RefreshCardLocalAsync`). Клик, задающий и card-local, и session
  фильтры, обновляет отчёт. Тесты — пять тестов `CardClickRefreshPlannerTests`; отдельного теста
  распознавателя области и Surface-проводки не найдено.
language: ru-RU
tags: [dashspec, adr, presentation]
dod:
  domain: presentation
  object: filter
  decision: click-set-target-scope

boundaries:
  why: >-
    Клик может задавать фильтр области отчёта или фильтр, объявленный внутри
    исходной карточки. Запись card-local значения в session state оставляет запрос
    и виджет исходной карточки без изменения.
  when: >-
    Применяется к каждому click `set`, когда известны исходная карточка и целевой
    фильтр. Если фильтр есть в LocalFilters исходной карточки — он CardLocal;
    иначе он относится к Session.
  where:
    include:
      - src/DashSpec.Execution.Runtime/CardClickFilterScope.cs
      - src/DashSpec.Execution.Runtime/CardClickRefreshPlanner.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/DashboardRefreshCoordinator.cs
      - tests/DashSpec.Core.Tests/CardClickRefreshPlannerTests.cs

decision:
  what: >-
    Execution Runtime определяет область по карточке-источнику и фильтру.
    Surface записывает значение в эту область и выполняет рассчитанное обновление;
    filter- и viz-плагины только отображают UI и передают события.
  trade_off: >-
    CardLocal обновляет исходную карточку и её зависимости, не меняя session filters
    и URL. Session сохраняет обновление отчёта. Click `set` с одновременной
    навигацией и смешанными областями требует отдельного правила.

alternatives:
  - id: always-session-scope
    option: Записывать каждый click-set в состояние сессии Dashboard.
    why: >-
      Виджеты и запросы карточки читают локальное состояние; запись только в session
      не обновляет исходную карточку.
  - id: surface-selects-scope
    option: Поручить каждой UI-поверхности выбирать область click-set.
    why: >-
      Область принадлежит декларации фильтра и исходной карточке, а не поверхности,
      семейству виджета или конкретному отчёту.

invariants:
  - id: click-set.scope-from-source-card
    rule: >-
      Фильтр из LocalFilters исходной карточки имеет область CardLocal; каждый другой
      click-set фильтр имеет область Session.
    enforcement: test
  - id: click-set.runtime-owns-scope
    rule: >-
      Execution Runtime выбирает область; Surface выполняет запись и обновление,
      но не выбирает область самостоятельно.
    enforcement: manual
  - id: click-set.local-refresh-isolation
    rule: >-
      CardLocal запись обновляет исходную карточку и зависимости, не меняя session
      filter state и URL-состояние фильтров сессии.
    enforcement: manual
  - id: click-set.session-refresh-preserved
    rule: >-
      Session-запись сохраняет существующий путь обновления отчёта.
    enforcement: test
  - id: click-set.other-effects-unchanged
    rule: >-
      Drill продолжает обновлять CardInteriorSlots; display-only эффекты не вызывают
      серверное обновление.
    enforcement: test

related:
  - target: presentation/filter/widget-plugins
    kind: constrains
  - target: host/host/card-refresh-scopes
    kind: extends
  - target: presentation/card-click/eventsource-handler
    kind: extends
  - target: presentation/filter/click-wiring-ssot
    kind: constrains

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardClickFilterScope.cs
        member: CardClickFilterScopeResolver.Resolve
      role: enforces
      invariants: [click-set.scope-from-source-card]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardClickRefreshPlanner.cs
        member: CardClickRefreshPlanner.Plan
      role: enforces
      invariants:
        - click-set.runtime-owns-scope
        - click-set.local-refresh-isolation
        - click-set.session-refresh-preserved
        - click-set.other-effects-unchanged
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
        member: DashboardPageController.ApplyCardClickNavigationAsync
      role: enforces
      invariants:
        - click-set.scope-from-source-card
        - click-set.local-refresh-isolation
        - click-set.session-refresh-preserved
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/DashboardRefreshCoordinator.cs
        member: RefreshCardLocalAsync
      role: enforces
      invariants: [click-set.local-refresh-isolation]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardClickRefreshPlannerTests.cs
        member: CardClickRefreshPlannerTests
      role: enforces
      invariants:
        - click-set.scope-from-source-card
        - click-set.runtime-owns-scope
        - click-set.local-refresh-isolation
        - click-set.session-refresh-preserved
        - click-set.other-effects-unchanged
---

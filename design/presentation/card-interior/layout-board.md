---
type: ADR
schema_version: 2
title: "Доска раскладки внутренностей карточки"
description: >-
  Слоты карточки — диаграмма и локальные фильтры — раскладываются той же bracket-моделью, что доски
  вкладки и тулбара: явный блок `layout { }` внутри карточки задаёт сетку внутренностей.
status: accepted
implementation: >-
  Проверено по коду. Блок `layout … end layout` с bracket-строками разбирает `CardParser`
  (`LayoutProjector.parseBoardRows`; `layout grid` на карточке отклонён), токены и ошибки —
  `CardInteriorSlotResolver.Resolve`, размещение — `CardInteriorLayoutCompactor` на общем
  `LayoutBoardPlacer`. Ошибки «слот диаграммы обязан быть на доске» и «токен повторяется» закрыты
  тестами `Parse_rejects_interior_board_missing_diagram_slot` и
  `Parse_rejects_duplicate_slot_in_interior_board`; неизвестный токен как ошибку тест не сверяет.
  Без явного `layout` доску подставляет `CardInteriorLayoutDefaults.Synthesize` при компоновке —
  по строке на слот диаграммы, без локальных фильтров (тест
  `Synthesized_interior_layout_places_diagram_only_not_head_local_filters`; см.
  presentation/card-interior/multi-slot). Не внедрено: `columns` на карточку, доска для bound chips
  и legend.
language: ru-RU
tags: [dashspec, adr, card-interior]

dod:
  domain: presentation
  object: card-interior
  decision: layout-board

boundaries:
  why: >-
    Доска уровня вкладки раскладывает карточки (presentation/layout/card-ref-and-layout-board), доска
    тулбара — фильтры дашборда (presentation/layout/toolbar-ref-and-layout-board). Внутри карточки
    хост рисовал фиксированный стек: локальные фильтры, chips, диаграмма. Нужна та же bracket-модель
    для слотов карточки — диаграммы и локальных фильтров (TOP и других).
  when: >-
    Применяется к явному блоку `layout … end layout` внутри карточки: только bracket-строки, не
    `layout grid`. Не входит в v1: `include layout` внутри карточки; доска для bound chips и legend —
    они остаются в `card-head` над сеткой; отдельный `columns` на карточку.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Card/CardTypes.fs
      - src/DashSpec.Modeling.Parse/Card/CardParser.fs
      - src/DashSpec.Modeling.Parse/Layout/LayoutProjector.fs
      - src/DashSpec.Execution.Runtime/CardInteriorLayoutCompactor.cs
      - src/DashSpec.Execution.Runtime/CardInteriorLayoutDefaults.cs
      - src/DashSpec.Execution.Runtime/CardInteriorSlotResolver.cs
      - src/DashSpec.Execution.Runtime/LayoutBoardPlacer.cs
      - src/DashSpec.Presentation/Components/CardInteriorGrid.razor
      - tests/DashSpec.Core.Tests/CardInteriorLayoutTests.cs
    exclude: []

decision:
  what: >-
    Слоты карточки раскладываются доской в блоке `layout … end layout` — bracket-строки либо пресет
    раскладки карточки (`layout = <id>` — импортированный модуль раскладки со scope card; добавлено
    позже). Слот diagram обязателен: токен — `ref` диаграммы (`diagram ref D` → `D`), без ref —
    зарезервированный токен `diagram`; слот локального фильтра — `ref` фильтра (из его блока `show`)
    или имя. Локальные фильтры — те, что подключены к карточке проводкой `show flow`
    `filter -> [toolbar] chrome.card.<cardId>` (data/dataflow/report-scope-routing-and-events);
    списка `filters { name }` на карточке больше нет. Сетка та же, что у дашборда:
    `LayoutBoardPlacer` и `columns` отчёта (по умолчанию 12); доска принимает токены-роли `@primary`
    и `@filters` (language/construct/hierarchy-three-tiers). Без явного `layout` карточка получает
    доску по умолчанию — строка на каждый слот диаграммы; альтернативной разметки хоста нет
    (presentation/card-interior/multi-slot). Пространства `ref` не пересекаются: `ref` на карточке —
    уровень вкладки, `ref` на диаграмме и фильтре — внутренности карточки.
  trade_off: ""

alternatives: []

invariants:
  - id: card-interior-board.diagram-slot-once
    rule: При наличии доски каждый слот диаграммы карточки встречается в ней ровно один раз.
    enforcement: test
  - id: card-interior-board.each-filter-once
    rule: Локальный фильтр карточки встречается на доске не более одного раза.
    enforcement: test
  - id: card-interior-board.unknown-token-error
    rule: Токен доски, не являющийся слотом карточки, — ошибка.
    enforcement: manual
  - id: card-interior-board.bracket-rows-only
    rule: >-
      Блок `layout … end layout` внутри карточки — только bracket-строки (или пресет раскладки
      карточки), не `layout grid`; сетка — общий `LayoutBoardPlacer` и `columns` отчёта.
    enforcement: manual
  - id: card-interior-board.ref-namespaces
    rule: >-
      `ref` на диаграмме и фильтре — пространство внутренностей карточки; `ref` на карточке —
      уровень вкладки; они не пересекаются.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/layout/card-ref-and-layout-board
    kind: extends
  - target: presentation/layout/toolbar-ref-and-layout-board
    kind: complements
  - target: presentation/card-interior/multi-slot
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardInteriorLayoutCompactor.cs
        member: CardInteriorLayoutCompactor.Compact
      role: enforces
      invariants:
        - card-interior-board.bracket-rows-only
        - card-interior-board.diagram-slot-once
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardInteriorSlotResolver.cs
        member: CardInteriorSlotResolver.Resolve
      role: enforces
      invariants:
        - card-interior-board.ref-namespaces
        - card-interior-board.unknown-token-error
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/LayoutBoardPlacer.cs
        member: LayoutBoardPlacer.Resolve
      role: enforces
      invariants: [card-interior-board.bracket-rows-only]
    - anchor:
        family: code
        file: src/DashSpec.Presentation/Components/CardInteriorGrid.razor
        member: CardInteriorGrid
      role: subject
      invariants: [card-interior-board.bracket-rows-only]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardInteriorLayoutTests.cs
        member: Parse_card_interior_layout_with_diagram_and_filter_refs
      role: enforces
      invariants: [card-interior-board.ref-namespaces]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardInteriorLayoutTests.cs
        member: Parse_rejects_interior_board_missing_diagram_slot
      role: enforces
      invariants: [card-interior-board.diagram-slot-once]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardInteriorLayoutTests.cs
        member: Parse_rejects_duplicate_slot_in_interior_board
      role: enforces
      invariants: [card-interior-board.each-filter-once]
---

## Слоты

| Слот | Как задаётся | Токен доски |
|------|--------------|-------------|
| diagram | обязателен | `diagram ref D` → `D`; без ref — зарезервированный токен `diagram` |
| local filter | `show flow`: `filter -> [toolbar] chrome.card.<cardId>` | `ref` фильтра (блок `show`) или имя |

Список `filters { name }` на карточке удалён — фильтр подключается проводкой
`filter -> [toolbar] chrome.card.<id>` (data/dataflow/report-scope-routing-and-events).

**Изменено по коду (отдельного решения нет).** Было: при наличии доски каждый локальный фильтр
карточки встречается в ней ровно один раз. Стало: на доске обязаны быть только слоты диаграмм
(`CardInteriorLayoutCompactor.ValidateCoverage` — «layout board must include diagram slot»); токен
локального фильтра необязателен и не должен повторяться, фильтр без токена остаётся в хроме головы
карточки (`DashboardCardView.HasHeadChromeLocalFilters`).

## Синтаксис

Пример ниже — в синтаксисе на момент решения; действующая форма — см.
`language/card/structured-card-and-report-composition`.

```text
card events_detail as "Детализация" ref E {
  filters { events_top }
  diagram ref D demo_events_detail_table
  datasource view demo.v_events_detail
  bind usage_date, user_name, app_name

  layout {
    [ T ]
    [ D ]
  }
}
```

Фильтр объявлен выше с `ref T`.

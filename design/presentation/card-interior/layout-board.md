---
type: ADR
schema_version: 2
title: "Доска раскладки внутренностей карточки"
description: >-
  Слоты карточки — диаграмма и локальные фильтры — раскладываются той же bracket-моделью, что доски
  вкладки и тулбара: явный блок `layout { }` внутри карточки задаёт сетку внутренностей.
status: accepted
implementation: >-
  Проверено на момент переезда. Слоты, токены и валидация живут в парсере карточки (`InteriorBoard`,
  `DiagramSlotRef`), размещение — `CardInteriorLayoutCompactor` на общем `LayoutBoardPlacer`;
  ошибки «diagram-слот не найден» и «слот повторяется» закрыты тестами; неизвестный токен как
  ошибку в тестах не сверял. Пункт «без `layout { }` хост сохраняет legacy-стек» больше не действует:
  карточка без явной раскладки получает доску по умолчанию при компоновке
  (`CardInteriorLayoutDefaults.Synthesize`), альтернативной разметки хоста нет — см.
  presentation/card-interior/multi-slot.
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
    Применяется к явному блоку `layout { … }` внутри карточки: только bracket-строки, не
    `layout grid`. Не входит в v1: `include layout` внутри карточки; доска для bound chips и legend —
    они остаются в `card-head` над сеткой; отдельный `columns` на карточку.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Card/CardTypes.fs
      - src/DashSpec.Modeling.Parse/Card/CardParser.fs
      - src/DashSpec.Execution.Runtime/CardInteriorLayoutCompactor.cs
      - src/DashSpec.Execution.Runtime/CardInteriorSlotResolver.cs
      - src/DashSpec.Execution.Runtime/LayoutBoardPlacer.cs
      - src/DashSpec.Presentation/Components/CardInteriorGrid.razor
      - tests/DashSpec.Core.Tests/CardInteriorLayoutTests.cs
    exclude: []

decision:
  what: >-
    Слоты карточки раскладываются доской в `layout { }`. Слот diagram обязателен: токен — `ref`
    диаграммы (`diagram ref D` → `D`), без ref — зарезервированный токен `diagram`; слот локального
    фильтра (`filters { name }` на карточке) — `ref` фильтра или его имя. Сетка та же, что у
    дашборда: `LayoutBoardPlacer` и `columns` дашборда (`layout grid`, по умолчанию 12). Без
    `layout { }` хост сохраняет legacy-вид: локальные фильтры горизонтально, диаграмма снизу.
    Пространства `ref` не пересекаются: `ref` на карточке — уровень вкладки, `ref` на диаграмме и
    фильтре — внутренности карточки.
  trade_off: ""

alternatives: []

invariants:
  - id: card-interior-board.diagram-slot-once
    rule: При наличии доски diagram-слот встречается в ней ровно один раз.
    enforcement: test
  - id: card-interior-board.each-filter-once
    rule: При наличии доски каждый локальный фильтр карточки встречается ровно один раз.
    enforcement: test
  - id: card-interior-board.unknown-token-error
    rule: Токен доски, не являющийся слотом карточки, — ошибка.
    enforcement: manual
  - id: card-interior-board.bracket-rows-only
    rule: >-
      `layout { … }` внутри карточки содержит только bracket-строки; сетка — общий `LayoutBoardPlacer`
      и `columns` дашборда.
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
| local filter | `filters { name }` на карточке | `ref` фильтра или имя |

## Синтаксис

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

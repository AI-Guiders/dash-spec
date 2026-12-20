---
type: ADR
schema_version: 2
title: "Расположение карточки задаётся явной сеткой"
description: >-
  Позиция карточки на дашборде задаётся явной сеткой — `layout grid` на уровне dashboard и блок
  `place` с row / col / span на уровне карточки, а не относительными ссылками и не кодом host.
status: accepted
implementation: >-
  `place` разбирает `LayoutProjector.parsePlacement` (вызовы — `CardParser.fs`, `FilterParser.fs`):
  поля `row`, `col`, `span`; `row` / `col` по умолчанию 1, `span` по умолчанию 6; `span` — `full` = 12,
  `half` = 6, `third` = 4, положительное целое, иное значение — 6. Сетка отчёта — блок `layout grid`
  с рисунком из пустышек `[]` (`LayoutProjector.projectGridFromAst`: число колонок — самый широкий
  ряд, `LayoutDefinition.Columns`); `columns = N` и `gap = N` — ошибка разбора («columns = N is
  dead»), поля `gap` в модели нет. Сетка по умолчанию — рисунок из встроенного `host.ds`
  (`DashSpecDefaultShell.RegisterGridDefault`, `LayoutProjector.defaultGrid`), а не число в коде —
  presentation/layout/assembled-slot-plane. Тесты: `Parse_layout_and_place` (12 пустышек,
  `span = half` → 6) и `TabLayoutCompactor_bumps_full_width_table_below_same_row_charts`
  (tests/DashSpec.Core.Tests/DashboardParseTests.cs). Образец — `samples/ai-landscape/ai-report.ds`.
language: ru-RU
tags: [dashspec, adr, presentation, layout]

dod:
  domain: presentation
  object: layout
  decision: explicit-grid-placement

boundaries:
  why: >-
    PlantUML решает другую задачу — произвольное позиционирование узлов на плоскости (`left`,
    `right`, `up`). Для DashSpec нужен grid layout — где карточка находится на дашборде (как panel
    в Grafana / Metabase).
  when: >-
    Применяется к уровню dashboard (`layout grid`) и к уровню card (`place`). Не покрывает:
    `link` между карточками (drill-down), responsive overrides (`place @sm { span = full }`) —
    названы следующими шагами, в решение не входят.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Layout/**
    exclude: []

decision:
  what: >-
    Layout — только явная сетка, не PlantUML-граф: относительных `left of X` нет. На уровне
    dashboard — блок `layout grid`: сетка рисуется строками пустышек `[]` (сколько пустышек в
    ряду — столько колонок), `columns = N` и `gap = N` — ошибка разбора, сетка по умолчанию —
    рисунок из встроенного `host.ds` (12 колонок), а не число в коде — изменено решением
    `presentation/layout/assembled-slot-plane` (в этом решении было `columns = 12`, `gap = 16`).
    На уровне card — блок `place` с полями `row` (строка сетки, 1-based), `col` (колонка старта,
    1-based), `span` (ширина в колонках: `full` = 12, `half` = 6, `third` = 4). Явную сетку проще
    парсить и рендерить в CSS Grid.
  trade_off: >-
    Относительное расположение («слева от такой-то карточки») выразить нельзя: позиция каждой
    карточки задаётся явно. Цена принята ради простоты разбора и рендера в CSS Grid.

alternatives:
  - id: plantuml-relative-left-of
    option: >-
      PlantUML-подобные `left of "Card A"`.
    why: >-
      Сложный layout solver, хрупкий при добавлении карточек.
  - id: css-only-in-host
    option: Только CSS в host.
    why: >-
      Layout не в git/spec, расходится с целью Metabase → DashSpec.

invariants:
  - id: grid-placement.explicit-grid-only
    rule: >-
      Позиция карточки задаётся явно (`row`, `col`, `span`); относительных ссылок вида
      `left of X` в layout нет.
    enforcement: manual
  - id: grid-placement.span-keywords
    rule: >-
      `span` — положительное число или ключевое слово: `full` = 12, `half` = 6, `third` = 4; иное
      значение — 6.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/charts/declared-presentation-properties
    kind: complements
  - target: presentation/layout/assembled-slot-plane
    kind: complements
  - target: presentation/layout/card-ref-and-layout-board
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutTypes.fs
        member: LayoutDefinition
      role: subject
      invariants: [grid-placement.explicit-grid-only]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutTypes.fs
        member: PlacementDefinition
      role: subject
      invariants: [grid-placement.span-keywords]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutProjector.fs
        member: LayoutProjector.parsePlacement
      role: enforces
      invariants: [grid-placement.span-keywords]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutProjector.fs
        member: projectGridFromAst
      role: subject
      invariants: [grid-placement.explicit-grid-only]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DashboardParseTests.cs
        member: Parse_layout_and_place
      role: enforces
      invariants: [grid-placement.span-keywords]
---

## Синтаксис

Примеры ниже — в синтаксисе на момент решения; действующая форма — см.
`presentation/layout/assembled-slot-plane` (сетка рисуется пустышками `[]`).

### `layout grid` (уровень dashboard)

```text
layout grid {
  columns = 12
  gap = 16
}
```

Сейчас (проверено тестом `Parse_layout_and_place`, tests/DashSpec.Core.Tests/DashboardParseTests.cs;
образец — `src/DashSpec.Execution.Core/stdlib/layouts/default_shell.ds`): `columns = N` и `gap = N` —
ошибка разбора, сетка рисуется блоком `grid` из пустышек `[]`:

```text
layout grid
[] [] [] [] [] [] [] [] [] [] [] []
end grid
```

12-колоночная сетка (по умолчанию `columns=12`, `gap=16`) — так было в решении; сейчас число колонок
берётся из самого широкого ряда рисунка, зазора в модели нет (`LayoutDefinition.Columns`).

### `place` (уровень card)

```text
card "Activity 5-min" {
  place { row = 1 col = 7 span = 6 }
  ...
}
```

Сейчас (проверено тестом `Parse_layout_and_place`; образец — `samples/ai-landscape/ai-report.ds`):

```text
card kpi_cost
    layout
        place
            row = 1
            col = 1
            span = 6
        end place
    end layout
```

| Поле | Смысл |
|------|--------|
| `row` | строка сетки (1-based) |
| `col` | колонка старта (1-based) |
| `span` | ширина в колонках; `full`=12, `half`=6, `third`=4; сейчас — положительное число или ключевое слово, иное значение — 6 |

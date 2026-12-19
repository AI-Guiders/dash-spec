---
type: ADR
schema_version: 2
title: "Расположение карточки задаётся явной сеткой"
description: >-
  Позиция карточки на дашборде задаётся явной сеткой — `layout grid` на уровне dashboard и блок
  `place` с row / col / span на уровне карточки, а не относительными ссылками и не кодом host.
status: accepted
implementation: >-
  На момент переезда `place` разбирает F#-модуль `LayoutProjector` (row / col / span;
  `full` = 12, `half` = 6, `third` = 4, нечисловое значение — 6). `LayoutDefinition.Columns`
  вычисляется по клеткам нарисованной сетки; поле `gap` в схемах свойств и в модели не найдено
  (ключ есть только в графе грамматики). Тестов на явную сетку и имена `span` не найдено.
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
    dashboard — `layout grid` с 12 колонками по умолчанию (`columns = 12`, `gap = 16`). На
    уровне card — блок `place` с полями `row` (строка сетки, 1-based), `col` (колонка старта,
    1-based), `span` (ширина в колонках: `full` = 12, `half` = 6, `third` = 4). Явную сетку
    проще парсить и рендерить в CSS Grid.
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
      `span` — число или ключевое слово: `full` = 12, `half` = 6, `third` = 4.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/charts/declared-presentation-properties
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
---

## Синтаксис

### `layout grid` (уровень dashboard)

```text
layout grid {
  columns = 12
  gap = 16
}
```

12-колоночная сетка (по умолчанию `columns=12`, `gap=16`).

### `place` (уровень card)

```text
card "Activity 5-min" {
  place { row = 1 col = 7 span = 6 }
  ...
}
```

| Поле | Смысл |
|------|--------|
| `row` | строка сетки (1-based) |
| `col` | колонка старта (1-based) |
| `span` | ширина в колонках; `full`=12, `half`=6, `third`=4 |

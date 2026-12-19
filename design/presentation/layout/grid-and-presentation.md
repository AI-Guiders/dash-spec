---
type: ADR
schema_version: 2
title: "Layout и presentation в spec"
description: >-
  Расположение карточки на дашборде задаётся явной сеткой (`layout grid` и `place` с
  row / col / span), а оформление диаграммы (`legend`, `max_series`, `height`) — свойствами
  `diagram` в spec, а не кодом host.
status: accepted
implementation: >-
  На момент переезда `place` разбирает F#-модуль `LayoutProjector` (row / col / span;
  `full` = 12, `half` = 6, `third` = 4, нечисловое значение — 6). `LayoutDefinition.Columns`
  вычисляется по клеткам нарисованной сетки; поле `gap` в схемах свойств и в модели не найдено
  (ключ есть только в графе грамматики). Свойства `legend`, `height`, `max_series` читает
  `ChartPresentation.FromProperties`, хвост серий сворачивает в «Other»
  `CardChromeResolver.ResolveSeriesTransform`. Тестов на явную сетку и имена `span` не найдено.
language: ru-RU
tags: [dashspec, adr, presentation]

dod:
  domain: presentation
  object: layout
  decision: grid-and-presentation

boundaries:
  why: >-
    Dashboard с 10+ сериями на одном line chart нечитаем: легенда «размазана», линии
    накладываются. PlantUML решает другую задачу — произвольное позиционирование узлов на
    плоскости (`left`, `right`, `up`). Для DashSpec нужны две вещи: grid layout — где карточка
    находится на дашборде (как panel в Grafana / Metabase); chart presentation — как рисовать
    данные внутри карточки (legend, лимит серий, высота).
  when: >-
    Применяется к уровню dashboard (`layout grid`), к уровню card (`place`) и к свойствам
    диаграмм `line` / `bar`. Не покрывает: `small_multiples` (faceting по `series` вместо
    одного chart), `link` между карточками (drill-down), responsive overrides
    (`place @sm { span = full }`) — названы следующими шагами, в решение не входят.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Layout/**
      - src/DashSpec.Execution.Runtime/ChartPresentation.cs
      - src/DashSpec.Execution.Runtime/CardChromeResolver.cs
      - src/DashSpec.Execution.Runtime/CategoryChartPayloadBuilder.cs
    exclude: []

decision:
  what: >-
    Layout — только явная сетка, не PlantUML-граф: относительных `left of X` нет. На уровне
    dashboard — `layout grid` с 12 колонками по умолчанию (`columns = 12`, `gap = 16`). На
    уровне card — блок `place` с полями `row` (строка сетки, 1-based), `col` (колонка старта,
    1-based), `span` (ширина в колонках: `full` = 12, `half` = 6, `third` = 4). Явную сетку
    проще парсить и рендерить в CSS Grid. Presentation диаграммы задаётся свойствами внутри
    `diagram line|bar`: `legend = bottom | right | hidden`; `max_series` — top N-1 + Other,
    хвост агрегируется в серию `Other` по сумме Y; `height` — высота в пикселях.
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
  - id: auto-legend-in-host-without-spec
    option: Авто-legend в host без spec.
    why: >-
      Магия в C#; разные дашборды хотят разное.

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
  - id: chart-presentation.declared-in-spec
    rule: >-
      `legend`, `max_series` и `height` диаграммы объявляются в spec; host не подбирает их сам.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related: []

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
        file: src/DashSpec.Execution.Runtime/ChartPresentation.cs
        member: ChartPresentation.FromProperties
      role: enforces
      invariants: [chart-presentation.declared-in-spec]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardChromeResolver.cs
        member: CardChromeResolver.ResolveSeriesTransform
      role: enforces
      invariants: [chart-presentation.declared-in-spec]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CategoryChartPayloadBuilder.cs
        member: ApplyMaxSeries
      role: enforces
      invariants: [chart-presentation.declared-in-spec]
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

### Свойства `diagram` (presentation)

Внутри `diagram line|bar`:

```text
legend = bottom | right | hidden
max_series = 6      # top N-1 + Other
height = 360        # px
```

`max_series` агрегирует хвост в серию `Other` по сумме Y.

---
type: ADR
schema_version: 2
title: 'Column binding — `column as "Label"`'
description: >-
  Подпись колонки задаётся в спеке одной конструкцией `x = usage_date as "День"`: парсер
  кладёт её в свойства блока `diagram` под ключом `{key}_as`, а в SQL идёт только колонка.
status: accepted
implementation: >-
  Реализовано: подпись попадает в свойства под ключом `{key}_as` (`MemberGrammar`,
  `BlockGrammar`, `PropertyBlockParser`, `UnitImport`; для фильтра — `column_as` в
  `FilterParser`), Host читает её через `DiagramBindings.Label` / `DiagramBindings.LabelKey`,
  хардкода `FormatUserLabel` в коде нет. Поправка из решения
  `language/card/display-vocabulary-no-as` (убрать `as "Label"` в пользу `{key}_label` /
  `label =`) в код не вошла: ключей `{key}_label` у привязок диаграммы нет,
  `DiagramBindings.LabelKey` по-прежнему возвращает `{key}_as`; само то решение — черновик.
  `tooltip_format` и `tooltip_split` входят в набор свойств `DiagramParser`; `x_format`,
  `y_format` и `color_scale` встречаются в сэмплах (`samples/demo/diagrams/*.ds`), а
  `color_scale` зарегистрирован ещё и как свойство презентации во встроенном плагине —
  `DiagramParser`); форма `card id as "Title"` парсится (`CardParser`); заголовок вкладки пишется
  `section <id> as "Label"` (samples/demo/demo-soak.ds), блок `legend` на card парсится
  (`CardParser`, `parseLegend`).
language: ru-RU
tags: [dashspec, adr, diagram]

dod:
  domain: language
  object: diagram
  decision: column-as

boundaries:
  why: >-
    В `diagram` свойства `x`, `y`, `value`, `tooltip` — имена колонок SQL. Подписи для UI (оси,
    tooltip) либо дублировались через `label` на фильтрах, либо хардкодились в Host. Нужен
    единый декларативный синтаксис, как `as` в PlantUML: идентификатор для данных плюс
    человекочитаемая подпись.
  when: >-
    Применяется к суффиксу `as "Label"` у привязок диаграммы (heatmap: `x`, `y`, `value`,
    `tooltip`; line/bar: `x`, `y`, `series`, `value`), у заголовков карточки, вкладки и
    фильтра (`column` у date/field, `filter top name as "Label"`). Столбцы `table columns`
    не покрыты (comma-list, отдельный шаг). Host не подставляет доменные fallback-подписи:
    всё задаётся в спеке (`as`, `legend`, форматы).
  where:
    include:
      - src/DashSpec.Modeling.Parse/Diagram/**
      - src/DashSpec.Modeling.Parse/MemberGrammar.fs
      - src/DashSpec.Modeling.Parse/PropertyBlockParser.fs
      - src/DashSpec.Modeling.Parse/Filter/FilterParser.fs
      - src/DashSpec.Modeling.Parse/Card/CardParser.fs
      - src/DashSpec.Execution.Runtime/DiagramBindings.cs
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - tests/DashSpec.Modeling.Parse.Tests/DiagramBlockTests.fs
      - tests/DashSpec.Core.Tests/FilterParserTests.cs
    exclude: []

decision:
  what: >-
    `as` опционален: `x = usage_date` по-прежнему валиден. Подпись — строка в кавычках после
    `as`; колонка — identifier или qualified name (`demo.v_events_detail.user_id`). В IR
    (`DiagramDefinition.Properties`) парсер добавляет ключ `{key}_as` только при наличии `as`
    (`x` = `usage_date`, `x_as` = `День`); Host и Core читают значения через
    `DiagramBindings.Column` / `DiagramBindings.Label`. `QueryCompiler` берёт в `SELECT` только
    колонку — `{key}_as` в запрос не попадает. Подпись из `column as "…"` попадает в
    `FilterDefinition.Label`. Tooltip heatmap: `tooltip_format` (`list` — popover со списком,
    `inline` — одна строка) и `tooltip_split` (разделитель списка, по умолчанию `, `); если
    задан `tooltip`, default для `tooltip_format` — `list`; Host рендерит popover, а не
    нативный `title`, чтобы список читался построчно. Формат подписей осей heatmap задаётся
    свойствами `x_format`, `y_format`, `color_scale`. Легенда — отдельный блок `legend` на
    уровне карточки (не внутри `diagram`): `min` / `max` / `title` — строки с плейсхолдерами
    `{min}` и `{max}`; Host рисует её под сеткой heatmap с градиентной полосой.
    `tooltip_format`, `tooltip_split`, `x_format`, `y_format`, `color_scale` — extension
    properties: в `.dashspec` пишутся без правки `DiagramKindRegistry`.
  trade_off: >-
    Подпись хранится отдельным ключом `{key}_as` рядом с ключом колонки, а не парой значений.
    Доменных fallback-подписей нет: без `as`, `legend` и форматов в спеке подписи не будет.
    Rich text в подписях — только Creole-subset, не движок PlantUML.

alternatives: []

invariants:
  - id: column-as.label-in-key-as
    rule: >-
      `x = usage_date as "День"` даёт в свойствах блока `diagram` пару `x = usage_date` и
      `x_as = "День"`.
    enforcement: test
  - id: column-as.as-optional
    rule: >-
      `as` опционален: запись `x = usage_date` без `as` валидна.
    enforcement: manual
  - id: column-as.sql-takes-column-only
    rule: >-
      `QueryCompiler` кладёт в `SELECT` только колонку; `{key}_as` в запрос не попадает.
    enforcement: manual
  - id: column-as.no-host-fallback-labels
    rule: >-
      Host не подставляет доменные fallback-подписи осей и tooltip; подписи задаются в спеке.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/diagram/kinds-registry
    kind: complements
  - target: language/card/display-vocabulary-no-as
    kind: complements
  - target: language/rich-text/creole-subset
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/MemberGrammar.fs
      role: enforces
      invariants: [column-as.label-in-key-as]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DiagramBindings.cs
        member: DiagramBindings.LabelKey
      role: enforces
      invariants: [column-as.label-in-key-as]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DiagramBindings.cs
        member: DiagramBindings.Label
      role: enforces
      invariants: [column-as.label-in-key-as]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Filter/FilterParser.fs
        member: resolveFilterLabel
      role: enforces
      invariants: [column-as.label-in-key-as]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/QueryCompiler.cs
        member: QueryCompiler.Compile
      role: enforces
      invariants: [column-as.sql-takes-column-only]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DiagramBlockTests.fs
        member: a diagram block reads bindings, aliases, scalars and comments from the tree
      role: enforces
      invariants: [column-as.label-in-key-as]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FilterParserTests.cs
        member: Parse_filter_column_as_label
      role: enforces
      invariants: [column-as.label-in-key-as]
---

Пример ниже — в синтаксисе на момент решения (`tab id as "Label" { … }`); заголовок вкладки сейчас
пишется `section <id> as "Label"` (`language/document/tab-modules`).

## Синтаксис

```text
diagram heatmap {
  x = usage_date as "День"
  y = user_name as "Пользователь"
  value = peak_concurrent_apps as "Разных ПО"
  tooltip = peak_apps as "Состав в пике"
}
```

- **`as` опционален** — `x = usage_date` по-прежнему валиден.
- **Подпись** — строка в кавычках после `as`.
- **Колонка** — identifier или qualified name (`demo.v_events_detail.user_id`).

## IR (внутри `DiagramDefinition.Properties`)

| Ключ | Значение |
|------|----------|
| `x` | `usage_date` |
| `x_as` | `День` |

Парсер добавляет `{key}_as` только при наличии `as`. Host/Core читают через `DiagramBindings.Column` /
`DiagramBindings.Label`.

## Card

```text
card peak_apps_heatmap as "Peak apps per user" {
  diagram heatmap { … }
}

tab analytics as "Analytics" {
  cards {
    period_peak_by_app
    peak_apps_heatmap
    idle_table
  }
}
```

- **`Id`** — identifier (`snake_case`), в `tab.cards` только id.
- **`Title`** — display string после `as` (Creole-subset).

## Filter (date / field)

```text
filter date usage_date {
  column = usage_date as "Дата отчёта"
  default = -7d..today
}
```

Подпись из `column as "…"` попадает в `FilterDefinition.Label`. У **`filter top`** —
`filter top name as "Label" { … }`.

## Scope v0.3

| Область | `as` |
|---------|------|
| heatmap `x`, `y`, `value`, `tooltip` | да |
| line/bar `x`, `y`, `series`, `value` | parse + `ChartPresentation` (оси — позже в JS) |
| `card id as "Title"` | id в tab, title в UI |
| filter `column` (date/field) | `column = col as "Label"` |
| filter `top` | `filter top name as "Label" { default = N }` |
| tab | `tab id as "Label" { cards { id … } }` |
| table `columns` | нет (comma-list, отдельный шаг) |

## Tooltip (heatmap)

```text
tooltip = peak_apps as "Состав в пике"
tooltip_format = list
tooltip_split = ", "
```

| Свойство | Значения | Смысл |
|----------|----------|--------|
| `tooltip_format` | `list` · `inline` | `list` — popover со списком; `inline` — одна строка |
| `tooltip_split` | строка | разделитель элементов списка (по умолчанию `, `) |

Если задан `tooltip`, default для `tooltip_format` — **`list`**. Host рендерит **popover** (не
нативный `title`), чтобы список читался построчно. `tooltip_format` / `tooltip_split` и форматы
ниже — extension properties решения `language/diagram/kinds-registry`: в `.dashspec` пишем без
правки `DiagramKindRegistry`; Host / `MatrixPresentation` читают из `diagram.Properties`.

## Формат подписей осей (heatmap)

```text
x_format = date.short
y_format = user.short
color_scale = heat
```

| Свойство | Значения | Смысл |
|----------|----------|--------|
| `x_format` | `date.short` · `date.iso` · `raw` · `truncate.22` | формат меток по X |
| `y_format` | `user.short` · `raw` · `truncate.22` | формат меток по Y |
| `color_scale` | `heat` · `mono` | палитра ячеек и градиента легенды |

`user.short` — часть после `\`, обрезка до 22 символов. `date.short` — `dd.MM`.

## Легенда (отдельный блок карточки)

```text
card "№2 …" {
  diagram heatmap { … }
  legend {
    min = "мин. разных ПО"
    max = "макс. {max}"
  }
  datasource …
}
```

- Блок **`legend`** — на уровне **card**, не внутри `diagram` (как `place`, `bind`).
- `min` / `max` / `title` — строки; в тексте допустимы плейсхолдеры `{min}` и `{max}` (min/max
  значения матрицы).
- Host рисует легенду **под сеткой heatmap**, отдельным flex-блоком с градиентной полосой
  (`data-color-scale` из `color_scale`).

## Поправка (предложена, не принята)

Решение `language/card/display-vocabulary-no-as` (черновик) предлагает:

- **`as "Label"` deprecated** → `{key}_label` / `label =` на блоках фильтров.
- **`card id as "Title"`** → `card id { title = "…" }`.
- IR: предпочесть `x_label` над `x_as`; один релиз — алиас для миграции.

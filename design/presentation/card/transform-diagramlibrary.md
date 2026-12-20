---
type: ADR
schema_version: 2
title: "`presentation`, `transform` и `@diagramlibrary`"
description: >-
  На уровне card привязка данных, chrome рендерера и top-N серий разнесены по своим блокам, а
  повторы — в именованные пресеты TOML-библиотеки, подключаемой директивой `@diagramlibrary`.
status: accepted
implementation: >-
  Состояние на сегодня. Реализовано: `SpecLibraryLoader` читает TOML библиотеки (секции
  `presentation`, `transform.series`, `diagram`, с тех пор добавлены `card`, `palette`); путь
  задаётся свойством `diagramlibrary = "…"` блока `configuration` (`DocumentProjector`;
  файловая директива `@diagramlibrary "…"` только считывается ридером как устаревшая форма).
  Демо разрешает пресеты через импорт: юниты `module presentation <id>` и `module diagram <id>`
  сливаются в библиотеку в `SpecLibraryComposer.Load` (`language/document/import-namespaces`).
  Слияние — в `CardChromeResolver` (презентация диаграммы и таблицы, высота matrix,
  `transform series`) и `CardDiagramResolver`; тесты — `CardChromeResolver_merges_library_presets`
  (ChartRuntimeTests), `SpecLibrary_loads_presentation_and_transform_sections`,
  `SpecLibrary_loads_diagram_presets` (SpecModulesTests). Legacy-свойства читаются из блока
  `diagram`: `legend`, `height`, `max_height`, `visible_rows`, `stacked`, `orientation`, `fill`,
  `y_max`, `value_axis_max` и другие (полный список — `ChartChromeProperties.Merge`; `max_series`
  читает `CardChromeResolver.ResolveSeriesTransform`). Демонстрационный файл библиотеки,
  названный в оригинале, в дереве отсутствует.
language: ru-RU
tags: [dashspec, adr, card]

dod:
  domain: presentation
  object: card
  decision: transform-diagramlibrary

boundaries:
  why: >-
    В `diagram line { x y series legend height max_series }` смешаны привязка данных, трансформация
    (top-N + Other) и chrome рендерера — ощущение «магии» (обсуждение v0.3).
  when: >-
    Применяется к уровням card: блоки `presentation` и `transform series`, библиотека
    `@diagramlibrary` с именованными пресетами. Не покрывает (non-goals v0.4): `presentation` /
    `transform` на уровне dashboard (глобальные defaults), `transform` кроме `series` (pivot,
    binning), валидацию library TOML против kind (line vs heatmap).
  where:
    include:
      - src/DashSpec.Execution.Core/Parsing/SpecLibraryLoader.cs
      - src/DashSpec.Execution.Runtime/SpecLibrary.cs
      - src/DashSpec.Execution.Runtime/CardChromeResolver.cs
      - src/DashSpec.Execution.Runtime/CardDiagramResolver.cs
      - src/DashSpec.Execution.Runtime/ChartPresentation.cs
      - src/DashSpec.Modeling.Parse/PropertySchemas.fs
      - tests/DashSpec.Core.Tests/ChartRuntimeTests.cs
      - tests/DashSpec.Core.Tests/SpecModulesTests.cs
    exclude: []

decision:
  what: >-
    Расслоение на уровне card: `diagram` — только mapping колонок (`x`, `y`, `series`, у heatmap
    `value`, …); `presentation` — chrome (`legend`, `height`, `stacked`); `transform series` —
    top-N серий (`max`, `other` — метка «Other»). Порядок слияния: пресет library → inline в
    блоке → legacy-свойства в `diagram` (deprecated) → defaults. Пресеты именованные: TOML
    библиотеки (путь — `diagramlibrary` в блоке `configuration`) и юниты
    `module presentation <id>` / `module diagram <id>`, подключаемые импортом
    (`language/document/import-namespaces`); ссылка — блок `presentation` с `use = <пресет>` или
    inline с override полей. Для heatmap `height` задаётся через `presentation`, не `diagram`;
    подписи legend шкалы (`legend { min max }`) остаются на card (language/diagram/column-as).
  trade_off: >-
    Legacy-свойства `legend`, `height`, `max_series`, `stacked` внутри `diagram` остаются в языке на
    время миграции: пока они парсятся, в `CardChromeResolver` держится запасной путь чтения chrome.

alternatives: []

invariants:
  - id: card-layers.diagram-is-binding-only
    rule: >-
      Блок `diagram` несёт только mapping колонок; chrome живёт в `presentation`, top-N серий — в
      `transform series`.
    enforcement: test
  - id: card-layers.merge-order
    rule: >-
      Порядок слияния: пресет library → inline в блоке → legacy-свойства в `diagram` (deprecated) →
      defaults.
    enforcement: test
  - id: card-layers.legacy-chrome-properties-deprecated
    rule: >-
      Свойства `legend`, `height`, `max_series`, `stacked` и другие chrome-свойства внутри
      `diagram` (полный список — `ChartChromeProperties.Merge`) — deprecated: пока парсятся как
      запасной путь, новыми не становятся.
    enforcement: manual
  - id: card-layers.presentation-properties-outside-kind-registry
    rule: >-
      Новые presentation-свойства живут в схеме `PropertySchemas.Presentation`, а не в registry
      вида диаграммы.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/charts/declared-presentation-properties
    kind: complements
  - target: language/diagram/kinds-registry
    kind: complements
  - target: language/diagram/column-as
    kind: complements
  - target: plugins/viz/render-plugins
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardChromeResolver.cs
        member: CardChromeResolver.ResolveChartPresentation
      role: enforces
      invariants:
        - card-layers.merge-order
        - card-layers.legacy-chrome-properties-deprecated
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardChromeResolver.cs
        member: CardChromeResolver.ResolveSeriesTransform
      role: enforces
      invariants: [card-layers.diagram-is-binding-only]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/Parsing/SpecLibraryLoader.cs
        member: SpecLibraryLoader
      role: enforces
      invariants: [card-layers.merge-order]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/PropertySchemas.fs
        member: PropertySchemas.presentation
      role: enforces
      invariants: [card-layers.presentation-properties-outside-kind-registry]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ChartRuntimeTests.cs
        member: CardChromeResolver_merges_library_presets
      role: enforces
      invariants: [card-layers.merge-order]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SpecModulesTests.cs
        member: SpecLibrary_loads_presentation_and_transform_sections
      role: enforces
      invariants: [card-layers.diagram-is-binding-only]
---

## Расслоение на уровне card

Примеры ниже — в синтаксисе на момент решения; действующая форма — см.
`language/card/structured-card-and-report-composition`. Сейчас: блоки карточки закрываются через
`end …`; строку карточка берёт из `data flow` или из карточного пресета (`use <card-preset>`),
ключа `datasource` в грамматике карточки нет.

```text
card peak as "Peak concurrent" {
  diagram line {
    x = usage_date
    y = peak_concurrent_proxy
    series = app_name
  }
  presentation { use = line_bottom_300 }
  transform series { use = top5 }
  datasource view demo.v_daily_peak_concurrent_proxy
}
```

| Блок | Ответственность |
|------|-----------------|
| **`diagram`** | Только mapping колонок (`x`, `y`, `series`, heatmap `value`, …) |
| **`presentation`** | Chrome: `legend`, `height`, `stacked` |
| **`transform series`** | Top-N серий: `max`, `other` (метка «Other») |

## `@diagramlibrary`

```text
@config "demo.toml"
@sqldialect tsql
@diagramlibrary "demo-diagram-library.toml"
```

Сейчас: путь библиотеки задаётся в блоке `configuration` — `diagramlibrary = "…"`
(`DocumentProjector.fs`; тесты `ChartRuntimeTests`), манифест — в блоке `runtime`
(`manifest = "…"`); файловые директивы `@config`, `@sqldialect`, `@diagramlibrary` ридер
считывает и пропускает (`TokenReader.SkipFileDirectives`; путь `@diagramlibrary` доступен как
`ConsumedDiagramLibraryPath`), тестами покрыта только форма с блоком `configuration`. Пресеты
приходят и импортом юнитов (`language/document/import-namespaces`).

TOML с именованными пресетами:

```toml
[presentation.line_bottom_300]
legend = "bottom"
height = "300"

[transform.series.top5]
max = 5
other = "Other"
```

Ссылка: блок `presentation` с `use = line_bottom_300` или inline + override полей. Сейчас
(тест `CardChromeResolver_merges_library_presets`, tests/DashSpec.Core.Tests/ChartRuntimeTests.cs):

```text
presentation
  use = line_bottom_300
end presentation

transform series
  use = top5
end transform
```

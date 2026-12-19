---
type: ADR
schema_version: 2
title: "Diagram library presets and viz render plugins"
description: >-
  Карточка может сослаться на полный пресет диаграммы из `@diagramlibrary` (kind + bindings +
  render + presentation + transform), а рендер задаётся viz-плагином, а не inline-кодом в спеке.
status: superseded
implementation: >-
  Заменено решением `presentation/render-stack/renderer-resolution` в части `render`; часть о
  пресетах действует и внедрена. Внедрено: `SpecLibraryLoader` читает секции `[diagram.<id>]`,
  `[presentation.<id>]`, `[transform.series.<id>]`
  (`src/DashSpec.Execution.Core/Parsing/SpecLibraryLoader.cs`), `CardDiagramResolver` накладывает
  пресет на карточку (`src/DashSpec.Execution.Runtime/CardDiagramResolver.cs`); тесты
  `SpecLibrary_loads_diagram_presets`, `CardDiagramResolver_merges_diagram_preset`
  (`tests/DashSpec.Core.Tests/SpecModulesTests.cs`). Часть о `render` код не выполняет: `render` в
  пресете `[diagram.<id>]` и в модуле `diagram` — ошибка разбора (`SpecLibraryLoader.ParseDiagramPreset`,
  `SpecLibrary.cs`; тест `A_diagram_preset_cannot_choose_a_renderer`), рендерер выбирает хост по
  семейству данных (`VizPluginRegistry.Resolve(family)`), а не диаграмма. Секций `[[viz.load]]` и id
  `chartjs`, `css-grid`, `table-html`, `scalar-html` в коде нет — рендереры подключаются плагинами
  (`viz_radzen`, `viz_echarts`, `input_form`, `input_preview`). Файла библиотеки диаграмм, названного
  в примерах, в дереве нет; демонстрационный отчёт — `samples/demo/demo-soak.ds`. Тестов на запрет
  `datasource` / `bind` / legend card в пресете и на допустимость явного kind нет — инварианты
  `render-plugins.datasource-bind-legend-stay-on-card` и `render-plugins.explicit-kind-still-allowed`
  проверяются вручную.
language: ru-RU
tags: [dashspec, adr, viz]

dod:
  domain: plugins
  object: viz
  decision: render-plugins

boundaries:
  why: >-
    `diagram <kind> { … }` задаёт привязку данных (registry + `DataFamily`), а `presentation` и
    `transform series` вынесены в отдельные блоки и пресеты `presentation.*` / `transform.series.*`
    (presentation/card/transform-diagramlibrary). На практике типовые карточки повторяют один и тот
    же «рецепт»: kind + bindings + render + presentation + transform. Хост жёстко рендерил: line /
    bar → Chart.js, heatmap → CSS grid. Inline `code = ...` в spec нежелателен (безопасность,
    версии).
  when: >-
    Применяется к карточкам, которые ссылаются на полный пресет диаграммы из подключённой
    `@diagramlibrary`, с необязательным override полей. Явный kind (`diagram line { … }` +
    `presentation` + `transform series`) остаётся допустимым для разовых карточек или когда
    библиотека не подключена. Не покрывает: `code = "..."` в `.dashspec`, hot reload viz bundle,
    глобальные `diagram` defaults на уровне dashboard.
  where:
    include:
      - src/DashSpec.Execution.Core/Parsing/SpecLibraryLoader.cs
      - src/DashSpec.Execution.Runtime/SpecLibrary.cs
      - src/DashSpec.Execution.Runtime/CardDiagramResolver.cs
      - src/DashSpec.Abstractions/Viz/IVizPlugin.cs
      - src/DashSpec.Composition/Plugins/VizPluginRegistry.cs
      - src/DashSpec.Viz/CardRenderResult.cs
      - tests/DashSpec.Core.Tests/SpecModulesTests.cs
    exclude: []

decision:
  what: >-
    Именованный рецепт в `@diagramlibrary`: при подключённой библиотеке карточка ссылается на
    полный пресет диаграммы (`diagram <id>`), опционально с override полей (merge поверх пресета).
    В `[diagram.<id>]` живут kind + bindings и `render` (plugin id); `presentation` /
    `transform.series` — ссылки на пресеты того же TOML; datasource / bind / legend card — только
    на card. Порядок слияния на card: пресет из library → inline в `diagram <id> { … }` →
    `presentation` / `transform series` на card (override ссылок из пресета) → legacy-свойства в
    `diagram` (deprecated). `render` резервирует plugin id из manifest (`[[viz.load]]`: id +
    assembly); до появления внешних DLL хост регистрирует built-in плагины в DI, а
    `VizPluginRegistry` учитывает `render` из resolved preset (host/host/solid-ports-viz-registry).
  trade_off: >-
    Внешние viz-плагины из DLL отложены: пока нет загрузчика, работают только встроенные рендереры,
    зарегистрированные в DI хоста.

alternatives: []

invariants:
  - id: render-plugins.recipe-is-full-diagram-preset
    rule: >-
      Карточка может сослаться на полный пресет `[diagram.<id>]`; inline-поля на card накладываются
      поверх пресета (merge).
    enforcement: test
  - id: render-plugins.datasource-bind-legend-stay-on-card
    rule: >-
      datasource, bind и legend card задаются только на card, не в пресете библиотеки.
    enforcement: manual
  - id: render-plugins.explicit-kind-still-allowed
    rule: >-
      Явный kind (`diagram line { … }` с блоками `presentation` и `transform series`) остаётся
      допустимым.
    enforcement: manual
  - id: render-plugins.render-is-plugin-id
    rule: >-
      Поле `render` пресета — plugin id, зарезервированный из manifest; до появления внешних DLL
      хост регистрирует built-in плагины в DI.
    enforcement: manual
  - id: render-plugins.no-inline-code-in-spec
    rule: >-
      Inline `code = "..."` в `.dashspec` не допускается.
    enforcement: manual

supersedes: []
superseded_by:
  - presentation/render-stack/renderer-resolution
depends_on: []
related:
  - target: data/connectors/as-plugins
    kind: complements
  - target: language/diagram/kinds-registry
    kind: complements
  - target: presentation/card/transform-diagramlibrary
    kind: extends
  - target: host/host/solid-ports-viz-registry
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/Parsing/SpecLibraryLoader.cs
        member: SpecLibraryLoader.ParseDiagramPreset
      role: enforces
      invariants:
        - render-plugins.recipe-is-full-diagram-preset
        - render-plugins.datasource-bind-legend-stay-on-card
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardDiagramResolver.cs
        member: CardDiagramResolver.Resolve
      role: enforces
      invariants: [render-plugins.recipe-is-full-diagram-preset]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SpecModulesTests.cs
        member: CardDiagramResolver_merges_diagram_preset
      role: enforces
      invariants: [render-plugins.recipe-is-full-diagram-preset]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SpecModulesTests.cs
        member: SpecLibrary_loads_diagram_presets
      role: enforces
      invariants: [render-plugins.recipe-is-full-diagram-preset]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/VizPluginRegistry.cs
        member: VizPluginRegistry.Resolve
      role: exception
      invariants: [render-plugins.render-is-plugin-id]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Viz/IVizPlugin.cs
        member: IVizPlugin
      role: subject
      invariants:
        - render-plugins.render-is-plugin-id
        - render-plugins.no-inline-code-in-spec
    - anchor:
        family: code
        file: src/DashSpec.Viz/CardRenderResult.cs
        member: CardRenderResult.RenderPluginId
      role: exception
      invariants: [render-plugins.render-is-plugin-id]
---

## Именованный рецепт в `@diagramlibrary`

Примеры ниже — в синтаксисе на момент решения; действующая форма — см.
`language/syntax/single-unit-file-type`.

При подключённой библиотеке карточка ссылается на **полный пресет диаграммы**:

```text
card peak as "Peak" {
  diagram demo_peak_concurrent_line
  datasource view demo.v_daily_peak_concurrent_proxy
}
```

Опциональный override полей (merge поверх пресета):

```text
diagram demo_peak_concurrent_line { y = other_metric }
```

TOML библиотеки:

```toml
[diagram.demo_peak_concurrent_line]
kind = "line"
render = "chartjs"
presentation = "line_bottom_300"
transform.series = "top5"
x = usage_date
y = peak_concurrent_proxy
series = app_name
```

| Слой | Где живёт |
|------|-----------|
| **kind + bindings** (`x`, `y`, `series`, `columns`, …) | `[diagram.<id>]` + override на card |
| **`render`** | `[diagram.<id>]` (plugin id; host default пока игнорирует) |
| **`presentation` / `transform.series`** | ссылки на `presentation.*` / `transform.series.*` в том же TOML |
| **datasource / bind / legend card** | только на card |

Сейчас: `render` в пресете `[diagram.<id>]` — ошибка разбора (`SpecLibraryLoader.ParseDiagramPreset`,
тест `A_diagram_preset_cannot_choose_a_renderer`); рендерер выбирает хост по семейству данных, автор
его не выбирает — `presentation/render-stack/renderer-resolution`. Строка про `render` в таблице —
на момент решения.

## Явный kind — по-прежнему допустим

```text
diagram line { x = … y = … }
presentation { use = line_bottom_300 }
transform series { use = top5 }
```

Для разовых карточек или когда библиотека не подключена.

## Viz-плагины (`render`) — следующий инкремент

`render` в `[diagram.<id>]` резервирует plugin id из manifest:

```toml
[[viz.load]]
id = "chartjs"
assembly = "DashSpec.Viz.ChartJs.dll"

[[viz.load]]
id = "css-grid"
assembly = "DashSpec.Viz.CssGrid.dll"
```

Сейчас: секции `[[viz.load]]` в коде нет, рендер по plugin id из пресета не выбирается. Рендереры
подключаются плагинами `viz_radzen`, `viz_echarts`, `input_form`, `input_preview` (`plugins/viz`,
`plugins/DashSpec.Plugin.Input`) по правилам `presentation/render-stack/renderer-resolution` и
`plugins/viz/vertical-viz-plugins`; Chart.js и css-grid удалены.

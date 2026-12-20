---
type: ADR
schema_version: 2
title: "Diagram kinds — registry вместо enum"
description: >-
  Вид диаграммы в спеке остаётся строковым kind в заголовке блока, а каждый kind описан один раз —
  записью в `DiagramKindRegistry`; потребители ветвятся по семейству данных, а не по enum.
status: accepted
implementation: >-
  Реализовано в F# (`DiagramKindRegistry`): двенадцать встроенных kinds (line, area, bar, pie,
  donut, doughnut, scatter, histogram, table, number, heatmap, gantt); `register` и
  `registerPluginKind` добавляют kinds от плагинов; enum вида диаграммы в дереве отсутствует.
  Запись `DiagramKindSpec` несёт `Id`, `DataFamily`, `Properties`, `RequiredRoles`,
  `SupportsTopLimit`, `AllowExtensionProperties`; `DataFamily` — строковый id семейства,
  объявленного в `DataFamilyRegistry` (`DataFamilyIds`: chart, table, scalar, matrix, gantt).
  Отступление от правила «ветвиться по семейству»: исполнитель и компилятор ветвятся и по имени
  вида — string-switch `DiagramBindings.SelectColumnRoles` / `IsCategoryChart` / `IsRadialChart`
  (вызовы в `QueryCompiler`, `ChartDataBuilder`, `RowTypeAnalyzer`); его снос запланирован
  решением `language/diagram/kind-catalog` и не внедрён. Тесты видов — `DiagramBlockTests.fs`,
  семейств — `DataFamilyTests.fs`.
language: ru-RU
tags: [dashspec, adr, diagram]

dod:
  domain: language
  object: diagram
  decision: kinds-registry

boundaries:
  why: >-
    Enum вида диаграммы (`Line`, `Bar`, `Table`, `Number`) заставлял при каждом новом виде править
    enum и парсер, разводить `switch` в ядре, хосте и компиляторе запросов и дублировать схему
    свойств (одна на все типы). Heatmap нужен для матричных отчётов (user × day, app × utilization)
    — это не «ещё один case», а отдельное семейство с другими обязательными полями (`x`, `y`,
    `value`). Коннекторы уже вынесены в плагины (data/connectors/as-plugins); viz-плагины —
    следующий шаг, и до них нужен декларативный registry в ядре.
  when: >-
    Применяется к блоку вида `<kind> … end <kind>` внутри `module diagram <id>` или на карточке и ко
    всему, что выбирает поведение по виду диаграммы: хост и компилятор смотрят на семейство данных.
    Не покрывает рендер вида — новый kind
    это запись в registry плюс builder и, при необходимости, UI/JS; и не требует правки registry
    для нового presentation-свойства (`tooltip_format`, `color_scale`, …) на `chart`, `bar`,
    `heatmap` — там меняются только spec и Host.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Diagram/**
      - src/DashSpec.Modeling.Parse/Diagram/DataFamilyRegistry.fs
      - src/DashSpec.Modeling.Parse/Diagram/DiagramParser.fs
      - src/DashSpec.Modeling.Parse/PropertySchemas.fs
      - src/DashSpec.Modeling.Parse/PropertyBlockParser.fs
      - src/DashSpec.Execution.Core/Parsing/SpecLibraryLoader.cs
      - tests/DashSpec.Modeling.Parse.Tests/DiagramBlockTests.fs
      - tests/DashSpec.Modeling.Parse.Tests/DataFamilyTests.fs
    exclude: []

decision:
  what: >-
    Каждый kind описывается один раз — записью `DiagramKindSpec` в `DiagramKindRegistry` с полями
    `Id`, `DataFamily` (id семейства данных из `DataFamilyRegistry` — для хоста и компилятора, без
    switch по каждому kind), `Properties` (допустимые свойства блока), `RequiredRoles` (роли, без
    которых вид не рендерится), `SupportsTopLimit` (`filter top` на карточке) и
    `AllowExtensionProperties`. Парсер: `DiagramKindRegistry`
    резолвит kind → схема → `PropertyBlockParser`. Enum вида диаграммы удаляется; ломает только
    C# API хоста и тестов, не `.dashspec`. Heatmap: spec + registry + валидация — сразу; рендер —
    matrix payload (`xLabels`, `yLabels`, `cells[][]`) и JS; запрос — тот же
    `SELECT x, y, value …`, компилятор не меняется.
  trade_off: >-
    Registry снимает правку enum, парсера и switch'ей, но новый kind — это запись плюс builder и,
    при необходимости, UI/JS. Удаление enum ломает C# API хоста и тестов (не `.dashspec`).

alternatives:
  - id: extend-enum
    option: Расширять enum.
    why: >-
      Линейный рост switch; heatmap ≠ line.
  - id: free-string-without-registry
    option: Свободный string без registry.
    why: >-
      Опечатки (`heamap`), нет проверки `x` / `y` / `value`.
  - id: viz-plugins-from-v0-2
    option: Viz-плагины с v0.2.
    why: >-
      Тяжелее loader + JS bundle; registry закрывает 90 %.
  - id: type-property-inside-block
    option: "`diagram { type = heatmap … }`"
    why: >-
      Лишний уровень; kind в заголовке блока читаемее.

invariants:
  - id: diagram-kinds.kind-is-string-in-header
    rule: >-
      В спеке вид диаграммы — строковый kind в заголовке блока (`<kind> … end <kind>` внутри
      `module diagram <id>` или `diagram <kind> … end <kind>` на карточке); при добавлении вида
      синтаксис не меняется.
    enforcement: test
  - id: diagram-kinds.one-record-per-kind
    rule: >-
      Каждый kind описан одной записью registry (id, семейство данных, допустимые свойства,
      поддержка top-limit); enum вида диаграммы не заводится.
    enforcement: manual
  - id: diagram-kinds.consumers-branch-by-data-family
    rule: >-
      Хост и компилятор смотрят на семейство данных (`DataFamily`), а не на enum всех видов.
    enforcement: manual
  - id: diagram-kinds.presentation-properties-outside-registry
    rule: >-
      Новое presentation-свойство на `chart`, `bar`, `heatmap` меняет только spec и Host; registry
      не трогается (`AllowExtensionProperties`).
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/charts/declared-presentation-properties
    kind: complements
  - target: data/connectors/as-plugins
    kind: complements
  - target: language/diagram/kind-catalog
    kind: complements
  - target: language/diagram/data-families-by-plugins
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Diagram/DiagramKindRegistry.fs
        member: DiagramKindRegistry.tryResolve
      role: enforces
      invariants:
        - diagram-kinds.one-record-per-kind
        - diagram-kinds.consumers-branch-by-data-family
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Diagram/DiagramKindRegistry.fs
        member: DiagramKindRegistry.allowExtensionProperties
      role: enforces
      invariants: [diagram-kinds.presentation-properties-outside-registry]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Diagram/DataFamilyRegistry.fs
        member: DataFamilyIds
      role: subject
      invariants: [diagram-kinds.consumers-branch-by-data-family]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Diagram/DiagramParser.fs
        member: DiagramParser.parseAfterKindIdent
      role: enforces
      invariants: [diagram-kinds.kind-is-string-in-header]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DiagramBlockTests.fs
        member: "a diagram block reads bindings, aliases, scalars and comments from the tree"
      role: enforces
      invariants:
        - diagram-kinds.kind-is-string-in-header
        - diagram-kinds.presentation-properties-outside-registry
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DataFamilyTests.fs
        member: "the five builtin families are declared through the same registry"
      role: enforces
      invariants: [diagram-kinds.one-record-per-kind]
---

**Устарело в плане:** удаление string-switch в `DiagramBindings` ждёт решения `language/diagram/kind-catalog`, которое не внедрено.

## Синтаксис — строковый kind (как в DSL)

```text
module diagram demo_peak_apps_heatmap
namespace Demo.Diagrams

    heatmap
    x = usage_date as "Day"
    y = user_id as "User"
    value = peak_concurrent_apps as "Apps"

    end heatmap
```

Блок вида — `<kind> … end <kind>` внутри `module diagram <id>` (образец —
`samples/demo/diagrams/peak-apps-heatmap.ds`); на карточке тот же блок пишут как
`diagram <kind> … end <kind>` (тесты `DiagramBlockTests.fs`).

## Поля записи kind в `DiagramKindRegistry`

Каждый kind описывается один раз:

| Поле | Смысл |
|------|--------|
| `Id` | `line`, `area`, `bar`, `pie`, `donut`, `doughnut`, `scatter`, `histogram`, `table`, `number`, `heatmap`, `gantt` |
| `DataFamily` | строковый id семейства из `DataFamilyRegistry` — `chart`, `table`, `scalar`, `matrix`, `gantt`; для host/compiler без switch по каждому kind |
| `Properties` | допустимые свойства блока (как `PropertySchemas.filterDate`) |
| `RequiredRoles` | роли, без которых вид не рендерится (`x`, `y` у chart-видов; `x`, `y`, `value` у heatmap; `y`, `from`, `to` у gantt; пусто у table) |
| `SupportsTopLimit` | `filter top` на карточке |
| `AllowExtensionProperties` | разрешены ли свойства вне схемы (у `table` и `number` — нет) |

Host и compiler смотрят на **`DataFamily`**, не на enum всех будущих chart-типов. Сейчас:
помимо семейства, `DiagramBindings` ветвится по имени вида (`SelectColumnRoles`, `IsCategoryChart`,
`IsRadialChart`); удаление этого switch — план `language/diagram/kind-catalog`.

---
type: ADR
schema_version: 2
title: "Слот подробностей занимает высоту карточки, таблица берёт строки по высоте, диаграмма может стоять в фиксированной рамке"
description: >-
  Слот с ролью стоит рядом с основным на всю высоту ряда; таблица в нём показывает столько строк,
  сколько помещается, и пагинация исчезает, когда помещаются все; зритель может задать диаграмме
  ширину вместо растяжения, и вне заданной ширины появляется прокрутка.
status: draft
implementation: >-
  Внедрено, без тестов на пункты 1-3. Свойство зрителя `width` (целое 1-500) объявлено для
  семейств `chart` и `heatmap` (`ViewerPresentationBuiltinPlugin`), накладывается слоем зрителя
  (`ViewerPreferences.Apply` -> `ViewerCardOverlay`); обычная диаграмма считает его в категориях и
  стоит в заданной ширине с прокруткой (`ChartHeightStyle.Resolve`), тепловая карта - в клетках,
  тоже с прокруткой (`MatrixEChartsCardViz`). Таблица в слоте с ролью без явного `page_size`
  берёт размер страницы из измеренной высоты слота: `TypedTableGrid` вызывает
  `dashSpecFitTableRows` (`table-fit.js`), число строк идёт в `PageSize`, пагинатор не рисуется,
  если все строки помещаются (`FitHeight` -> `ShowPager`). Слот с ролью остаётся справа и
  одной высоты с соседом (проверено на экране, 973/973 px); отдельного правила `align-self: stretch`
  в стилях нет, высота получается от flex-раскладки ряда. Нет: тестов на `FitHeight`, на высоту
  слота и на то, что ширина не трогает данные карточки. Тесты: `ChartWidthTests`,
  `ViewerDeclarationsAreAppliedTests` (`Core_offers_the_settings_its_renderers_apply`).
language: ru-RU
tags: [dashspec, adr, presentation, viewer, layout]

dod:
  domain: presentation
  object: layout
  decision: slot-fill-and-fixed-frame

boundaries:
  why: >-
    Сейчас слот подробностей занимает высоту своего содержимого и при пустом состоянии уходит под
    диаграмму; таблица в нём режется фиксированными 420 px и страницами по 15 строк, хотя рядом с
    высокой картой свободного места много. Растяжение диаграммы (`stretch_mode`) задаёт только автор.
  when: >-
    Применяется при отображении карточек с несколькими слотами в одном ряду и к диаграммам, у
    которых зритель выбрал рамку. Данные, потоки и привязки не затрагиваются.
  where:
    include:
      - src/DashSpec.Surface.Blazor/Components/Dashboard/**
      - src/DashSpec.Execution.Runtime/VizStretch.cs
      - src/DashSpec.Execution.Runtime/TablePresentation.cs
      - src/DashSpec.Composition/Plugins/Builtins/ViewerPresentationBuiltinPlugin.cs
      - plugins/stack/DashSpec.Stack.Radzen/wwwroot/css/parts/**
      - plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/TypedTableGrid.razor*
    exclude:
      - connectors/**

decision:
  what: >-
    1. Слоты одного ряда карточки не переносятся друг под друга на широком экране: слот с ролью
    остаётся справа, даже когда пуст (показывает своё пустое состояние). Перенос остаётся только
    для узкого экрана.
    2. Слот с ролью растягивается на высоту ряда (`align-self: stretch`), его содержимое получает
    эту высоту, а не 420 px.
    3. Таблица в слоте с ролью имеет размер страницы `auto`: число строк = высота слота / высота
    строки; пагинатор не рисуется, когда помещаются все строки. Явный `page_size` автора или зрителя
    сильнее `auto`.
    4. Ширина диаграммы — свойство зрителя width (целое): у обычных диаграмм оно считается в
    категориях, у тепловой карты — в клетках (как visible_rows). Если задана ширина, диаграмма
    не растягивается, стоит в заданной ширине, а при нехватке места получает полосы прокрутки.
    В настройках зрителя пиксельной высоты нет. Подписи и единицы — в module texts
    (<вид>.<свойство> и <вид>.<свойство>.unit), хранение — cookie слоя по виду диаграммы.
  trade_off: >-
    `auto` зависит от измеренной высоты в браузере, поэтому размер страницы приходит из компонента,
    а не из спецификации. Единица зависит от вида диаграммы (пиксели или клетки), а не одна на все:
    у обычной диаграммы клеток нет.
    требует единицы клетки для каждого вида (у тепловой карты это `cell_size`, у остальных диаграмм 20 px).

alternatives:
  - id: fixed-drill-width-only
    option: Оставить высоту содержимого, менять только ширину слота.
    why: >-
      Рядом с высокой картой остаётся пустое место, а таблица делится на страницы без нужды.
  - id: frame-in-pixels
    option: Задавать рамку диаграммы в пикселях.
    why: >-
      Пиксели зависят от экрана и масштаба; решение по высоте/ширине зрителя уже принято в клетках.

invariants:
  - id: slot-fill.role-slot-stays-in-row
    rule: >-
      На широком экране слот с ролью и основной слот одного ряда доски стоят рядом при любом
      состоянии слота, включая пустое.
    enforcement: manual
  - id: slot-fill.auto-page-fits-height
    rule: >-
      Размер страницы `auto` даёт число строк, помещающихся в высоту слота, и пагинатор не
      показывается, если все строки помещаются.
    enforcement: manual
  - id: slot-fill.frame-presentation-only
    rule: >-
      Ширина меняет размер и прокрутку диаграммы и не затрагивает данные карточки.
    enforcement: manual
  - id: slot-fill.frame-applied-where-declared
    rule: >-
      `width` объявляется только для видов, чей рендерер её применяет.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
implementation_after:
  - presentation/layout/slot-position-by-viewer
related:
  - target: presentation/layout/slot-position-by-viewer
    kind: extends

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/Builtins/ViewerPresentationBuiltinPlugin.cs
        member: ViewerPresentationBuiltinPlugin.RegisterContributors
      role: enforces
      invariants: [slot-fill.frame-applied-where-declared]
    - anchor:
        family: code
        file: src/DashSpec.Viz/ChartHeightStyle.cs
        member: ChartHeightStyle.Resolve
      role: enforces
      invariants: [slot-fill.frame-presentation-only]
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/TypedTableGrid.razor.cs
        member: ShowPager
      role: subject
      invariants: [slot-fill.auto-page-fits-height]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/ViewerDeclarationsAreAppliedTests.cs
        member: Core_offers_the_settings_its_renderers_apply
      role: enforces
      invariants: [slot-fill.frame-applied-where-declared]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ChartWidthTests.cs
        member: A_chart_width_in_categories_is_read
      role: enforces
      invariants: [slot-fill.frame-applied-where-declared]
---

## Слот подробностей и ширина диаграммы

```text
широкий экран                           width = 25 клеток
┌───────────────────────┬─────────┐    ┌──────────────┐
│ heatmap               │ drill   │    │ диаграмма    │▒  полоса прокрутки,
│                       │ ┌─────┐ │    │ 25 × 15      │▒  если не помещается
│                       │ │строк│ │    └──────────────┘
│                       │ │ по  │ │
│                       │ │высоте│ │
└───────────────────────┴─────────┘
drill растянут на высоту ряда; страниц нет, если строки помещаются
```

**Изменено по коду (отдельного решения нет).** Было: ширина диаграммы — то же свойство `width`,
что и высота `height`; у обычных диаграмм пиксели, у тепловой карты клетки; высота — прежняя
`height`, у тепловой карты её задаёт `visible_rows`. Стало: свойство зрителя `width` (целое 1–500)
объявлено для семейств `chart` и `heatmap` (`ViewerPresentationBuiltinPlugin`); обычная диаграмма
считает его в категориях (`ChartPresentation.WidthCategories`, ширина «категории × 48 px» в
`ChartHeightStyle.Resolve`), тепловая карта — в клетках (`MatrixEChartsCardViz`); в обоих случаях
`max-width: 100%` и `overflow: auto`. В настройках зрителя пиксельной высоты нет, высоту тепловой
карты задаёт `visible_rows`.

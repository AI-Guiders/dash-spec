---
type: ADR
schema_version: 2
title: "One family, one renderer; a kind nobody draws does not exist; SelfMade and Chart.js are removed"
description: >-
  Рендерер объявляет семейства, которые рисует (`IVizPlugin.Families`); на семейство один рендерер,
  повтор — ошибка при старте. Стек отдаёт контролы, темы и стили, но рендереры не маршрутизирует.
  Вид диаграммы, который не рисует ни один рендерер, из языка удаляется. Свойство `render` на
  диаграмме, которое ничего не выбирает, запрещается. Стек SelfMade, Chart.js и нужные только им
  рендереры удалены.
status: accepted
implementation: >-
  Внедрено. Реестр `VizPluginRegistry`: семейство → рендерер, повтор — ошибка при создании,
  неизвестное семейство — ошибка со списком объявленных. Семейства объявляют рендереры:
  `DashSpec.Plugin.Viz.Radzen` — `chart`, `table`, `gantt`, `scalar`; `DashSpec.Plugin.Viz.ECharts` —
  `matrix`; плагин `Input` — `form` и `preview`. Проектов `DashSpec.Stack.SelfMade` и Chart.js в
  решении нет (в `plugins/stack` только `DashSpec.Stack.Radzen`); виды `boxplot`, `box`, `treemap`,
  `gauge`, `windrose`, `wind_rose`, `sparkline` из языка удалены. `render` на диаграмме и в пресете —
  ошибка разбора (`SpecLibraryLoader`, `SpecLibrary`); неизвестное `render =` в модуле host — ошибка
  (`RenderStackChoice`). Тесты: `RendererResolutionTests`, `SpecModulesTests`
  (`A_diagram_preset_cannot_choose_a_renderer`, `A_kind_no_renderer_draws_is_not_a_kind`).
  Не найдено: тест на `render` в модуле диаграммы (ветка в `SpecLibrary`), тест на отсутствие
  SelfMade и Chart.js. `RenderPluginId` есть только в результате отдачи карточки
  (`CardRenderResult`, `CardSlotRenderResult`) — это идентификатор, выбранный реестром; в
  `ResolvedCardView` его нет.
language: ru-RU
tags: [dashspec, adr, presentation, plugins, rendering]

dod:
  domain: presentation
  object: render-stack
  decision: renderer-resolution

boundaries:
  why: >-
    Факт «что рисует рендерер» лежал в четырёх местах: `IVizPlugin.DataFamily`, закрытая таблица
    `VizPluginRegistry.BuiltInDefaults` и `FamilyPlugins` двух стеков. Копии расходились, а новое
    семейство (`form` плагина `Input`) не могло добавить себя, не правя чужой код. Плагин вертикален:
    он знает всё про свою отрисовку, а стек отвечает только на вопрос «какой контрол для этой роли».
    После удаления Chart.js виды `boxplot`, `box`, `treemap`, `gauge`, `windrose`, `wind_rose` и
    `sparkline` остались зарегистрированными, хотя Radzen их не рисует: они молча падали в ветку
    «линия». Свойство `render` на диаграмме разбирается и сохраняется, но выбор рендерера его не
    читает; оно противоречит `presentation/render-stack/stack-choice-and-theme-token` (автор рендерер не выбирает).
  when: >-
    Применяется при выборе рендерера карточки, при объявлении рендерера и при регистрации вида
    диаграммы. Выбор стека не меняется: стек задаёт хост (`render =` в модуле host).
  where:
    include:
      - src/DashSpec.Abstractions/Viz/**
      - src/DashSpec.Composition/Plugins/VizPluginRegistry.cs
      - src/DashSpec.Modeling.Parse/Diagram/**
      - src/DashSpec.Execution.Core/Parsing/SpecLibraryLoader.cs
      - plugins/stack/**
      - plugins/viz/**
    exclude:
      - connectors/**

decision:
  what: >-
    1. Рендерер объявляет `Families` — семейства, которые он рисует. Radzen: `chart`, `table`,
    `gantt`, `scalar`; ECharts: `matrix`; плагин `Input`: рендерер формы — `form`, рендерер
    предпросмотра — `preview`.
    2. `VizPluginRegistry.Resolve(family)` — словарь «семейство → рендерер». Семейство, объявленное
    двумя рендерерами, — ошибка при создании реестра (старт хоста), не при отрисовке карточки.
    Семейство, которого не объявил никто, — ошибка со списком объявленных.
    3. `IRenderStack` отдаёт имя, темы, стили и контролы по ролям. Таблиц маршрутизации нет.
    Закрытой таблицы рендереров по умолчанию и тихого запасного рендерера (`DS0582`) нет.
    4. Стек SelfMade и Chart.js (рендерер, `charts.js`, библиотека, стили) удалены вместе с
    рендерерами, нужными только им, и рендерером `matrix-canvas`: у семейства `matrix` один вид
    (`heatmap`), его рисует ECharts. Стек по умолчанию — `radzen`.
    5. Вид диаграммы существует, только если его рисует рендерер. `boxplot`, `box`, `treemap`,
    `gauge`, `windrose`, `wind_rose`, `sparkline` удалены из языка вместе со сборщиками данных,
    полями данных, стандартными пресетами и примерами; отчёт с таким видом получает ошибку разбора
    «неизвестный вид» со списком известных. Вид, который принесёт плагин, объявляется тем же путём,
    что и сегодня (`DiagramKindContributorDescriptor`).
    6. Свойство `render` на диаграмме и в пресете диаграммы — ошибка разбора: рендерер выбирает
    хост, не диаграмма. `ResolvedCardView.RenderPluginId` удаляется. Рендерер карточки выбирает
    реестр (`VizPluginRegistry.Resolve`); выбранный идентификатор доходит до `CardVizHost` в
    `CardRenderResult.RenderPluginId` (`host/host/solid-ports-viz-registry`).
    7. Неизвестное значение `render =` в модуле host — ошибка старта со списком стеков, а не молчаливый
    выбор первого.
  trade_off: >-
    Удаление необратимо для тех, кто использовал SelfMade, Chart.js и перечисленные виды: отчёты с
    ними получат ошибку разбора. Рабочие отчёты этих видов не используют (проверено). Если такой вид
    понадобится, его рисует плагин для Radzen или ECharts, вторая библиотека графиков не возвращается.
    Новое семейство добавляется только объявлением рендерера; строки в стек добавлять не нужно.

alternatives:
  - id: stack-routes-renderers
    option: Стек перечисляет «семейство → рендерер» и делегирования гостям.
    why: >-
      Плагин с новым семейством вынужден править стек; плагин перестаёт быть вертикальным.
      Делегирования в итоге оказались нужны только матрице, у которой один вид и один рендерер.
  - id: host-renderer-with-priority
    option: Хозяин стека, делегирования по виду и семейству, порядок приоритетов.
    why: >-
      Лишние понятия ради случая, которого нет. При «одно семейство — один рендерер» приоритеты не
      нужны, а конфликт находится при старте.
  - id: all-kinds-from-plugins
    option: Убрать закрытый список видов из ядра, брать виды только из объявлений рендереров.
    why: >-
      Разбор, Core и CLI работают без плагинов и без списка видов не соберутся; семейства данных так
      же встроены в язык. Достаточно удалить виды, которых никто не рисует.
  - id: chartjs-as-guest-plugin
    option: Вынести Chart.js в отдельный плагин для `boxplot`, `treemap`, `gauge`.
    why: Эти виды не используются; плагин поддерживал бы код ради отчётов, которых нет.
  - id: keep-render-on-diagram
    option: Оставить `render` на диаграмме и начать его читать.
    why: >-
      Возвращает автору выбор рендерера, который `presentation/render-stack/stack-choice-and-theme-token` отдал хосту.

invariants:
  - id: renderers.one-family-one-renderer
    rule: >-
      Семейство объявляет ровно один рендерер; повтор даёт ошибку при создании реестра, семейство
      без рендерера даёт ошибку со списком объявленных.
    enforcement: test
  - id: renderers.stack-does-not-route
    rule: >-
      В `IRenderStack` нет таблиц «семейство → рендерер» и «вид → рендерер»; в реестре нет таблицы
      рендереров по умолчанию и тихого запасного варианта.
    enforcement: test
  - id: renderers.every-kind-is-drawn
    rule: >-
      Каждый вид языка рисует рендерер; вид без рендерера не регистрируется.
    enforcement: test
  - id: renderers.no-render-on-diagram
    rule: >-
      `render` в диаграмме и в пресете диаграммы — ошибка разбора; `ResolvedCardView` не несёт
      идентификатор рендерера — в результат отдачи карточки его ставит реестр
      (`CardRenderResult.RenderPluginId`, `host/host/solid-ports-viz-registry`).
    enforcement: test
  - id: renderers.no-selfmade-no-chartjs
    rule: >-
      В решении нет проекта `DashSpec.Stack.SelfMade`, значения `selfmade` в грамматике `render =`,
      рендерера и библиотеки Chart.js.
    enforcement: manual

supersedes:
  - plugins/viz/render-plugins
  - presentation/charts/recipes-coords-channels
superseded_by: []
depends_on:
  - target: language/diagram/data-families-by-plugins
related:
  - target: presentation/render-stack/stack-choice-and-theme-token
    kind: extends
  - target: plugins/input/input-module
    kind: complements
  - target: host/host/solid-ports-viz-registry
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/VizPluginRegistry.cs
        member: VizPluginRegistry
      role: enforces
      invariants: [renderers.one-family-one-renderer, renderers.stack-does-not-route]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Viz/IVizPlugin.cs
        member: IVizPlugin
      role: subject
      invariants: [renderers.one-family-one-renderer]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/Parsing/SpecLibraryLoader.cs
        member: SpecLibraryLoader
      role: enforces
      invariants: [renderers.no-render-on-diagram]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/RendererResolutionTests.cs
        member: A_family_declared_twice_fails_at_start
      role: enforces
      invariants: [renderers.one-family-one-renderer]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/RendererResolutionTests.cs
        member: A_family_nobody_declares_is_an_error_listing_what_is_declared
      role: enforces
      invariants: [renderers.one-family-one-renderer]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/RendererResolutionTests.cs
        member: The_stack_does_not_route_renderers
      role: enforces
      invariants: [renderers.stack-does-not-route]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SpecModulesTests.cs
        member: A_kind_no_renderer_draws_is_not_a_kind
      role: enforces
      invariants: [renderers.every-kind-is-drawn]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SpecModulesTests.cs
        member: A_diagram_preset_cannot_choose_a_renderer
      role: enforces
      invariants: [renderers.no-render-on-diagram]
---

## Схема

```
рендерер ── объявляет ──► Families     radzen: chart table gantt scalar
                                       echarts: matrix
                                       input-form: form

Resolve(family) ──► рендерер, объявивший семейство
                    нет такого      ──► ошибка со списком объявленных
                    объявили двое   ──► ошибка при старте

стек ── имя, темы, стили, контролы по ролям   (маршрутизации нет)

вид диаграммы ──► есть, только если его рисует рендерер
render на диаграмме ──► ошибка разбора (рендерер выбирает хост)
```

Сейчас: плагин `Input` объявляет ещё семейство `preview` (`PreviewFamily`); идентификатор
рендерера для `CardVizHost` ставит реестр в `CardRenderResult.RenderPluginId`
(`host/host/solid-ports-viz-registry`).

Порядок работ: реестр и объявления рендереров (сделано) → удаление видов без рендерера → ошибка
разбора для `render` на диаграмме и правка `samples` → ошибка для неизвестного `render =` в модуле host.

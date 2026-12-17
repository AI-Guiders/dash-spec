---
type: ADR
schema_version: 2
title: "Renderer owns its families; the stack names the owner; SelfMade stack is removed, Chart.js becomes its own guest plugin"
description: >-
  Какие семейства рисует рендерер, объявляет сам рендерер (`IVizPlugin.Families`). Стек называет
  рендерер-хозяина и перечисляет только делегирования гостям. Закрытые таблицы
  `VizPluginRegistry.BuiltInDefaults` и `FamilyPlugins` обоих стеков уходят. Стек SelfMade и
  рендереры только для него удаляются; Chart.js выносится в отдельный плагин-гость; единственный стек — Radzen.
status: proposed
language: ru-RU
tags: [dashspec, adr, presentation, plugins, rendering]

dod:
  domain: dash
  object: presentation
  decision: renderer-resolution

boundaries:
  why: >-
    Факт «какой рендерер рисует семейство» записан в четырёх местах: `IVizPlugin.DataFamily` у
    каждого рендерера, закрытая таблица `BuiltInDefaults` в `VizPluginRegistry`, `FamilyPlugins`
    стека Radzen и `FamilyPlugins` стека SelfMade. Копии расходятся: рендерер Radzen объявляет
    `DataFamily => "chart"`, а фактически рисует `chart`, `table`, `gantt` и `scalar`; запасной
    рендерер `matrix` в таблице один, хотя рендереров этого семейства четыре. Новое семейство
    (`form` плагина `Input`) не может добавить себя ни в таблицу реестра, ни в стеки, не правя их
    код. Стек SelfMade в проде не используется; он тянет за собой 13 файлов стилей (275 КБ),
    рендереры `TableHtml`, `ScalarHtml`, `GanttHtml`, `GanttTimeline`, `CssGrid`, которых не
    использует ни Radzen, ни ECharts, и вторую копию списков маршрутизации. Библиотека Chart.js
    лежит внутри проекта стека (`plugins/stack/DashSpec.Stack.SelfMade/wwwroot/lib/chartjs`), хотя
    принадлежит рендереру `ChartJs`, а сам рендерер лежит в `DashSpec.Plugin.Viz.Builtins` рядом с
    кодом, который делят Radzen и ECharts.
  when: >-
    Применяется при выборе рендерера карточки (`VizPluginRegistry.Resolve`) и при объявлении
    рендерера или стека. Не меняет выбор стека: стек по-прежнему задаёт хост (`render =` в модуле
    host), автор отчёта рендерер не выбирает (DASHSPEC-ADR-0112).
  where:
    include:
      - src/DashSpec.Abstractions/Viz/**
      - src/DashSpec.Composition/Plugins/VizPluginRegistry.cs
      - plugins/stack/**
      - plugins/viz/**
      - src/DashSpec.Host/Configuration/**
    exclude:
      - connectors/**

decision:
  what: >-
    1. Рендерер объявляет `Families: IReadOnlyList<string>` — семейства, которые он умеет рисовать
    (вместо одного `DataFamily`). Рендерер Radzen: `chart`, `table`, `gantt`, `scalar`; рендерер
    формы плагина `Input`: `form`. Это единственное место, где записано, что рендерер рисует.
    2. Стек называет `Renderer` — id рендерера-хозяина — и перечисляет только делегирования:
    `KindPlugins` (вид → гость, как сегодня `heatmap` → ECharts) и `FamilyPlugins` (семейство →
    гость, как сегодня `matrix` → `matrix-canvas`). Стек не перечисляет семейства, которые рисует
    хозяин.
    3. Порядок выбора: делегирование по виду; делегирование по семейству; хозяин, если он объявил
    семейство; иначе плагин, объявивший семейство, если он один; иначе ошибка со списком
    объявленного. Выбор «по первому» не существует: два кандидата на последнем шаге — ошибка
    конфигурации, которая находится при старте хоста, а не при отрисовке карточки.
    4. Рендерер, названный стеком, но отсутствующий в сборке, — ошибка при старте со списком
    плагинов сборки. Запасного рендерера и предупреждения `DS0582` нет.
    5. `BuiltInDefaults` и `FamilyPlugins` стеков в виде полных таблиц удаляются.
    6. Стек SelfMade удаляется: проект `DashSpec.Stack.SelfMade` и его стили. Рендереры, нужные
    только ему (`TableHtml`, `ScalarHtml`, `GanttHtml`, `GanttTimeline`, `CssGrid`), удаляются с
    ним. Рендерер `ChartJs` выносится в отдельный плагин `DashSpec.Plugin.Viz.ChartJs` рядом с
    `Viz.ECharts` и `Viz.Radzen`: в него переезжают `ChartJsCardViz`, `ChartCanvas`, `charts.js`,
    библиотека Chart.js с плагином boxplot (из проекта стека) и стили `.chart-wrap*` (из стилей
    стека). Стек Radzen делегирует ему виды, для которых у Radzen нет ветки (`boxplot`, `box`,
    `treemap`, `gauge`), через `KindPlugins`, так же как `heatmap` делегирован ECharts. В Builtins
    остаётся то, что делят Radzen и ECharts (`MatrixCanvas`, `HeatmapView`, панель подписей
    матрицы, `CardVizHost`). Стек по умолчанию — `radzen`; значение `selfmade` в грамматике
    `render =` удаляется.
  trade_off: >-
    Удаление SelfMade необратимо для тех, кто его использует. Рендерер Radzen рисует вид только,
    если для него есть ветка в `RadzenCardViz`; для `boxplot`, `treemap`, `gauge`, `windrose`
    ветки нет, они попадают в `default` и рисуются как линия. Первые три отдаются гостю `ChartJs`.
    `windrose` (и `wind_rose`) не рисует ни Radzen, ни Chart.js: ветки нет в `charts.js`, то есть
    сегодня он рисуется неверно в любом стеке. Он либо получает ветку, либо снимается с поддержки
    с ошибкой разбора; решение принимается по каталогу отчётов, а не по этому ADR. Хост без
    `render =` переходит со SelfMade на Radzen: смена поведения по умолчанию.

alternatives:
  - id: derive-owner-from-single-family
    option: Оставить `DataFamily` как есть и выводить запасной рендерер по нему.
    why: >-
      Поле неверно для Radzen (объявляет только `chart`) и неоднозначно для `matrix` (четыре
      рендерера). Вывод по нему дал бы неверный ответ молча.
  - id: plugin-writes-into-stack
    option: Плагин `Input` регистрирует маршрут `form` внутри каждого стека.
    why: >-
      Плагин узнаёт имена стеков и зависит от их числа; новый стек требует правки каждого плагина.
      Факт «что рисует рендерер» должен лежать у рендерера, а не у стека.
  - id: keep-soft-fallback
    option: Оставить запасной рендерер и предупреждение `DS0582`.
    why: >-
      Ошибка конфигурации хоста (плагин не положили в сборку) превращается в отличающуюся
      картинку и строку лога. После перехода на единственный стек запасному рендереру нечем быть.
  - id: keep-selfmade
    option: Оставить SelfMade как второй стек.
    why: >-
      Не используется в проде; удваивает поверхность (стили, маршрутизация, тесты) и держит
      закрытые таблицы, ради которых этот ADR.
  - id: chartjs-stays-in-builtins
    option: Оставить рендерер Chart.js в `DashSpec.Plugin.Viz.Builtins`, перенеся туда только библиотеку.
    why: >-
      Builtins держит код, общий для Radzen и ECharts; Chart.js нужен одному гостю и тянет внешнюю
      библиотеку. Гость с внешней зависимостью — отдельный плагин, как ECharts.
  - id: delete-chartjs
    option: Удалить Chart.js вместе со SelfMade.
    why: >-
      Chart.js рисует `boxplot`, `treemap`, `gauge`, которых у Radzen нет; удаление превратило бы
      их в молчаливо неверные линии. Как гость по `KindPlugins` он ничего не стоит: механизм тот
      же, что у `heatmap` → ECharts.

invariants:
  - id: renderers.owner-declares-families
    rule: >-
      Семейства, которые рисует рендерер, перечислены только в его `Families`. В стеке нет списка
      вида «семейство → хозяин»; в `VizPluginRegistry` нет таблицы рендереров по умолчанию.
    enforcement: test
  - id: renderers.resolution-order
    rule: >-
      Выбор идёт в порядке: делегирование по виду, по семейству, хозяин, единственный плагин
      семейства. Каждая ступень покрыта тестом, включая случай `form`: стек про семейство не знает,
      рендерер объявлен плагином `Input`, выбор однозначен.
    enforcement: test
  - id: renderers.ambiguity-fails-at-start
    rule: >-
      Если семейство объявили два рендерера и стек его не делегирует, хост не стартует с ошибкой
      со списком кандидатов; рендерер не выбирается «по первому».
    enforcement: test
  - id: renderers.missing-plugin-fails-at-start
    rule: >-
      Рендерер, названный стеком (хозяин или гость), которого нет в сборке, — ошибка старта со
      списком плагинов; запасного рендерера нет.
    enforcement: test
  - id: renderers.every-kind-has-a-renderer
    rule: >-
      Для каждого вида диаграммы, зарегистрированного ядром, есть рендерер: ветка в `RadzenCardViz`
      или делегирование стека гостю. Вид без рендерера снят с поддержки ошибкой разбора; он не
      рисуется как другой вид молча.
    enforcement: test
  - id: renderers.no-selfmade
    rule: >-
      В решении нет проекта `DashSpec.Stack.SelfMade`, ссылок на него, значения `selfmade` в
      грамматике `render =` и рендереров, нужных только ему. Chart.js (библиотека, рендерер, стили)
      лежит в `DashSpec.Plugin.Viz.ChartJs`, а не в стеке и не в Builtins.
    enforcement: test

supersedes: []
superseded_by: []
depends_on:
  - target: dash/language/data-families-by-plugins
related:
  - target: DASHSPEC-ADR-0112
    kind: extends
  - target: dash/input/input-module
    kind: enables

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/VizPluginRegistry.cs
        member: VizPluginRegistry
      role: subject
      invariants: [renderers.owner-declares-families, renderers.resolution-order, renderers.ambiguity-fails-at-start, renderers.missing-plugin-fails-at-start]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Viz/IVizPlugin.cs
        member: IVizPlugin
      role: subject
      invariants: [renderers.owner-declares-families]
---

## Схема

```
рендерер ── объявляет ──► Families        (radzen: chart table gantt scalar)
                                          (input-form: form)
стек ───── называет ────► Renderer        (radzen)
                          KindPlugins     (heatmap → echarts; boxplot treemap gauge → chartjs)
                          FamilyPlugins   (matrix  → matrix-canvas)

Resolve(family, kind)
   1. стек.KindPlugins[kind]       ──► гость
   2. стек.FamilyPlugins[family]   ──► гость
   3. хозяин объявил family        ──► хозяин
   4. ровно один плагин объявил    ──► он            (form)
   5. иначе                        ──► ошибка со списком; при старте, не при отрисовке
```

Порядок работ: тесты порядка выбора (включая `form` и двусмысленность) → `Families` у рендереров и
`Renderer` у стека → удаление таблиц → выделение плагина `Viz.ChartJs` (рендерер, библиотека, стили)
и делегирование `boxplot`, `box`, `treemap`, `gauge` → проверка видов, нужных отчётам (`windrose`) →
удаление SelfMade вместе с его рендерерами и стилями.

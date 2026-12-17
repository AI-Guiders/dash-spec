---
type: ADR
schema_version: 2
title: "Renderer owns its families; the stack names the owner; SelfMade stack and Chart.js are removed"
description: >-
  Какие семейства рисует рендерер, объявляет сам рендерер (`IVizPlugin.Families`). Стек называет
  рендерер-хозяина и перечисляет только делегирования гостям. Закрытые таблицы
  `VizPluginRegistry.BuiltInDefaults` и `FamilyPlugins` обоих стеков уходят. Стек SelfMade, Chart.js
  и рендереры только для них удаляются; вид без рендерера снимается ошибкой разбора; свойство
  `render` на диаграмме, которое ничего не выбирает, запрещается.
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
    код. Рабочие отчёты задают хост `render = radzen` и использует
    виды `table`, `bar`, `number`, `heatmap`, `donut`, `line`, `gantt` (через `gantt_timeline`).
    Стек SelfMade и рендерер Chart.js в рабочих отчётах не нужны: они тянут 13 файлов стилей (275 КБ),
    библиотеку Chart.js и рендереры `ChartJs`, `TableHtml`, `ScalarHtml`, `GanttHtml`,
    `GanttTimeline`, `CssGrid`, которых не использует ни Radzen, ни ECharts. Свойство `render` на
    диаграмме (`render = "chartjs"`: в рабочих отчётах и 17 файлов в `samples`) разбирается и сохраняется в
    `ResolvedCardView.RenderPluginId`, но `CardRenderService` выбирает рендерер сам по виду и
    его не читает; читает только страница `/spec`. Свойство ничего не выбирает и противоречит
    DASHSPEC-ADR-0112 («автор рендерер не выбирает»). Виды `boxplot`, `box`, `treemap`, `gauge`,
    `windrose`, `wind_rose`, `sparkline` Radzen не рисует (в `RadzenCardViz` нет ветки, они
    попадают в `default` и рисуются линией); в рабочих отчётах они не встречаются.
  when: >-
    Применяется при выборе рендерера карточки (`VizPluginRegistry.Resolve`), при объявлении
    рендерера или стека и при регистрации вида диаграммы. Не меняет выбор стека: стек по-прежнему
    задаёт хост (`render =` в модуле host).
  where:
    include:
      - src/DashSpec.Abstractions/Viz/**
      - src/DashSpec.Composition/Plugins/VizPluginRegistry.cs
      - src/DashSpec.Composition/Plugins/Builtins/DiagramBuiltinPlugin.cs
      - src/DashSpec.Execution.Core/Parsing/SpecLibraryLoader.cs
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
    6. Стек SelfMade удаляется вместе со стилями. Chart.js удаляется целиком: рендерер `ChartJs`,
    `ChartCanvas`, `charts.js`, библиотека и плагин boxplot, стили `.chart-wrap*`. Удаляются и
    рендереры, нужные только им (`TableHtml`, `ScalarHtml`, `GanttHtml`, `GanttTimeline`,
    `CssGrid`). В `DashSpec.Plugin.Viz.Builtins` остаётся то, что делят Radzen и ECharts
    (`MatrixCanvas`, `HeatmapView`, панель подписей матрицы, `CardVizHost`). Стек по умолчанию —
    `radzen`; значение `selfmade` в грамматике `render =` модуля host удаляется.
    7. Вид диаграммы регистрируется только если у него есть рендерер: ветка в `RadzenCardViz` или
    делегирование стека гостю. `boxplot`, `box`, `treemap`, `gauge`, `windrose`, `wind_rose`,
    `sparkline` снимаются с регистрации; отчёт с таким видом получает ошибку разбора «вид не
    поддержан активным рендерером» со списком поддержанных, а не линию.
    8. Свойство `render` на диаграмме и в пресете диаграммы — ошибка разбора с текстом «рендерер
    выбирает стек хоста (`render =` в модуле host), не диаграмма». `ResolvedCardView.RenderPluginId`
    и вывод `render=` на странице `/spec` удаляются; страница показывает рендерер, выбранный
    реестром. Из рабочих отчётов и 17 файлов `samples` строки `render = "chartjs"` убираются.
  trade_off: >-
    Удаление SelfMade и Chart.js необратимо для тех, кто их использует; рабочие отчёты их не
    используют (проверено по каталогу используемых отчётов). Ошибка разбора для `render` на диаграмме ломает
    отчёты с этой строкой, пока она не убрана: это рабочие отчёты и семнадцать демо; их правка
    входит в ту же работу. Виды, снятые с регистрации, в рабочих отчётах не встречаются; отчёты вне этого
    каталога, использующие их, получат ошибку разбора, а не неверную картинку. Хост без `render =`
    переходит со SelfMade на Radzen: смена поведения по умолчанию.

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
      Не используется в рабочих отчётах; удваивает поверхность (стили, маршрутизация, тесты) и держит
      закрытые таблицы, ради которых этот ADR.
  - id: chartjs-as-guest-plugin
    option: Вынести Chart.js в плагин `DashSpec.Plugin.Viz.ChartJs` и делегировать ему `boxplot`, `treemap`, `gauge`.
    why: >-
      Эти виды в рабочих отчётах не используются; плагин поддерживал бы код ради отчётов, которых нет.
      Если такие виды понадобятся, их рендерер пишется для Radzen или ECharts, а не возвращается
      вторая библиотека графиков.
  - id: keep-render-on-diagram
    option: Оставить `render` на диаграмме и начать его читать при выборе рендерера.
    why: >-
      Возвращает авторскому тексту выбор рендерера, который DASHSPEC-ADR-0112 отдал хосту; один
      отчёт отрисуется по-разному в зависимости от стека, который автор не видит.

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
      Каждый зарегистрированный вид диаграммы имеет рендерер: ветку в `RadzenCardViz` или
      делегирование стека гостю. Вид без рендерера не регистрируется и даёт ошибку разбора; он не
      рисуется как другой вид.
    enforcement: test
  - id: renderers.no-render-on-diagram
    rule: >-
      `render` в диаграмме и в пресете диаграммы — ошибка разбора; `RenderPluginId` не существует.
    enforcement: test
  - id: renderers.no-selfmade-no-chartjs
    rule: >-
      В решении нет проекта `DashSpec.Stack.SelfMade`, ссылок на него, значения `selfmade` в
      грамматике `render =`, рендерера Chart.js, библиотеки Chart.js и рендереров, нужных только им.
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
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/Parsing/SpecLibraryLoader.cs
        member: SpecLibraryLoader
      role: subject
      invariants: [renderers.no-render-on-diagram]
---

## Схема

```
рендерер ── объявляет ──► Families        (radzen: chart table gantt scalar)
                                          (input-form: form)
стек ───── называет ────► Renderer        (radzen)
                          KindPlugins     (heatmap → echarts)
                          FamilyPlugins   (matrix  → matrix-canvas)

Resolve(family, kind)
   1. стек.KindPlugins[kind]       ──► гость
   2. стек.FamilyPlugins[family]   ──► гость
   3. хозяин объявил family        ──► хозяин
   4. ровно один плагин объявил    ──► он            (form)
   5. иначе                        ──► ошибка со списком; при старте, не при отрисовке

вид диаграммы ──► зарегистрирован только если для него есть рендерер (ветка Radzen или гость)
render на диаграмме ──► ошибка разбора (выбор рендерера принадлежит хосту)
```

Порядок работ: тесты порядка выбора (включая `form` и двусмысленность) → `Families` у рендереров и
`Renderer` у стека → удаление таблиц → ошибка разбора для `render` на диаграмме и правка рабочих отчётов
и `samples` → снятие видов без рендерера → удаление SelfMade и Chart.js вместе с рендерерами и
стилями.

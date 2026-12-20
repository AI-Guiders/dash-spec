---
type: ADR
schema_version: 2
title: "Radzen-тепловая карта — паритет и размеры от контента"
description: >-
  Тепловая карта на стеке Radzen догоняет встроенную по обратной связи: выделение выбранной
  ячейки, цифры в ячейках и липкие оси; ячейки квадратные, сторону ячейки задаёт `cell_size`.
status: accepted
implementation: >-
  Решение было записано для рендера `RadzenSquareHeatmap.razor`; этот компонент удалён — тепловую
  карту рисует `plugins/viz/DashSpec.Plugin.Viz.ECharts/Components/MatrixEChartsCardViz.razor`
  (presentation/render-stack/renderer-resolution). Внедрено в нём и в
  `src/DashSpec.Execution.Runtime/MatrixPresentation.cs`: выделение переживает обновление данных
  (`OnParametersSet`, поля `_selectedYi`, `_selectedXi`, `_selectedRow`); цифры показываются, пока
  `value_labels` не равен `hide` и зритель их не выключил (`ShowCellValues`,
  `VizLabelDisplayResolver.EffectiveValueLabelsVisible`); сторона ячейки `cell_size` — 20..48 px,
  по умолчанию 32 (`MatrixPresentation.FromCard`, `ResolveCellPx`; для зрителя то же свойство
  объявляет `ViewerPresentationBuiltinPlugin`, presentation/viewer/local-overrides); квадратные
  ячейки и высота из `visible_rows` — `CellPx`, `FrameStyle`, `ViewportHeightPx`; рамка 2×2 с
  неподвижными осями без чтения `axis_scroll`. Правила о размере ячейки, выделении и высоте
  изменены по коду — абзац «Изменено по коду (отдельного решения нет)» в теле. Не применяется
  рендерами: режим `value_labels = auto` (стоит по умолчанию) и порог `value_labels_threshold`
  (6..96 px, по умолчанию 14) разбираются (`VizAxisPresentationParser.ParseValueLabels`,
  `ParseValueLabelsThreshold`), но их не читает ни один рендер в дереве. Юнит-тестов на выделение,
  ячейки и высоту рендера нет.
language: ru-RU
tags: [dashspec, adr, radzen]

dod:
  domain: presentation
  object: radzen
  decision: heatmap-feedback

boundaries:
  why: >-
    Тепловая карта на стеке Radzen отставала от встроенной: не держала выделение выбранной ячейки
    и липкие оси, а размер ячейки, заданный константой рендера, ломал подписи — при смене формата
    даты подписи схлопывались в «2…», и карточка не заполнялась.
  when: >-
    Применяется к тепловой карте на стеке Radzen (её рисует `MatrixEChartsCardViz.razor` из плагина
    `DashSpec.Plugin.Viz.ECharts`): выделение, подписи значений, липкие оси, размер ячейки и высота
    карты. Не покрывает запись в буфер обмена с сервера: буфер принадлежит
    браузеру пользователя, а веб-модель безопасности разрешает запись только из JS в ответ на
    жест пользователя.
  where:
    include:
      - plugins/viz/DashSpec.Plugin.Viz.Radzen/**
      - plugins/viz/DashSpec.Plugin.Viz.ECharts/Components/MatrixEChartsCardViz.razor
      - src/DashSpec.Execution.Runtime/MatrixPresentation.cs
      - src/DashSpec.Execution.Runtime/VizAxisPresentation.cs
    exclude: []

decision:
  what: >-
    Выделение выбранной ячейки или строки оси переживает обновление данных и сбрасывается только
    тогда, когда выбранной ячейки нет в новой матрице. Цифры в ячейках — всегда: эвристики
    автоскрытия нет, гасят их только автор (`value_labels = hide`) или кнопка тулбара дисплея;
    режим `auto` (умолчание) и порог `value_labels_threshold` разбираются, но текущий рендер их не
    читает. Ячейки квадратные: сторону задаёт `cell_size` (px, 20..48, по умолчанию 32), ширина =
    колонки × ячейка, высота = строки × ячейка; при нехватке ширины карточки прокручивается только
    тело карты, подписи X прореживаются по ширине ячейки. Sticky-оси — паритет с
    `presentation/matrix/axis-scroll-sticky`: рамка карты — фиксированная сетка 2×2 (угол, полоса
    подписей X, полоса подписей Y, прокручиваемое тело); полосы не двигаются, их содержимое
    сдвигается синхронно с телом. Защитных пределов нет: карта рендерится при любом размере
    матрицы. Высота окна карты = `visible_rows` × `cell_size` плюс полоса подписи X (24 px) и резерв
    прокрутки (16 px); при заполнении (`stretch_mode = fill`) рамка занимает высоту слота карточки,
    а сторону ячейки вычисляет JS-мост из размера рамки.
  trade_off: >-
    Явный размер ячейки — в спеке или константой в рендере — не задаётся: он ломается при смене
    формата подписи. Цена — горизонтальный скролл на широких матрицах и отсутствие защитных
    пределов размера.

alternatives:
  - id: auto-hide-values-by-column-count
    option: Авто-скрытие цифр по числу колонок (`Cols <= 14`).
    why: >-
      Эвристика дублирует ручку тулбара и противоречит требованию «цифры всегда».
  - id: explicit-pixel-cell-size-in-spec
    option: Явные пиксельные размеры ячеек в спеке (`cell_size = 26x18`).
    why: >-
      Размер определяется контентом осей; константа ломается при смене формата подписи.
  - id: constant-cell-size-in-renderer
    option: Константа размера ячейки в рендере (ужать глобально вдвое).
    why: >-
      Та же ошибка снизу: подписи схлопываются в «2…», карточка не заполняется.
  - id: server-side-clipboard-step
    option: Серверный `to_clipboard`-шаг без JS.
    why: >-
      Буфер обмена принадлежит браузеру пользователя; запись с сервера попадает не на ту машину,
      а веб-модель безопасности разрешает запись только из JS в ответ на жест.

invariants:
  - id: heatmap-feedback.selection-survives-refresh
    rule: >-
      Выделение выбранной ячейки или строки оси переживает обновление данных и сбрасывается только
      тогда, когда выбранной ячейки нет в новой матрице.
    enforcement: manual
  - id: heatmap-feedback.values-always
    rule: >-
      Цифры в ячейках не скрываются эвристикой; скрыть их может только автор
      (`value_labels = hide`) или кнопка тулбара дисплея.
    enforcement: manual
  - id: heatmap-feedback.square-cell-by-cell-size
    rule: >-
      Ячейки квадратные, сторону задаёт `cell_size` (20..48 px, по умолчанию 32); ширина = колонки ×
      ячейка, высота = строки × ячейка; при нехватке ширины прокручивается тело карты.
    enforcement: manual
  - id: heatmap-feedback.sticky-axes
    rule: >-
      Полоса подписей X и полоса подписей Y не прокручиваются вместе с телом карты; двигается только
      сетка ячеек, содержимое полос сдвигается синхронно.
    enforcement: manual
  - id: heatmap-feedback.no-size-guards
    rule: >-
      Карта рендерится при любом размере матрицы; защитные пределы убраны.
    enforcement: manual
  - id: heatmap-feedback.height-from-visible-rows
    rule: >-
      Высота окна карты считается из `visible_rows` и `cell_size` (плюс полоса подписи X и резерв
      прокрутки); при заполнении рамка занимает высоту слота карточки.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/render-stack/stack-choice-and-theme-token
    kind: complements
  - target: presentation/radzen/table-grid-extras
    kind: complements
  - target: presentation/viz-axis/axis-presentation
    kind: complements
  - target: presentation/matrix/axis-scroll-sticky
    kind: complements
  - target: presentation/viewer/local-overrides
    kind: complements
  - target: presentation/render-stack/renderer-resolution
    kind: complements
  - target: presentation/layout/slot-fill-and-fixed-frame
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.ECharts/Components/MatrixEChartsCardViz.razor
        member: _selectedRow
      role: enforces
      invariants: [heatmap-feedback.selection-survives-refresh]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/MatrixPresentation.cs
        member: MatrixPresentation.FromCard
      role: subject
      invariants:
        - heatmap-feedback.values-always
        - heatmap-feedback.square-cell-by-cell-size
        - heatmap-feedback.sticky-axes
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/MatrixPresentation.cs
        member: ResolveCellPx
      role: enforces
      invariants: [heatmap-feedback.square-cell-by-cell-size]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/VizAxisPresentation.cs
        member: VizAxisPresentationParser.ParseValueLabels
      role: subject
      invariants: [heatmap-feedback.values-always]
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.ECharts/Components/MatrixEChartsCardViz.razor
        member: ViewportHeightPx
      role: enforces
      invariants: [heatmap-feedback.height-from-visible-rows]
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.ECharts/Components/MatrixEChartsCardViz.razor
        member: FrameStyle
      role: enforces
      invariants: [heatmap-feedback.sticky-axes]
---

**Устарело:** компонент `RadzenSquareHeatmap.razor` удалён, тепловую карту рисует ECharts (`MatrixEChartsCardViz`). Действует: квадратная клетка по `cell_size`, выбор клетки и строки, окно по `visible_rows`.

## Текущий рендер

Тепловую карту рисует `plugins/viz/DashSpec.Plugin.Viz.ECharts/Components/MatrixEChartsCardViz.razor`
(плагин `DashSpec.Plugin.Viz.ECharts`); модель презентации — `MatrixPresentation`
(`src/DashSpec.Execution.Runtime/MatrixPresentation.cs`).

**Изменено по коду (отдельного решения нет).** Было: размер ячейки определялся контентом осей
(колонка не уже своей подписи X, свободная ширина делилась поровну), явный размер ячейки в спеке или
рендере не задавался; выделение держалось до смены payload; высота бралась из авторской
`presentation height`, и рендер не подставлял своих констант. Стало: ячейки квадратные, сторону
задаёт `cell_size` (px, 20..48, по умолчанию 32) — `MatrixPresentation.FromCard` и `ResolveCellPx`
(`src/DashSpec.Execution.Runtime/MatrixPresentation.cs`); ширина = колонки × ячейка, высота =
строки × ячейка (`CellPx` в `MatrixEChartsCardViz.razor`); подписи X прореживаются по ширине ячейки
(`MatrixXAxisLabels.Visible`). Выделение переживает обновление данных и сбрасывается только когда
выбранной ячейки нет в новой матрице (`OnParametersSet` в `MatrixEChartsCardViz.razor`). Высота окна
карты = `visible_rows` × `cell_size` + полоса подписи X (24 px) + резерв прокрутки (16 px), в
подробном виде (`DetailView`) минимум 480 px (`ViewportHeightPx`); при `stretch_mode = fill` рамка
занимает высоту слота карточки, а сторону ячейки вычисляет JS-мост из размера рамки.

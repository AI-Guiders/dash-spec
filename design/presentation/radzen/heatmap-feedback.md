---
type: ADR
schema_version: 2
title: "Radzen-тепловая карта — паритет и размеры от контента"
description: >-
  Тепловая карта на стеке Radzen догоняет встроенную по обратной связи: выделение выбранной
  ячейки, цифры в ячейках и липкие оси; размер ячейки определяется подписями осей.
status: accepted
implementation: >-
  Решение записано для рендера `RadzenSquareHeatmap.razor`; этот компонент из кода удалён —
  семейство `matrix` (heatmap) рисует ECharts (presentation/render-stack/renderer-resolution). Два
  пункта решения после этого изменены: размер ячейки стал настройкой зрителя `cell_size`
  (presentation/viewer/local-overrides), а для подписей значений в коде есть режим
  `value_labels = auto` с порогом `value_labels_threshold`, и он стоит по умолчанию.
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
    Применяется к тепловой карте на стеке Radzen: выделение, подписи значений, липкие оси, размер
    ячейки и высота карты. Не покрывает запись в буфер обмена с сервера: буфер принадлежит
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
    Выделение выбранной ячейки или строки держится до смены payload, как во встроенной карте.
    Цифры в ячейках — всегда: никакой эвристики автоскрытия, гасят их только автор
    (`value_labels = hide`) или кнопка тулбара дисплея. Размер ячейки — от контента осей: колонка
    не уже своей подписи X (`minmax(auto, 1fr)`), поэтому со сменой формата даты колонки сами
    становятся шире; свободная ширина карточки делится поровну; когда минимумы не влезают —
    горизонтальный скролл; высота ячейки компактная и от ширины не зависит. Sticky-оси — паритет
    с `presentation/matrix/axis-scroll-sticky`: строка подписей X прилипает к верху
    скролл-области, колонка Y — влево, сетка прокручивается под ними. Защитные пределы убраны:
    карта рендерится при любом размере матрицы. Высота — авторская (`presentation height`, высота
    ячейки борды); рендер отдаёт её под скролл без своих констант.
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
      Выделение выбранной ячейки держится до смены payload и не пропадает при обновлении данных.
    enforcement: manual
  - id: heatmap-feedback.values-always
    rule: >-
      Цифры в ячейках не скрываются эвристикой; скрыть их может только автор
      (`value_labels = hide`) или кнопка тулбара дисплея.
    enforcement: manual
  - id: heatmap-feedback.cell-from-axis-content
    rule: >-
      Колонка не уже своей подписи X; свободная ширина карточки делится поровну; если минимумы не
      влезают — горизонтальный скролл; высота ячейки от ширины не зависит.
    enforcement: manual
  - id: heatmap-feedback.sticky-axes
    rule: >-
      Строка подписей X прилипает к верху скролл-области, колонка Y — влево; сетка прокручивается
      под ними.
    enforcement: manual
  - id: heatmap-feedback.no-size-guards
    rule: >-
      Карта рендерится при любом размере матрицы; защитные пределы убраны.
    enforcement: manual
  - id: heatmap-feedback.height-is-authored
    rule: >-
      Высота карты берётся из авторской `presentation height`; рендер не подставляет своих
      констант высоты.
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
        - heatmap-feedback.cell-from-axis-content
        - heatmap-feedback.sticky-axes
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/VizAxisPresentation.cs
        member: VizAxisPresentationParser.ParseValueLabels
      role: subject
      invariants: [heatmap-feedback.values-always]
---

---
type: ADR
schema_version: 2
title: "Локальные предпочтения зрителя перекрывают presentation отчёта"
description: >-
  Зритель может сохранить собственные значения для явно разрешённых presentation-свойств,
  не меняя отчёт, вычисленный набор данных или настройки других зрителей.
status: draft
implementation: "Не реализовано; решения приняты, остаются хранение в браузере и идентичность карточек."
language: ru-RU
tags: [dashspec, adr, presentation, viewer]

dod:
  domain: dash
  object: presentation
  decision: viewer-local-overrides

boundaries:
  why: >-
    Автор задаёт presentation отчёта в спецификации, но геометрия и плотность экрана
    зависят от зрителя. Сейчас выбор темы уже перекрывает host default в браузере,
    а часть viz-переключателей существует только в состоянии текущего circuit и теряется
    после завершения circuit. Нужен единый контракт локального overlay без изменения
    авторского артефакта.
  when: >-
    Применяется при показе отчёта, если для презентационного свойства есть сохранённое
    локальное предпочтение зрителя и владелец свойства явно разрешил такое переопределение.
    Не применяется к фильтрам, выбору строк данных, запросам и агрегации.
  where:
    include:
      - src/DashSpec.Modeling.Parse/PropertySchemas.fs
      - src/DashSpec.Execution.Runtime/MatrixPresentation.cs
      - src/DashSpec.Execution.Runtime/TablePresentation.cs
      - src/DashSpec.Execution.Runtime/CardChromeResolver.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/**
      - src/DashSpec.Surface.Blazor/Components/Dashboard/**
      - src/DashSpec.Host/Components/App.razor
      - src/DashSpec.Host/wwwroot/js/dashspec-theme.js
      - plugins/viz/**
      - tests/DashSpec.Core.Tests/**
    exclude:
      - connectors/**
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - src/DashSpec.Modeling.Parse/DataFlow/**
      - src/DashSpec.Host/Services/Settings/**

decision:
  what: >-
    Зритель может переопределить любое presentation-свойство; данных (фильтры, запрос,
    агрегация, набор строк) это не касается и для них переопределения нет. Эффективное
    авторское presentation разрешается существующим каскадом стандартного пресета,
    проектного presentation и уточнения диаграммы и остаётся значением по умолчанию:
    отдельного default у переопределения нет. Локальный слой зрителя накладывается
    поверх через политику Combinations.Overlay (FieldOverlay): значения, которые зритель
    задал, перекрывают авторские. Слой хранится в профиле браузера, адресуется областью
    и устойчивой идентичностью отчёта/карточки, действует только при отображении и
    никогда не записывается в .ds/.dsproj или общее host settings-хранилище. Сброс удаляет
    запись и возвращает авторское значение. Поставщик свойства (ядро или viz-плагин)
    объявляет через реестр вкладов имя, тип, допустимые значения и область и отвечает за
    их проверку; ядро собирает объявления и не хранит набор свойств. Значение, которое
    поставщик не принимает, отбрасывается, и действует авторское. Интерфейс даёт
    отдельный плагин с секцией в настройках: форма строится по собранным объявлениям.
  trade_off: >-
    Авторская композиция остаётся воспроизводимой, а зритель может подогнать плотность
    и другие разрешённые параметры к своему экрану. Цена — отдельное локальное состояние,
    устойчивые ключи карточек и явная декларация разрешённых свойств; предпочтения
    не переносятся автоматически между браузерами и устройствами.

alternatives:
  - id: mutate-authored-report
    option: Записывать выбор зрителя обратно в presentation отчёта.
    why: >-
      Это изменяет общий Git-артефакт вместо локального вида и смешивает авторское
      решение с персональным предпочтением.
  - id: owner-allow-list
    option: Переопределять только свойства, которые их владелец явно разрешил.
    why: >-
      Граница проходит между данными и представлением, а не между свойствами: всё,
      что не меняет данные, зритель вправе подогнать под свой экран. Второй список
      разрешений дублировал бы это правило и расходился бы с объявлениями поставщиков.
  - id: registry-in-core
    option: Хранить набор свойств и их значения по умолчанию в ядре.
    why: >-
      Имена, типы и допустимые значения принадлежат поставщикам (ядру и viz-плагинам),
      а значение по умолчанию — авторскому каскаду; копия в ядре стала бы вторым
      источником истины.

invariants:
  - id: viewer-overlay.never-mutates-report
    rule: >-
      Сохранение, применение и сброс viewer preference не меняют исходные .ds/.dsproj,
      опубликованный каталог или общее host settings-хранилище.
    enforcement: test
  - id: viewer-overlay.presentation-only
    rule: >-
      Viewer overlay меняет только presentation при рендере: он не меняет payload,
      набор строк, filter state, SQL или граф вычисления данных.
    enforcement: test
  - id: viewer-overlay.presentation-only-scope
    rule: >-
      Переопределяется любое presentation-свойство, объявленное поставщиком с типом,
      допустимыми значениями и областью; свойства данных не переопределяются.
    enforcement: test
  - id: viewer-overlay.provider-validates
    rule: >-
      Значение, которое поставщик свойства не принимает, отбрасывается при применении
      слоя; отображение использует авторское значение и не завершается ошибкой.
    enforcement: test
  - id: viewer-overlay.core-collects-not-owns
    rule: >-
      Набор свойств для зрителя собирается из объявлений поставщиков; ядро не держит
      собственного списка свойств, а плагин пользовательского интерфейса не знает
      конкретных свойств.
    enforcement: test
  - id: viewer-overlay.author-value-is-fallback
    rule: >-
      При отсутствии сохранённого значения используется эффективное авторское значение
      после существующего каскада; сброс возвращает это же значение.
    enforcement: test
  - id: viewer-overlay.visible-rows-is-viewport
    rule: >-
      Для heatmap visible_rows задаёт число строк, помещаемых в viewport, и не удаляет
      остальные строки из payload. Acquisition max_rows остаётся независимым защитным
      пределом чтения и не становится пользовательской presentation-настройкой.
    enforcement: test
  - id: viewer-overlay.theme-keeps-stack-meaning
    rule: >-
      Локальный theme token выбирается только из словаря активного render stack;
      viewer preference не переключает render stack и не меняет семантику данных.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
implementation_after:
  - design/DASHSPEC-ADR-0112-render-stack-and-theme-token
  - design/DASHSPEC-ADR-0135-language-ds-compiler-plugin-and-stdlib-presets
related:
  - target: design/DASHSPEC-ADR-0112-render-stack-and-theme-token
    kind: extends
  - target: design/DASHSPEC-ADR-0135-language-ds-compiler-plugin-and-stdlib-presets
    kind: extends
  - target: design/DASHSPEC-ADR-0085-data-acquisition-architecture-analyzers
    kind: constrains
  - target: design/DASHSPEC-ADR-0074-host-shell-composed-view
    kind: complements
  - target: design/DASHSPEC-ADR-0116-radzen-heatmap-feedback
    kind: extends

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardChromeResolver.cs
        member: CardChromeResolver.ResolveVisibleRows
      role: subject
      invariants: [viewer-overlay.author-value-is-fallback, viewer-overlay.visible-rows-is-viewport]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/CardVizDisplayStateService.cs
        member: CardVizDisplayStateService
      role: subject
      invariants: [viewer-overlay.never-mutates-report]
    - anchor:
        family: code
        file: src/DashSpec.Host/Components/App.razor
        member: App.ViewerTheme
      role: subject
      invariants: [viewer-overlay.theme-keeps-stack-meaning]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/PropertySchemas.fs
        member: PropertySchemas.presentation
      role: subject
      invariants: [viewer-overlay.presentation-only-scope]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DashboardParseTests.cs
        member: MatrixPresentation_reads_visible_rows_from_chrome_preset_and_series_fallback
      role: subject
      invariants: [viewer-overlay.author-value-is-fallback, viewer-overlay.visible-rows-is-viewport]
---

## Proposed contract

### Авторская презентация и предпочтения зрителя

```text
stdlib / render-stack defaults
              ↓
report presentation: preset → report → diagram
              ↓
viewer-local preferences: any presentation property (FieldOverlay)
              ↓
render stack → viewport
```

Viewer overlay принадлежит зрителю и применяется после разрешения авторского
presentation. Он влияет только на отображение и не становится частью отчёта.

### Значение свойства

- `visible_rows` — число строк heatmap в окне отображения. Оно задаёт размер
  viewport; данные за его пределами остаются доступны через прокрутку.
- `max_rows` у data acquisition — ограничитель чтения/защита запроса. Он не является
  presentation-свойством и не перекрывается viewer preference.
- Theme остаётся токеном активного render stack. Viewer может выбрать другой
  поддерживаемый токен локально, но не может этим выбором сменить стек.
- Свойства вроде `color_scale`, `axis_scroll`, `height` и `visible_rows` — presentation,
  зритель может переопределить каждое. Поставщик объявляет тип, допустимые значения и
  область (карточка, вид, отчёт).

### Вне решения этой записи

Выбор стартового отчёта и запоминание последнего выбранного раздела — навигационные
предпочтения, не presentation отчёта. Их можно хранить тем же локальным механизмом,
но порядок приоритета с catalog entry / `InitialRoute` следует закрепить отдельно.

### Плагин «Мой вид»

Отдельный плагин (`DashSpec.Plugin.ViewerPrefs`) регистрирует секцию настроек через
`AddControlCenterSection`, как `DashSpec.Plugin.Links`. Форма строится по объявлениям
поставщиков; рядом с полем показано авторское значение (из каскада) и кнопка сброса.
Без плагина слой по-прежнему применяется при отрисовке, но редактировать его нечем.

## Open questions

1. Где хранить значения в браузере: расширить текущий theme cookie либо ввести
   versioned local store для значений с разными областями и типами?
2. Какая стабильная идентичность отделяет предпочтения catalog entry, card и view
   при переименовании или перемещении артефактов?
3. Нужны ли сброс одного свойства, карточки и всех предпочтений отчёта из интерфейса?
4. Остаётся ли `page_size` размером запроса таблицы, а viewer override только
   presentation viewport? Не объединять эти понятия без отдельного решения.
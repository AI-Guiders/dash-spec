---
type: ADR
schema_version: 2
title: "Локальные предпочтения зрителя перекрывают presentation отчёта"
description: >-
  Зритель может сохранить собственные значения для presentation-свойств,
  не меняя отчёт, вычисленный набор данных или настройки других зрителей.
status: accepted
implementation: >-
  Внедрено. Слой и его хранение: `ViewerPreferences`
  (`src/DashSpec.Execution.Runtime/ViewerPreferences.cs`) — слой на вид диаграммы, семейство или
  роль слота; для карточки сначала применяется семейство, поверх — вид; cookie на цель пишет
  `JsViewerCookieWriter` (`src/DashSpec.Surface.Blazor/Services/Presentation`) и
  `src/DashSpec.Host/wwwroot/js/dashspec-viewer-prefs.js`, сервер читает
  их из запроса (`ViewerPreferences.Seed`), сверх меры слой не сохраняется
  (`ViewerSetOutcome.TooLarge`). Наложение: `ViewerOverlay.Apply` (именованная политика
  `viewer-presentation`, `CombinationSemantics.OverlayWins`) и `ViewerCardOverlay.Apply` — только
  блок presentation карточки. Объявления: `IDashSpecContributorRegistry.AddViewerProperty`,
  `ViewerPropertyDeclaration.Integer` / `Choice` / `Flag` / `WithAppliesTo`; свойства ядра
  объявляет `ViewerPresentationBuiltinPlugin` (среди них `width`: у обычной диаграммы в
  категориях, у тепловой карты в клетках; пиксельных `height` и `max_height` в настройках зрителя
  нет); положение слота по роли (`position`) объявляет `ViewerSlotPositionBuiltinPlugin`; единица
  значения — ключ `module texts` `<вид>.<свойство>.unit` (`ViewerPropertyLabels.TryUnit`); приёмник `viewer_layer` — `ViewerLayerSink`.
  Раздел «My view»: `InputDashSpecPlugin` (`AddControlCenterSection`, встроенный модуль
  `plugins/DashSpec.Plugin.Input/stdlib/input/my_view.ds` — вкладка на вид `bar`, `line`, `pie`,
  `area`, `scatter`, `histogram`, `heatmap`, `table` и `slots`, на каждой форма и пример), подписи
  — `my_view_texts.ds`. Тесты: `ViewerOverlayTests`, `ViewerCardOverlayTests`,
  `ViewerPreferencesTests`, `ViewerPreferenceCookiesTests`, `ViewerPropertyInputTests`
  (`tests/DashSpec.Core.Tests`); `ViewerPropertyRegistryTests`, `ViewerPropertyLabelsTests`,
  `ViewerDeclarationsAreAppliedTests`, `CoreViewerPropertiesTests`, `InputPluginTests`
  (`tests/DashSpec.Architecture.Tests`). Теста нет на инвариант про theme token (проверка вручную)
  и на то, что `visible_rows` не обрезает строки payload.
language: ru-RU
tags: [dashspec, adr, presentation, viewer]

dod:
  domain: presentation
  object: viewer
  decision: local-overrides

boundaries:
  why: >-
    Автор задаёт presentation отчёта в спецификации, но геометрия и плотность экрана
    зависят от зрителя. Сейчас выбор темы уже перекрывает host default в браузере,
    а часть viz-переключателей существует только в состоянии текущего circuit и теряется
    после завершения circuit. Нужен единый контракт локального overlay без изменения
    авторского артефакта.
  when: >-
    Применяется при показе отчёта, если для presentation-свойства есть сохранённое
    локальное предпочтение зрителя. Не применяется к фильтрам, выбору строк данных,
    запросам и агрегации. Навигационные предпочтения (стартовый отчёт, последний раздел)
    не входят в решение: их приоритет относительно catalog entry / InitialRoute
    закрепляется отдельно.
  where:
    include:
      - src/DashSpec.Modeling.Parse/PropertySchemas.fs
      - src/DashSpec.Execution.Runtime/MatrixPresentation.cs
      - src/DashSpec.Execution.Runtime/TablePresentation.cs
      - src/DashSpec.Execution.Runtime/CardChromeResolver.cs
      - src/DashSpec.Execution.Runtime/ViewerOverlay.cs
      - src/DashSpec.Execution.Runtime/ViewerCardOverlay.cs
      - src/DashSpec.Execution.Runtime/ViewerPreferences.cs
      - src/DashSpec.Execution.Runtime/ViewerLayerSink.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/**
      - src/DashSpec.Surface.Blazor/Components/Dashboard/**
      - src/DashSpec.Host/Components/App.razor
      - src/DashSpec.Host/wwwroot/js/dashspec-theme.js
      - plugins/viz/**
      - plugins/DashSpec.Plugin.Input/**
      - src/DashSpec.Composition/Plugins/Builtins/ViewerPresentationBuiltinPlugin.cs
      - src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
      - src/DashSpec.Abstractions/Viewer/ViewerPropertyDeclaration.cs
      - tests/DashSpec.Core.Tests/**
      - tests/DashSpec.Architecture.Tests/**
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
    поверх через именованную политику Combinations.Overlay (OverlayWins): значения, которые зритель
    задал, перекрывают авторские. Слой хранится в долгоживущих cookie браузера, по одной на вид диаграммы (heatmap, table…)
    или семейство (chart, matrix…) с переопределениями; значение — версионированный компактный
    документ. Настройка относится к виду диаграммы, а не к карточке: вид перекрывает семейство,
    семейство перекрывает авторское значение, так что все карточки одного вида выглядят одинаково
    и вид отчёта остаётся согласованным; отдельные цели — роли слотов (`slot_drill`, `slot_detail`,
    секция `slots` раздела My view). Редактируется слой в Control Center (секция My view),
    где рядом с настройкой показан пример диаграммы; в самой карточке настроек нет,
    так что сервер видит слой уже в первом запросе и первый кадр рисуется сразу с видом зрителя;
    слой действует только при отображении и
    никогда не записывается в .ds/.dsproj или общее host settings-хранилище. Сброс удаляет
    запись и возвращает авторское значение. Поставщик свойства (ядро или viz-плагин)
    объявляет через реестр вкладов имя, тип, допустимые значения и область и отвечает за
    их проверку; ядро собирает объявления и не хранит набор свойств. Значение, которое
    поставщик не принимает, отбрасывается, и действует авторское. Объявлять можно только
    свойство, которое рендерер вида действительно применяет: настройка, ничего не меняющая
    на экране, вводит зрителя в заблуждение и не объявляется. Интерфейс даёт плагин Input:
    раздел My view — встроенный модуль ds, форма в нём строится по собранным объявлениям
    из приёмника viewer_layer и рисуется контролами стека, подписи берутся из module texts
    (имя свойства и каждое его значение), рядом с формой показан пример — та же карточка
    отчёта в упрощённом виде: одна диаграмма того же вида (plugins/input/input-module).
  trade_off: >-
    Авторская композиция остаётся воспроизводимой, а зритель может подогнать плотность
    и другие параметры отображения к своему экрану. Цена — отдельное локальное состояние,
    ключи по виду диаграммы и декларации свойств у поставщиков; предпочтения
    не переносятся автоматически между браузерами и устройствами. Cookie уходят на сервер
    с каждым запросом; ограничения — размер одной cookie (~4 КБ), число cookie на домен и
    суммарный размер заголовка запроса. Cookie создаётся только для вида, где зритель что-то
    изменил; при превышении предела зрителю сообщается об этом, а не теряется молча.

alternatives:
  - id: local-storage
    option: Хранить слой в localStorage.
    why: >-
      Сервер не видит localStorage до подключения circuit: первый кадр рисуется с авторскими
      значениями и затем перерисовывается, высота карточек «подпрыгивает». Объём настроек
      зрителя невелик, и cookie на вид диаграммы его вмещает.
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
  - id: per-card-and-in-card-panel
    option: Настройка отдельной карточки и панель настроек в самой карточке.
    why: >-
      Карточки одного вида выглядели бы по-разному, а изменение «для всех такого вида»
      из карточки неожиданно для зрителя. Вид отчёта должен оставаться согласованным.
  - id: declare-whatever-the-schema-knows
    option: Объявлять зрителю все presentation-свойства из схемы диаграммы.
    why: >-
      Часть свойств схемы рендерер не читает (fill у area задаёт вид, y_max доходит
      только до процентного предела) или читает не из каскада presentation (color_normalize
      считается при построении данных). Объявление такого свойства даёт переключатель,
      который ничего не меняет.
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
    enforcement: manual
  - id: viewer-overlay.declared-means-applied
    rule: >-
      Для каждого объявленного свойства и каждого вида, к которому оно относится, найдётся
      значение, при котором эффективное presentation карточки этого вида отличается от
      авторского: объявление без действия не проходит проверку.
    enforcement: test
  - id: viewer-overlay.every-value-has-a-label
    rule: >-
      Для каждого объявленного свойства есть подпись в module texts на каждом языке отчёта,
      а у выбора из списка — подпись каждого значения; подпись ищется сначала под видом
      диаграммы, затем под её семейством.
    enforcement: test
  - id: viewer-overlay.theme-keeps-stack-meaning
    rule: >-
      Локальный theme token выбирается только из словаря активного render stack;
      viewer preference не переключает render stack и не меняет семантику данных.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
implementation_after:
  - presentation/render-stack/stack-choice-and-theme-token
  - compiler/stdlib/presentation-presets
related:
  - target: presentation/render-stack/stack-choice-and-theme-token
    kind: extends
  - target: compiler/stdlib/presentation-presets
    kind: extends
  - target: quality/analyzers/data-acquisition-boundary
    kind: constrains
  - target: host/host/shell-composed-view
    kind: complements
  - target: presentation/radzen/heatmap-feedback
    kind: extends
  - target: plugins/input/input-module
    kind: complements
  - target: presentation/layout/slot-position-by-viewer
    kind: complements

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
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ViewerOverlay.cs
        member: ViewerOverlay.Apply
      role: enforces
      invariants:
        - viewer-overlay.presentation-only-scope
        - viewer-overlay.provider-validates
        - viewer-overlay.author-value-is-fallback
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ViewerCardOverlay.cs
        member: ViewerCardOverlay.Apply
      role: enforces
      invariants: [viewer-overlay.presentation-only]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
        member: AddViewerProperty
      role: enforces
      invariants: [viewer-overlay.core-collects-not-owns]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/Builtins/ViewerPresentationBuiltinPlugin.cs
        member: ViewerPresentationBuiltinPlugin.RegisterContributors
      role: subject
      invariants: [viewer-overlay.core-collects-not-owns]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ViewerOverlayTests.cs
        member: Value_the_provider_does_not_accept_is_dropped_and_the_author_wins
      role: enforces
      invariants: [viewer-overlay.provider-validates]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ViewerOverlayTests.cs
        member: Property_nobody_declared_is_ignored
      role: enforces
      invariants: [viewer-overlay.presentation-only-scope]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ViewerOverlayTests.cs
        member: Applying_never_changes_the_authored_values
      role: enforces
      invariants: [viewer-overlay.never-mutates-report]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ViewerOverlayTests.cs
        member: Reset_is_removing_the_entry_and_returns_the_authored_value
      role: enforces
      invariants: [viewer-overlay.author-value-is-fallback]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ViewerCardOverlayTests.cs
        member: Data_is_untouched_by_the_layer
      role: enforces
      invariants: [viewer-overlay.presentation-only]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/CoreViewerPropertiesTests.cs
        member: No_declaration_is_about_data
      role: enforces
      invariants: [viewer-overlay.presentation-only-scope]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/CoreViewerPropertiesTests.cs
        member: Core_declares_visible_rows_with_a_positive_integer_range
      role: enforces
      invariants: [viewer-overlay.visible-rows-is-viewport]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/ViewerDeclarationsAreAppliedTests.cs
        member: Every_declaration_changes_the_effective_presentation_of_each_kind_it_applies_to
      role: enforces
      invariants: [viewer-overlay.declared-means-applied]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/ViewerDeclarationsAreAppliedTests.cs
        member: Every_choice_the_viewer_can_pick_is_named_in_both_languages
      role: enforces
      invariants: [viewer-overlay.every-value-has-a-label]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/ViewerPropertyRegistryTests.cs
        member: Declarations_from_every_plugin_are_collected
      role: enforces
      invariants: [viewer-overlay.core-collects-not-owns]
---

## Порядок применения

```text
stdlib / render-stack defaults
              ↓
report presentation: preset → report → diagram
              ↓
viewer-local preferences: any presentation property (OverlayWins)
              ↓
render stack → viewport
```

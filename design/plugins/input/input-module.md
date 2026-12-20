---
type: ADR
schema_version: 2
title: "`module input`: the report pipeline turned toward writing"
description: >-
  Вертикальный плагин добавляет вид модуля `input`. Его поток устроен как поток отчёта, но заканчивается
  приёмником, который сохраняет значение; тот же приёмник отдаёт значение обратно. Экран «My view»
  в Control Center описывается на ds: форма и превью — карточки, рендер идёт через роли стека.
status: accepted
implementation: >-
  Implemented: the plugin `plugins/DashSpec.Plugin.Input` (id `input`; the module kind `input`
  declared trusted-only; renderer ids `input_form` and `input_preview`; stdlib units
  `stdlib/input/my_view*.ds`) with the `form` and `preview` data families; the sink contract
  `IDataSink` and `DataSinkRegistry` (`src/DashSpec.Abstractions/Connectors/IDataSink.cs`); the
  source kind `SourceFromKind.Sink`
  (`src/DashSpec.Modeling.Parse/DataFlow/DataFlowTypes.fs`); the viewer-layer sink
  `ViewerLayerSink` over `ViewerPreferences` (`src/DashSpec.Execution.Runtime`); the «My view»
  Control Center section. Tests: `tests/DashSpec.Architecture.Tests/InputPluginTests.cs`,
  `tests/DashSpec.Core.Tests/DataSinkTests.cs`, `tests/DashSpec.Core.Tests/CardRowReaderTests.cs`,
  `tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs`. Not implemented: the
  masked field (no input kind for it — `ViewerInputKind` is Text, Number, Choice, Flag — and no
  test); the manual save mode (the form writes on every change and reads no `apply` property).
  No test covers the drawing of controls through the stack roles or the preview after a change of
  the viewer layer, so `input.masked-field-type`, `input.control-through-stack-role` and
  `input.preview-reads-written-layer` are enforced manually. The preview's session shows the
  card simplified (`CardPreviewApplier` and `CardDefinition.Simplified`, tests
  `CardPreviewApplierTests`; the session learns the kinds from `CardPreviewMode`, set by
  `DashSpecEmbeddedReport`). A card whose diagram the `views` switch picks is refreshed on a
  layer change too: the kind for the layer is read from the card as the session shows it
  (`DashboardSessionService.ShownCard`) — enforced manually.
language: ru-RU
tags: [dashspec, adr, input, control-center, plugins, language]

dod:
  domain: plugins
  object: input
  decision: input-module

boundaries:
  why: >-
    Control Center описан на C# и голом HTML: каждый раздел — компонент, который не использует ни
    раскладку, ни карточки, ни роли контролов стека, ни тексты. Фильтры отчёта уже типизированные
    узлы графа потоков (presentation/filter/filters-as-flow-nodes) и рисуются через роли стека, но их значение живёт только
    в состоянии сессии; потока, который сохраняет, нет. Из-за этого настройки зрителя пришлось
    сделать отдельным компонентом, а превью — отдельным кодом.
  when: >-
    Применяется к модулям `module input <id>`, подключённым как содержимое раздела Control Center.
    Перенос существующих разделов (Access, Presentation, Git, Links, Monitoring, Export) —
    отдельные решения; этот ADR вводит механизм и переносит только раздел «My view».
  where:
    include:
      - plugins/DashSpec.Plugin.Input/**
      - src/DashSpec.Composition/Plugins/Builtins/ViewerPresentationBuiltinPlugin.cs
      - plugins/DashSpec.Plugin.Admin/**
      - src/DashSpec.Abstractions/Plugins/**
      - src/DashSpec.Abstractions/Viewer/**
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashSpecEmbeddedReport.razor
      - src/DashSpec.Surface.Blazor/Services/CardPreviewMode.cs
      - src/DashSpec.Surface.Blazor/Services/DashboardSessionService.cs
      - src/DashSpec.Execution.Runtime/CardPreviewApplier.cs
      - tests/DashSpec.Architecture.Tests/InputPluginTests.cs
      - tests/DashSpec.Core.Tests/CardPreviewApplierTests.cs
      - tests/DashSpec.Core.Tests/CardSimplifiedTests.cs
      - tests/DashSpec.Core.Tests/DataSinkTests.cs
      - tests/DashSpec.Core.Tests/CardRowReaderTests.cs
    exclude:
      - src/DashSpec.Host/**

decision:
  what: >-
    Вид `input` объявляет плагин `DashSpec.Plugin.Input` через механизм видов модулей
    (language/document/module-kinds-by-plugins). Роль — consumer, как у `section`: модуль содержит
    раскладку, карточки, фильтры и потоки. Отличие одно: поток может заканчиваться приёмником
    (`sink`). Приёмник — возможность писать у коннектора: интерфейс записи рядом с
    `IDataSourceConnector`, объявляется плагином; тот же коннектор по чтению отдаёт текущие
    значения строками, поэтому форма и превью читают то же хранилище, куда форма пишет.
    Приёмник читается как источник потока: у `source` появляется вид `Sink("<id>")` рядом с `View`,
    `SqlQuery`, `SqlFile`, `Xlsx`. Источник не обязан быть SQL: карточка с таким источником не строит
    запрос и не идёт в коннектор, строки берутся из `IDataSink.ReadAsync`, дальше работают обычные
    преобразования потока. Составной источник (`InnerJoin`, `UnionAll`) из приёмника — ошибка разбора.
    Контрол — типизированный узел потока (presentation/filter/filters-as-flow-nodes); его рисует роль стека по типу
    (число — `RadzenNumeric`, список — `RadzenDropDown`, флаг — `RadzenSwitch`).
    Режим сохранения — существующее свойство `apply = auto | manual`: `auto` пишет в приёмник
    при каждом изменении, `manual` пишет по кнопке. Подписи берутся из `module texts`.
    Форма настроек зрителя — карточка вида `form`, строки которой читаются из приёмника
    `viewer_layer`; превью — карточка вида `preview` с параметром `kind`, показывающая карточку
    этого вида из отчёта по умолчанию — ту же карточку в упрощённом виде. Как переключение видов
    (`CardViewSwitchApplier`) подставляет в карточку диаграмму вида, так превью подставляет
    диаграмму нужного вида и оставляет от карточки только её: заголовок, данные и оформление,
    без переключателя видов, соседних слотов, действий по клику и локальных фильтров. Такая
    карточка раскладывается и рисуется обычным путём. Обе карточки читают слой зрителя, поэтому
    изменение видно сразу.
    Раздел Control Center объявляется как `module input`: `ControlCenterSectionDescriptor`
    получает вариант «имя модуля» рядом с вариантом «компонент»; страницу раздела рисует
    `DashSpecEmbeddedReport`.
  trade_off: >-
    Раздел описан на ds, но его приёмники и виды карточек остаются кодом плагинов: запись, доступ и
    проверка значений не выражаются языком. Разделы со своей логикой (Git sync, выпуск ключа) пока
    остаются компонентами; решение об их переносе принимается отдельно, когда у приёмника будет
    вид «действие».

alternatives:
  - id: razor-form-per-section
    option: Писать каждую настройку как Razor-компонент плагина.
    why: >-
      Форма не использует раскладку, карточки, тексты и роли стека; каждый раздел повторяет
      разметку, а превью требует отдельного кода.
  - id: sink-as-filter-extension
    option: Сохранять значение прямо в фильтре отчёта (`persist = cookie`).
    why: >-
      Фильтр — часть запроса отчёта. Запись в хост, в cookie или в WitDB — отдельный приёмник со
      своим доступом; смешение даёт отчёту право писать в хост.
  - id: write-through-data-connector
    option: Расширить `IDataSourceConnector` методом записи.
    why: >-
      Большинство коннекторов только читают (SQL Server, Postgres); возможность записи объявляется
      отдельным интерфейсом, чтобы читающий коннектор не мог быть вызван на запись.

invariants:
  - id: input.trusted-origin-only
    rule: >-
      `module input` принимается только из доверенных источников: встроенные модули плагинов и
      stdlib. Модуль из каталога отчётов (в том числе Git) даёт ошибку компиляции с указанием
      источника. Отчёт, пришедший извне, не может писать в приёмники.
    enforcement: test
  - id: input.sink-is-a-source-kind
    rule: >-
      Источник `Sink("<id>")` проходит разбор, материализацию карточки и чтение как любой вид
      источника: карточка читает строки приёмника без SQL и без коннектора; составной источник из
      приёмника даёт ошибку разбора с именем источника.
    enforcement: test
  - id: input.sink-owns-access
    rule: >-
      Каждый приёмник объявляет требуемый доступ; запись проходит проверку доступа хоста до
      вызова приёмника. Приёмник `viewer_layer` пишет только в cookie самого зрителя.
    enforcement: test
  - id: input.masked-field-type
    rule: >-
      Маскированное поле — обычный тип поля среди прочих (число, список, флаг): стек рисует его
      контролом со скрытым вводом, а строки чтения приёмника отдают маску вместо значения.
      Отдельного механизма секретов нет. Нужен только для разделов, где вводят ключи; «My view»
      полей этого типа не содержит.
    enforcement: manual
  - id: input.same-store-read-write
    rule: >-
      Строки чтения приёмника показывают значение, которое только что записано через него, без
      перезагрузки страницы.
    enforcement: test
  - id: input.invalid-value-not-written
    rule: >-
      Значение, не прошедшее проверку приёмника, не записывается и не меняет прочитанное значение;
      контрол показывает причину.
    enforcement: test
  - id: input.control-through-stack-role
    rule: >-
      Контролы формы рисуются ролями стека (`NumberInputComponent`, `ChoiceInputComponent`,
      `FlagInputComponent`); модуль не содержит разметки.
    enforcement: manual
  - id: input.form-shape-is-the-forms-own
    rule: >-
      Раскладка полей формы задаётся свойством `shape = list | table` карточки form (по умолчанию table):
      подпись из module texts стоит слева, контроль стека справа, и контроль не рисует собственную подпись.
      Раскладкой карточек (vstack, hstack) форма не управляет.
    enforcement: test
  - id: input.preview-reads-written-layer
    rule: >-
      Превью показывает карточку после изменения слоя зрителя в той же сессии без перезагрузки.
    enforcement: manual
  - id: input.preview-shows-the-kind-view
    rule: >-
      Превью показывает ту же карточку отчёта в упрощённом виде: диаграмма нужного вида берётся
      из переключателя видов карточки (или её основная диаграмма), а соседние слоты,
      переключатель видов, действия по клику и локальные фильтры в превью не попадают. Карточку
      нельзя увести с вида вкладки, и превью не подменяется сообщением «в отчёте нет такой
      диаграммы». Карточку, у которой нужный вид есть только в одном из слотов, превью
      показывает целиком, как в отчёте.
    enforcement: test

supersedes: []
superseded_by: []
depends_on:
  - target: language/document/module-kinds-by-plugins
related:
  - target: presentation/viewer/local-overrides
    kind: extends
  - target: host/control-center/plugin-owned-sections
    kind: extends
  - target: presentation/filter/filters-as-flow-nodes
    kind: extends
  - target: presentation/render-stack/renderer-resolution
    kind: complements
  - target: host/surface-blazor/embedded-report-component
    kind: extends

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/InputPluginTests.cs
        member: A_trusted_only_module_is_not_loaded_from_a_file
      role: enforces
      invariants: [input.trusted-origin-only]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/InputPluginTests.cs
        member: A_trusted_only_module_given_as_built_in_text_is_loaded
      role: enforces
      invariants: [input.trusted-origin-only]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/InputPluginTests.cs
        member: An_input_module_with_a_form_card_compiles_and_the_card_reads_its_sink
      role: enforces
      invariants: [input.sink-is-a-source-kind]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/InputPluginTests.cs
        member: The_form_is_a_table_unless_it_says_it_is_a_list
      role: enforces
      invariants: [input.form-shape-is-the-forms-own]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs
        member: a composite source over sinks names the source in the error
      role: enforces
      invariants: [input.sink-is-a-source-kind]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardRowReaderTests.cs
        member: A_sink_card_reads_the_sink_and_never_compiles_a_query_or_calls_the_connector
      role: enforces
      invariants: [input.sink-is-a-source-kind]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DataSinkTests.cs
        member: A_written_value_is_read_back_from_the_same_sink_without_reload
      role: enforces
      invariants: [input.same-store-read-write]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DataSinkTests.cs
        member: An_invalid_value_is_not_written_and_leaves_the_read_value_unchanged
      role: enforces
      invariants: [input.invalid-value-not-written]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DataSinkTests.cs
        member: The_host_refuses_a_write_when_the_caller_lacks_the_sink_access
      role: enforces
      invariants: [input.sink-owns-access]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DataSinkTests.cs
        member: Viewer_layer_declares_viewer_access_and_the_id_viewer_layer
      role: enforces
      invariants: [input.sink-owns-access]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ViewerLayerSink.cs
        member: ViewerLayerSink
      role: subject
      invariants:
        - input.sink-owns-access
        - input.same-store-read-write
        - input.invalid-value-not-written
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ViewerPreferences.cs
        member: ViewerPreferences
      role: subject
      invariants: [input.same-store-read-write, input.invalid-value-not-written]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardPreviewApplier.cs
        member: CardPreviewApplier.TryApply
      role: enforces
      invariants: [input.preview-shows-the-kind-view]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardPreviewApplierTests.cs
        member: CardPreviewApplierTests
      role: enforces
      invariants: [input.preview-shows-the-kind-view]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/DashboardSessionService.cs
        member: DashboardSessionService.ViewerTargets
      role: subject
      invariants: [input.preview-reads-written-layer, input.preview-shows-the-kind-view]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Input/Components/FormCardViz.razor
        member: FormCardViz
      role: subject
      invariants: [input.control-through-stack-role]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Dashboard/DashSpecEmbeddedReport.razor
        member: DashSpecEmbeddedReport
      role: subject
      invariants: [input.preview-reads-written-layer]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
        member: ControlCenterSectionDescriptor
      role: subject
      invariants: [input.trusted-origin-only]
---

## Раскладка формы

`	ext
shape = table

  Высота                              [ 320 ▲▼ ]
  Накопление (столбики друг на друге) [ ◯── ]
  Направление столбцов                [ Горизонтальные ▼ ]
  Легенда                             [ Сверху ▼ ]

shape = list   — контроль сам несёт подпись над собой, поля друг под другом
`

## Чтение и запись — один поток

```text
отчёт:   источник ──► преобразования ──► карточка
input:   приёмник  ──► строки ──► карточка form ──► контрол (роль стека)
            ▲                                           │ значение
            │                                           ▼
            └──────────── запись ◄── проверка ◄──── поток ──► sink

«My view»:  sink viewer_layer (cookie зрителя)
            ├─ карточка form     — читает слой, пишет слой
            └─ карточка preview  — читает тот же слой, рисует карточку вида из отчёта по умолчанию

доверие:    stdlib / встроенный плагин ──► input разрешён
            каталог отчётов / Git        ──► ошибка компиляции
```

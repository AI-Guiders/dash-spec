---
type: ADR
schema_version: 2
title: "`module input`: the report pipeline turned toward writing"
description: >-
  Вертикальный плагин добавляет вид модуля `input`. Его поток устроен как поток отчёта, но заканчивается
  приёмником, который сохраняет значение; тот же приёмник отдаёт значение обратно. Экран «My view»
  в Control Center описывается на ds: форма и превью — карточки, рендер идёт через роли стека.
status: accepted
implementation: "implemented - the plugin plugins/DashSpec.Plugin.Input, its stdlib units and tests are in the tree"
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
    `viewer_layer`; превью — карточка вида `preview` с параметром `kind`, показывающая карточку этого
    вида из отчёта по умолчанию. Обе карточки читают слой зрителя, поэтому изменение видно сразу.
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
    enforcement: test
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
    enforcement: test
  - id: input.form-shape-is-the-forms-own
    rule: >-
      Раскладка полей формы задаётся свойством `shape = list | table` карточки form (по умолчанию table):
      подпись из module texts стоит слева, контроль стека справа, и контроль не рисует собственную подпись.
      Раскладкой карточек (vstack, hstack) форма не управляет.
    enforcement: test
  - id: input.preview-reads-written-layer
    rule: >-
      Превью показывает карточку после изменения слоя зрителя в той же сессии без перезагрузки.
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
  - target: host/host-telemetry/embedded-report-host-and-witdb-self-monitoring
    kind: extends

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
        member: ControlCenterSectionDescriptor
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
        file: src/DashSpec.Execution.Runtime/ViewerPreferences.cs
        member: ViewerPreferences
      role: subject
      invariants: [input.same-store-read-write, input.invalid-value-not-written]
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

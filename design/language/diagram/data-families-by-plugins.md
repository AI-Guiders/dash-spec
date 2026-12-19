---
type: ADR
schema_version: 2
title: "Data families are declared by plugins; the card pipeline does not switch on a closed list"
description: >-
  Семейство данных карточки (chart, table, scalar, matrix, gantt, …) объявляется дескриптором:
  идентификатор, построитель типизированной нагрузки из строк, рендерер по умолчанию, признаки
  раскладки. Конвейер карточки не перечисляет семейства; пять встроенных идут тем же путём, что и
  семейство плагина. Неизвестное семейство — ошибка, а не молчаливый `chart`.
status: accepted
implementation: >-
  Implemented. `DataFamilyRegistry` (src/DashSpec.Modeling.Parse/Diagram/DataFamilyRegistry.fs:
  `declare`, `resolve`, `known`, `isDeclared`) holds the five built-in families (`chart`, `table`,
  `scalar`, `matrix`, `gantt`); plugins declare their own families through
  `DataFamilyRegistry.declare` (plugins/DashSpec.Plugin.Input/FormFamily.cs — `form`,
  PreviewFamily.cs — `preview`); `DiagramKindRegistry.registerPluginKind` takes the family id as a
  string and resolves it in the registry. Tests —
  tests/DashSpec.Modeling.Parse.Tests/DataFamilyTests.fs.
language: ru-RU
tags: [dashspec, adr, language, plugins, cards, rendering]

dod:
  domain: language
  object: diagram
  decision: data-families-by-plugins

boundaries:
  why: >-
    Семейство — закрытое F#-перечисление `DiagramDataFamily` (Chart, Table, Scalar, Matrix, Gantt),
    на него ссылаются около 25 файлов. `CardRenderService` дважды (карточка и интерьерный слот)
    выбирает ветку `switch` по семейству, и каждая ветка заполняет своё поле `CardRenderResult`
    (`Chart`, `Table`, `Matrix`, `Gantt`, `Number`, плюс `Detail*` и `*Presentation`): полей больше
    десяти, и каждое новое семейство добавило бы ещё. `DiagramKindRegistry.registerPluginKind`
    превращает любую неизвестную строку семейства в `Chart` без сообщения. Плагин не может принести
    семейство, не правя ядро рендеринга; поэтому раздел настроек, форма и подобное приходится писать
    Razor-компонентами вне конвейера карточек.
  when: >-
    Применяется к каждому семейству данных: пять встроенных переводятся по одному, затем плагины
    объявляют свои. Виды диаграмм (`heatmap`, `line`, …) остаются как есть: вид принадлежит семейству,
    семейство объявляется отдельно.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Diagram/**
      - src/DashSpec.Surface.Blazor/Services/Rendering/**
      - src/DashSpec.Viz/**
      - src/DashSpec.Composition/Plugins/VizPluginRegistry.cs
      - src/DashSpec.Abstractions/Viz/**
      - plugins/viz/**
    exclude:
      - connectors/**

decision:
  what: >-
    Семейство описывает дескриптор `DataFamily<'T>`: `Id` (строка), `Build: FamilyBuildContext -> 'T`
    (строки, определение диаграммы и презентация → типизированная нагрузка), `DefaultRenderer`
    (идентификатор рендерера), `Layout` (занимает ли карточка ширину, как сегодня `Table`, `Matrix`,
    `Gantt`) и свойства диаграмм семейства. Регистрация возвращает `FamilyKey<'T>`. Идентичность
    семейства (id, свойства, требуемые роли, признаки раскладки) живёт в слое языка и заменяет
    перечисление строковым значением `DataFamilyId`; построитель нагрузки живёт в слое выполнения,
    потому что типы нагрузки (`ChartPayload`, `TablePayload`, …) лежат там.
    `CardRenderResult` хранит одну нагрузку и id семейства; рендерер читает её по ключу
    `card.Payload(key)` как `'T`, без приведения; стирание типа — внутри `CardRenderResult`.
    `CardRenderService` выбирает построитель по id семейства из реестра и не содержит `switch` по
    семействам; общий каркас карточки (`Placement`, `BoundFilters`, `ClickBehaviour`, …) собирается
    один раз, а не повторяется в каждой ветке.
    Каждое из пяти встроенных семейств объявляется тем же дескриптором; перевод идёт по одному,
    после каждого — зелёные тесты. Объявление семейства с неизвестным id в `registerPluginKind` —
    ошибка с перечнем известных семейств.
  trade_off: >-
    Миграция затрагивает общий путь отрисовки: `CardRenderResult` читают все рендереры (ChartJs,
    Radzen, ECharts, Export, Commands). Поэтому поля `Chart`/`Table`/… остаются на время перехода и
    заполняются из нагрузки, пока рендерер не переведён; удаляются, когда читателей нет. Свойства
    презентации, детальный вид (`Detail*`) и клики семейство описывает своей нагрузкой, а не общими
    полями ядра.

alternatives:
  - id: keep-closed-enum
    option: Оставить перечисление и добавлять в него значения (`Form`) правкой ядра.
    why: >-
      Каждое новое семейство требует правки двух `switch`, `CardRenderResult` и ~25 файлов; плагин
      не может принести семейство сам, что противоречит микроядру (language/construct/pluggable-compiler-microkernel-and-value-types).
  - id: form-as-table-renderer
    option: Рисовать форму рендерером семейства `table` над читающим адаптером приёмника.
    why: >-
      Обходит ограничение, но не снимает его: нагрузка формы (контролы, запись) не является таблицей,
      и каждое такое обходное решение закрепляет закрытый список.
  - id: untyped-payload
    option: Хранить нагрузку как `object` и приводить в рендерере.
    why: >-
      Тип ошибки переносится из компиляции в рантайм; тот же принцип, по которому нетипизированный
      `AddUnitKind` удалён (language/document/module-kinds-by-plugins).

invariants:
  - id: data-families.synthetic-family-end-to-end
    rule: >-
      Синтетическое семейство, объявленное в тесте с произвольным id, проходит все этапы: диаграмма
      этого семейства разбирается, `CardRenderService` строит нагрузку его построителем, рендерер
      получает её как `'T`. Ни один этап не сравнивает id семейства плагина со строковой константой.
    enforcement: test
  - id: data-families.unknown-family-fails
    rule: >-
      Вид диаграммы, объявленный с неизвестным семейством, даёт ошибку со списком известных
      семейств; он не становится `chart`.
    enforcement: test
  - id: data-families.no-switch-on-family
    rule: >-
      В `CardRenderService` нет `switch` и `is` по значениям семейств; выбор идёт через реестр
      по id.
    enforcement: test
  - id: data-families.payload-typed
    rule: >-
      Нагрузка читается по `FamilyKey<'T>` как `'T`; повторное объявление id с другим `'T` — ошибка.
    enforcement: test
  - id: data-families.builtins-same-path
    rule: >-
      Каждое встроенное семейство объявлено тем же дескриптором, что и семейство плагина; после
      перевода каждого все существующие наборы тестов проходят без изменений ожиданий.
    enforcement: test
  - id: data-families.layout-from-descriptor
    rule: >-
      Раскладка по умолчанию (ширина карточки) берётся из признаков семейства в дескрипторе, а не из
      списка `Table or Matrix or Gantt`.
    enforcement: test

supersedes: []
superseded_by: []
depends_on:
  - target: language/document/module-kinds-by-plugins
related:
  - target: plugins/input/input-module
    kind: complements
  - target: plugins/viz/vertical-viz-plugins
    kind: extends
  - target: presentation/render-stack/stack-choice-and-theme-token
    kind: extends

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Diagram/DiagramKindRegistry.fs
        member: DiagramKindRegistry.registerPluginKind
      role: subject
      invariants: [data-families.unknown-family-fails, data-families.layout-from-descriptor]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Rendering/CardRenderService.cs
        member: CardRenderService
      role: subject
      invariants: [data-families.no-switch-on-family, data-families.synthetic-family-end-to-end]
---

## Схема

```
объявление семейства (плагин или ядро)
   │  DataFamily<'T> { Id; Build; DefaultRenderer; Layout; свойства }
   ▼
реестр семейств ──► FamilyKey<'T>
   │
   ├─ слой языка:    DataFamilyId, свойства и роли вида диаграммы, признаки раскладки
   └─ слой выполнения: Build (строки → 'T)

карточка ──► CardRenderService
   каркас карточки (общий) + реестр.Build(id) ──► CardRenderResult { FamilyId; Payload }
                                                        │
рендерер ──► card.Payload(key) : 'T   (без приведения)
```

Порядок перевода: синтетическое семейство в тесте, затем `Scalar` (простейшее), `Table`, `Chart`,
`Matrix`, `Gantt`. После каждого семейства — зелёные наборы Parse, Core, Architecture, Compilation.

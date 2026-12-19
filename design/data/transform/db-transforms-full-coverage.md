---
type: ADR
schema_version: 2
title: "Composite sources — join/union как конструкторы источников, window как линейный db-шаг"
description: >-
  Непокрытые db-примитивы (JOIN, UNION, оконные функции) закрываются без дерева пути: join и union
  становятся конструкторами источников в `source <id> = <Origin> { … }`, а `window` — обычным
  линейным шагом словаря db-трансформаций.
status: accepted
implementation: >-
  Composite-источники реализованы: `SourceOrigin` (варианты `Leaf` — view / sql / xlsx / data sink,
  `InnerJoin`, `LeftJoin`, `RightJoin`, `FullJoin`, `UnionAll`) и `JoinCondition` в
  src/DashSpec.Modeling.Parse/DataFlow/DataFlowTypes.fs. FROM для композита собирает `CompositeSql`
  (fromClause / selectBody); его используют `ManagedViews` (src/DashSpec.Modeling.Parse/DataFlow/ManagedViews.fs),
  `DocumentFlowMaterializer` и `FlowCardExecution` (src/DashSpec.Execution.Runtime). Тип композита выводит
  `TypeInference.resolveCompositeSources` (data/transform/port-type-inference). Разбираются обе авторские
  формы — новая (`source <id>[: RowType] = <Origin> { … }`) и легаси (`from view|sql|xlsx` в теле с блоком
  `ports`), обе дают `SourceOrigin.Leaf`. Тесты: tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs
  (новая форма Leaf / InnerJoin / UnionAll, ошибки композиции, sink как источник),
  tests/DashSpec.Execution.Compilation.Tests/ManagedViewsEmitterTests.cs (join и union в SQL),
  tests/DashSpec.Modeling.Parse.Tests/TypeInferenceTests.fs (синтез типа композита). Не внедрены: шаги
  `window`, `limit`, `take` (файлов window.ds, limit.ds, take.ds и SQL-обёртки `OVER` в коде нет); громкая
  диагностика для трансформера с несколькими inbound-рёбрами (`DataFlowPathResolver.walk` молча берёт ребро
  в дефолтный входной порт, иначе первое); проверка обязательного типа у листового источника — только для
  сторон композита (DFLOW013). Имена в тексте решения отличаются от кода: `DashflowPathResolver` →
  `DataFlowPathResolver`, `DashflowExecutionPath` → `DataFlowExecutionPath`, метода `ResolveFrom` нет —
  см. строки «Сейчас» в теле.
language: ru-RU
tags: [dashspec, adr, transform, dashflow]

dod:
  domain: data
  object: transform
  decision: db-transforms-full-coverage

boundaries:
  why: >-
    `data/views/managed-views` зафиксировало: словарь db-трансформаций линеен и одно-табличен
    (WHERE / GROUP BY + агрегаты / ORDER BY / LIMIT / проекция / DISTINCT), а граница ручных view
    — функция покрытия примитивов. Непокрытое: оконные функции, UNION, JOIN (inner/left/right/
    full). Рабочий план (`db-transforms-full-coverage-implementation-map`) изначально выбрал
    путь «сразу дерево»: путь исполнения превращается в дерево
    `DashflowPathNode = Source | Steps(inputs[])`, join/union становятся fan-in-трансформерами,
    инверсия G⁻¹ через fan-in запрещается; развилка вынесена в открытые вопросы плана. Разведка по
    коду (2026-11-09) уточнила картину: путь — уже линейный одноправый спуск
    (`DashflowPathResolver.walk`; при нескольких inbound-рёбрах трансформер молча берёт
    дефолтный порт или первый линк — fan-in не поддерживается, а маскируется); drill идёт по G⁻¹
    от диаграммы к источнику (`DashflowExecutionPath`: `(Source, Transformers[])`, ровно один
    источник; инверсия — разворот цепочки; «шаг без обратной операции делает инверсию
    невозможной» — уже зафиксированный принцип); источник — самодостаточная граница
    (`DashflowSourceDef` несёт provider, from, time_zone, output-порт и row-type), всё ниже
    границы инверсии не подлежит и не требует.
  when: >-
    Применяется к db-слою потока: composite-источники (join/union) и шаг `window`. Границы v1:
    constituent — только простой источник (view/sql); композиция композиций и композиция с
    трансформером поверх ветки не выразимы; join после трансформаций не выразим; cross-db не
    существует как случай. Не входит: рантайм-склейка потоков (`merge`, `lookup`) — отдельное
    решение про fan-in в батч-исполнителе; интерактивный top-фильтр (`filter … top`, query-time TOP
    в `ResolveTableLimit`) — другая ось (автор ↔ пользователь).
  where:
    include:
      - src/DashSpec.Modeling.Parse/DataFlow/DataFlowTypes.fs
      - src/DashSpec.Modeling.Parse/DataFlow/CompositeSql.fs
      - src/DashSpec.Modeling.Parse/DataFlow/TransformDeclarationParser.fs
      - src/DashSpec.Modeling.Parse/DataFlow/DataFlowPathResolver.fs
      - src/DashSpec.Modeling.Parse/DataFlow/TypeInference.fs
      - src/DashSpec.Modeling.Parse/Types/RowTypeSchemaBridge.fs
      - src/DashSpec.Execution.Compilation/Views/ManagedViewsEmitter.cs
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs
      - tests/DashSpec.Modeling.Parse.Tests/TypeInferenceTests.fs
      - tests/DashSpec.Execution.Compilation.Tests/ManagedViewsEmitterTests.cs
    exclude: []

decision:
  what: >-
    Join и union — конструкторы источников, не шаги: fan-in-трансформер не вводится, дерево пути
    не вводится; window — обычный линейный db-шаг. Блок `source` получает вторую форму —
    композицию двух уже объявленных источников. Единая поверхность
    `source <id> [: RowType] = <Origin> { params }`, где `Origin ::= View(dotted) | SqlQuery(raw)
    | SqlFile(path) | Xlsx(path) | Sink(id) | InnerJoin(a, b) | LeftJoin(a, b) |
    RightJoin(a, b) | FullJoin(a, b) | UnionAll(a, b)`; одна грамматическая продукция вместо `from view/sql/xlsx`,
    ключевое слово `from` исчезает. Листья: аннотация `: RowType` обязательна, `use provider` и
    `time_zone` — в теле. Композиты: аннотация опциональна (тип синтезируется по правилам
    `data/transform/port-type-inference`; явная — верифицируемый контракт), provider/time_zone
    наследуются от constituent'ов с assert'ами, тело — только условие склейки; аргументы
    композитных конструкторов — только простые источники (v1-граница). Легаси-формы
    транспилируются при чтении, без окна двойной поддержки. В IR `SourceFrom` заменяется одним
    размеченным объединением `SourceOrigin`; отдельная сущность «SourceConstructor» не вводится.
    Граф не меняется: резолвер пути останавливается на любом источнике, ссылки на constituent'ов
    — поля определения источника, а не рёбра `FlowLink`; путь остаётся линейным
    `(Source, Transformers)`, fan-in существует только как данные внутри источника. Семантика:
    провайдер один и time_zone один (несовпадение — громкий assert на парсинге, cross-db не
    существует как случай); join — слияние схем с квалификацией `l.`/`r.` при конфликте имён,
    union — идентичный терминальный row-type обеих веток; тип композитного источника выводит
    компилятор, явная аннотация — верифицируемый контракт; вывод типа из базы — режим
    инструмента, а не среды компиляции. SQL-лицо и управляемые артефакты меняются только в
    сборке FROM (`CompositeSql`, `ManagedViews`): composite source даёт
    `FROM <l> l <KIND> JOIN <r> r ON l.k = r.k` или
    `(SELECT … FROM l) UNION ALL (SELECT … FROM r)`; bound-колонка резолвится по схеме composite
    source, владение определяется схемой, а не позицией — свапа веток нет. `window` — декларация в
    `Std.Transformations.Database` с `type_effect = extend` и `locality = database`, SQL —
    обёртка `SELECT w.*, <OVER-expr> FROM (<chain>) w`; runtime-лица нет. Первые N — пара по
    образцу order/sort: `limit` (db) и `take` (runtime); это не интерактивный top-фильтр. В
    словаре `join` — только db: декларации в `Std.Transformations` не имеет; рантайм-склейка, если
    понадобится, получает собственное имя (`merge`, `lookup`) и отдельное решение. G⁻¹ разворачивает
    только post-source цепочку трансформеров: join/union стоят ниже границы источника и не
    инвертируются, drill-клик на composite source уходит фильтром в тот же joined-артефакт —
    открытый вопрос плана о запрете G⁻¹ через fan-in закрывается устранением самого случая.
    Дерево `DashflowPathNode` и сборка веток в резолвере не реализуются, путь остаётся линейным
    (`DataFlowExecutionPath`: один источник и цепочка трансформеров). Трансформер с несколькими
    inbound-рёбрами от разных upstream-веток
    получает громкую диагностику вместо молчаливого выбора первого/дефолтного порта.
  trade_off: >-
    Join после трансформаций не выразим (агрегат по A к сырым B не приджойнить) — осознанная
    v1-граница; продуктовый корпус таких паттернов не использует. Composite-источник живёт в
    плоскости источника: его не видно как узел графа флоу, авторский UI показывает цепь от него
    как обычную цепь. В обмен ядро не усложняется — ни дерева пути, ни скопированных параметров,
    ни свапа веток, — а drill работает на joined/union-диаграммах строже, чем вариант «запретить
    G⁻¹».

alternatives:
  - id: path-tree-with-fan-in-transformers
    option: >-
      «Сразу дерево»: путь исполнения становится деревом `DashflowPathNode = Source | Steps(inputs[])`,
      join/union — fan-in-трансформеры (первоначальный путь рабочего плана).
    why: >-
      Мотивация — fan-in трансформеров — исчезает: join/union стоят ниже границы источника. Дерево
      несло бы скопированные параметры, своп веток и запрет инверсии; ядро остаётся простым, а
      поведение пути — байт-в-байт прежним.
  - id: forbid-inverse-through-fan-in
    option: "Запретить инверсию G⁻¹ через fan-in (открытый вопрос 2 рабочего плана)."
    why: >-
      Закрыт не запретом, а устранением самого случая: join/union не требуется инвертировать
      никогда. Запрет был бы слабее — drill не работал бы на joined/union-диаграммах.

invariants:
  - id: db-coverage.join-union-are-source-constructors
    rule: >-
      Join и union — варианты `SourceOrigin` (конструкторы источников), не шаги: fan-in-трансформер
      и дерево пути не вводятся.
    enforcement: test
  - id: db-coverage.composite-sql-from
    rule: >-
      Composite source даёт `FROM <l> l <KIND> JOIN <r> r ON l.k = r.k` или
      `(SELECT … FROM l) UNION ALL (SELECT … FROM r)` с каноническим проекционным списком.
    enforcement: test
  - id: db-coverage.composite-args-simple-sources
    rule: >-
      Аргументы композитных конструкторов — только простые источники (v1-граница); композиция
      композиций не выразима.
    enforcement: test
  - id: db-coverage.composite-type-inferred
    rule: >-
      Тип композитного источника выводит компилятор (алгебра композиции из типов constituent'ов);
      явная аннотация — верифицируемый контракт.
    enforcement: test
  - id: db-coverage.path-stays-linear
    rule: >-
      Граф и путь не меняются: резолвер пути останавливается на любом источнике (композитном в том
      числе); ссылки на constituent'ов — не рёбра `FlowLink`; путь остаётся линейным
      `(Source, Transformers)`.
    enforcement: manual
  - id: db-coverage.one-provider-one-timezone
    rule: >-
      Провайдер один и time_zone один у обоих constituent'ов; несовпадение — громкий assert на
      парсинге; cross-db не существует как случай.
    enforcement: manual
  - id: db-coverage.leaf-type-required
    rule: >-
      У листового источника аннотация `: RowType` обязательна — граница типизации не бывает
      нетипизированной.
    enforcement: manual
  - id: db-coverage.typing-not-from-database
    rule: >-
      Вывод типа из базы — режим инструмента (`dsc infer rows` эмитит ports-блок в корпус), а не
      среды компиляции: компиляция детерминирована и не зависит от доступа к БД.
    enforcement: manual
  - id: db-coverage.join-is-db-only
    rule: >-
      Слово `join` в DSL всегда означает SQL-склейку на источнике: в `Std.Transformations`
      декларации `join` нет; рантайм-склейка получает собственное имя (`merge`, `lookup`) и
      отдельное решение.
    enforcement: manual
  - id: db-coverage.no-branch-swap
    rule: >-
      Владение колонкой определяется схемой источника, а не позицией; свопа веток нет; неоднозначное
      имя — квалификация по владельцу или громкая диагностика.
    enforcement: manual
  - id: db-coverage.window-linear-db-step
    rule: >-
      `window` — декларация в `Std.Transformations.Database` (`type_effect = extend`,
      `locality = database`), SQL — обёртка `SELECT w.*, <OVER-expr> FROM (<chain>) w`; runtime-лица
      нет.
    enforcement: manual
  - id: db-coverage.limit-take-pair
    rule: >-
      Первые N — авторские трансформации `limit` (db, `locality = database`) и `take` (runtime,
      `locality = runtime`) с `param n: int`; интерактивный `filter … top` — другая ось (автор ↔
      пользователь) и остаётся в `ResolveTableLimit`.
    enforcement: manual
  - id: db-coverage.inverse-only-post-source
    rule: >-
      G⁻¹ разворачивает только post-source цепочку трансформеров; join/union стоят ниже границы
      источника и не инвертируются; drill-клик на composite source уходит фильтром в тот же
      joined-артефакт.
    enforcement: manual
  - id: db-coverage.fan-in-loud-diagnostic
    rule: >-
      Трансформер с несколькими inbound-рёбрами от разных upstream-веток получает громкую
      диагностику; молчаливый выбор первого/дефолтного порта не допускается.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/views/managed-views
    kind: extends
  - target: data/transform/port-type-inference
    kind: extends
  - target: presentation/filter/options-data-domain
    kind: complements
  - target: presentation/filter/filters-as-flow-nodes
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/DataFlowTypes.fs
        member: SourceOrigin
      role: enforces
      invariants:
        - db-coverage.join-union-are-source-constructors
        - db-coverage.path-stays-linear
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/CompositeSql.fs
        member: CompositeSql
      role: enforces
      invariants: [db-coverage.composite-sql-from]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/Views/ManagedViewsEmitter.cs
        member: ManagedViewsEmitter.Emit
      role: enforces
      invariants: [db-coverage.composite-sql-from]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/DataFlowPathResolver.fs
        member: walk
      role: enforces
      invariants: [db-coverage.path-stays-linear]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/TypeInference.fs
        member: TypeInference.resolveCompositeSources
      role: enforces
      invariants: [db-coverage.composite-type-inferred]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/TransformDeclarationParser.fs
        member: TransformDeclarationParser
      role: subject
      invariants:
        - db-coverage.window-linear-db-step
        - db-coverage.limit-take-pair
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/QueryCompiler.cs
        member: ResolveTableLimit
      role: subject
      invariants: [db-coverage.limit-take-pair]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs
        member: new-form InnerJoin source parses with join condition
      role: enforces
      invariants: [db-coverage.join-union-are-source-constructors]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs
        member: new-form UnionAll source parses with empty body
      role: enforces
      invariants: [db-coverage.join-union-are-source-constructors]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs
        member: a composite source over sinks names the source in the error
      role: enforces
      invariants: [db-coverage.composite-args-simple-sources]
    - anchor:
        family: code
        file: tests/DashSpec.Execution.Compilation.Tests/ManagedViewsEmitterTests.cs
        member: Composite_join_emits_native_join_from
      role: enforces
      invariants: [db-coverage.composite-sql-from]
    - anchor:
        family: code
        file: tests/DashSpec.Execution.Compilation.Tests/ManagedViewsEmitterTests.cs
        member: Composite_union_wraps_into_derived_table
      role: enforces
      invariants: [db-coverage.composite-sql-from]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/TypeInferenceTests.fs
        member: two composite joins with identical shape share one synthesized type without suffix
      role: enforces
      invariants: [db-coverage.composite-type-inferred]
---

## Грамматика composite source

```text
// листовые источники — происхождение конструктором, тип обязателен
source activity_raw: FiveMinActivityRow = View(demo.v_activity_buckets) {
  use provider infer
  time_zone = utc
}

source users_raw: UserRow = View(demo.v_users) {
  use provider infer
  time_zone = utc
}

// композитные — конструктор склейки в origin-позиции, тело несёт условие
source activity_joined: InnerJoin(activity_raw, users_raw) {
  on = user_id                    // колонка есть в схемах обеих сторон
}

source enriched: LeftJoin(launches_raw, apps_ref) {
  left_key = app_guid
  right_key = app_id
}

source by_host_day: InnerJoin(usage_raw, hosts_ref) {
  on = host_name, usage_date      // составной ключ — список
}

// симметричное слияние: тип = контракт соответствия сторон; тело опционально
source all_events: UnionAll(events_2025, events_2026)
```

Единая поверхность: `source <id> [: RowType] = <Origin> { params }`.

Сейчас: провайдер можно задать один раз на уровне потока (`provider = infer` —
samples/demo/flows/demo-report.ds), а data sink — листовой источник:
`source layer: SinkRow = Sink(viewer_layer) { use provider infer }`
(tests/DashSpec.Modeling.Parse.Tests/Fixtures/dataflow/sink_source.ds). Легаси-форма `from view …` с
блоком `ports` тоже разбирается.

## Origin как размеченное объединение

```fsharp
type SourceOrigin =
    | Leaf of kind: SourceFromKind * value: string * sheet: string option
    | InnerJoin of left: string * right: string * cond: JoinCondition
    | LeftJoin of left: string * right: string * cond: JoinCondition
    | RightJoin of left: string * right: string * cond: JoinCondition
    | FullJoin of left: string * right: string * cond: JoinCondition
    | UnionAll of left: string * right: string
type JoinCondition =
    { On: string list
      LeftKey: string list
      RightKey: string list }
```

Сейчас (src/DashSpec.Modeling.Parse/DataFlow/DataFlowTypes.fs): листовые происхождения — не отдельные
варианты, а `Leaf` с видом `SourceFromKind` (View, SqlQuery, SqlFile, Xlsx, Sink). При конфликте имён
полей join-композита имена полей правой стороны получают префикс `r.`, поля левой стороны остаются без
префикса (`TypeInference.resolveCompositeSources`).

«SourceConstructor» как отдельная сущность не вводится — это варианты DU плюс маленький AST-узел
Origin-выражения в парсере (ident + опциональные args), одна продукция. `paramContract`-механика
сюда не тянется: у композита нет параметров-портов.

## Граф не меняется

- Резолвер пути останавливается на любом source — композитном в том числе; рёбра
  composite → constituents никто никогда не проходит (инверсии и drill через источник не
  существует).
- Ссылки на constituent'ов — **не рёбра `FlowLink`**, а поля определения источника;
  `FlowGraph.typeCheck` их не видит.
- `ResolvedPath { Source; Transformers }` и C#-твин остаются линейными — среза «дерево пути» не
  существует.

Fan-in существует только как данные внутри источника. Будущие runtime merge/lookup — отдельная
история про батч-исполнитель, сюда не подмешиваются.

Потребители композита: FROM-композиция в `ManagedViewsEmitter` / `QueryCompiler` (резолвит
constituent'ов через `module.Sources`) и схема-алгебра в type inference (`RowTypeSchemaBridge`).
Сейчас: FROM собирает `CompositeSql` (пользуются `ManagedViews`, `DocumentFlowMaterializer`,
`FlowCardExecution`), тип композита выводит `TypeInference.resolveCompositeSources`.
Assert'ы на парсинге: provider/time_zone constituent'ов совпадают, аргументы — простые source,
ключи `on` существуют в обеих схемах (проверка — при доступной схеме типов).

Blast radius: DU типов потока, парсер Origin + транспиляция легаси, C#-твин
`DashflowSourceDefinition` + маппер, `ManagedViewsEmitter` / `QueryCompiler`, диагностики.
Резолвер пути — не трогается.

## Семантика

- **Провайдер один**: `activity_joined` наследует провайдер обоих constituent'ов; несовпадение
  (включая infer vs named, резолвящихся в разных) — громкий assert на парсинге.
- **time_zone один**: у обоих constituent'ов совпадает (или у обоих не заявлен).
- **Схема**: join — слияние схем с квалификацией `l.`/`r.` при конфликте имён (row-type composite
  синтезируется по правилам `data/transform/port-type-inference`); union — идентичный терминальный
  row-type обеих веток (typecheck на объявлении), канонический порядок колонок = поля row-type.
- **Вложенность**: constituent — только простой source (view/sql). Расширяется позже отдельным
  решением в духе «мощность = покрытие узлов» (`data/views/managed-views`).
- **Типизация границы** (уточнение 2026-11-09): явный `rows` у source обязателен по определению;
  парсер на момент решения молча допускал пустой `OutputRowType` — добавляется валидация; живой
  корпус уже носит `ports { output stream raw: <Type> }` на source'ах. Вывод типа из базы — режим
  инструмента (`dsc infer rows`: инструмент смотрит схему view/запроса и **эмитит** ports-блок в
  corpus), не среды компиляции: корпус самодостаточен, компиляция детерминирована и не зависит от
  доступа к БД; расхождение схемы базы с corpus ловит верификация (recommend-режим в духе
  `data/views/managed-views`), не тихая подмена типов. Composite source — единственный, чей тип
  компилятор выводит сам. Join требует: колонка `on` существует по обе стороны, типы ключей
  сравнимы.
- **Авторская поверхность** (предложение 2026-11-09; расширено — `from view` / `from sql` тоже
  дографовой эры): у source по определению нет input'ов и ровно один output (парсер уже запрещает
  иное), поэтому тип несёт аннотация, а порт-блок исчезает: имя единственного порта — украшение,
  ссылки на source в линках работают без порт-скобки. Легаси-формы транспилируются при чтении
  (прецедент `presentation/filter/options-data-domain` — transpile legacy on read, без dual
  support); миграция корпуса механическая.
- **Словарь: `join` — только db** (по образцу order/sort-сплита). Join живёт ниже слоя
  трансформаций (конструктор источника) и в `Std.Transformations` декларации не имеет.
  Рантайм-склейка потоков, если понадобится, получает собственное имя в
  `Std.Transformations.Runtime` — кандидаты `merge` (симметричное слияние, аналог union) и
  `lookup` (обогащение по ключу из справочника); G⁻¹ и QueryCompiler её не касаются (рантайм — за
  границей drill-инверсии).

## SQL-лицо и управляемые артефакты

Меняется только построение FROM: composite source даёт `FROM <l> l <KIND> JOIN <r> r ON l.k = r.k`
или `(SELECT … FROM l) UNION ALL (SELECT … FROM r)` с каноническим проекционным списком. Flat
VIEW, iTVF (bound-параметр → инлайнимая функция с фильтром ДО агрегации), content-addressed имена
работают поверх composite source без модификаций: цепь по-прежнему линейна, фильтр по-прежнему
WHERE над FROM.

Bound-фильтры (param-порты с ColumnBinding — `presentation/filter/filters-as-flow-nodes`): колонка
резолвится по схеме composite source; неоднозначное имя (есть в обеих ветках) — квалификация по
владельцу или громкая диагностика, если владелец не определим схемой. Владение определяется схемой
источника, не позицией.

## Шаг `window`

`window` — декларация в `Std.Transformations.Database` (тот же механизм, что summarize/order):
`type_effect = extend` (новая колонка), `locality = database`; параметры
`func = running_sum|running_avg|running_count|rank|row_number`, `value`, `partition`,
`order = col [asc|desc]`, `as`. SQL — обёртка `SELECT w.*, <OVER-expr> FROM (<chain>) w` поверх
скомпилированной цепи. Runtime-лица нет — инвариант послойности (db-шаги — голова цепи) уже
закрыт оператором (2026-11-08).

Сейчас: шаг `window` не внедрён — в stdlib нет `window.ds`, SQL-обёртки `OVER` в коде нет; правило
остаётся.

## Первые N — пара слов по образцу order/sort

| | db | runtime |
|---|---|---|
| сортировка | `order` | `sort` |
| первые N | **`limit`** | **`take`** |

Закономерность пары: db-слово — SQL-естественное (order → ORDER BY, limit → LIMIT/TOP),
runtime-слово — бытовое (sort, take).

- `database/limit.ds` — `locality = database`, `param n: int`; SQL-лицо — `TOP N` / `LIMIT N` в
  компилируемой цепи. В view-цепи пара `order` + `limit` уходит во внутренний подзапрос (VIEW не
  несёт ни ORDER BY, ни осмысленный LIMIT).
- `runtime/take.ds` — `locality = runtime`, `param n: int`; первые N строк батча, когда SQL-лица
  нет.
- **Не путать с интерактивным top-фильтром**: `filter … top` — виджет читателя, его query-time TOP
  остаётся в `ResolveTableLimit` (`QueryCompiler`); `limit n` — авторская трансформация,
  фиксированное свойство цепи. Одна ось — автор ↔ пользователь, в отличие от оси db ↔ runtime.
- `limit` без предшествующего `order` — легально: «первые N» по естественному порядку хранения
  источника — законное намерение (какие именно строки — забота автора, не языка). Пара
  `order` + `limit` — для осмысленного топа.

Сейчас: шаги `limit` и `take` не внедрены — файлов `database/limit.ds` и `runtime/take.ds` нет; правило
остаётся.

## G⁻¹ и drill — решено конструктивно, запрета нет

Join/union стоят **ниже границы источника** — инвертировать их не требуется никогда: G⁻¹
разворачивает только post-source цепочку трансформеров, как сегодня. Дрилл-клик по диаграмме на
composite source работает: клик уходит фильтром в тот же joined-артефакт. Тем самым открытый
вопрос 2 плана («подтвердить запрет G⁻¹ через fan-in») закрывается не запретом, а устранением
самого случая. Риск плана «инверсия G⁻¹ через fan-in запрещена» снимается.

## Пересмотр решения «сразу дерево» (2026-11-08)

Дерево `DashflowPathNode` и сборка веток в резолвере не реализуются — мотивация (fan-in
трансформеров) исчезла. `DashflowExecutionPath` остаётся линейным record'ом; поведение
байт-в-байт прежнее. Срезы плана 2 (дерево) и 4 в части скопов `@l_`/`@r_` (веток нет — один
аллокатор параметров) выпадают; срез 3 (спеки) заменяется composite-source + `WindowStepSpec`.

Словарь `Std.Transformations` и ParamContract — без изменений; `window` приносит свой контракт с
собой.

Сейчас имена в коде: `DashflowPathResolver` → `DataFlowPathResolver`, `DashflowExecutionPath` →
`DataFlowExecutionPath`, `DashflowSourceDef` → `DataFlowSourceDef`; метода `ResolveFrom` нет — FROM для
композита собирает `CompositeSql`.

## Fan-in на трансформерах — не выразим, и не должен маскироваться

Резолвер пути при нескольких inbound-рёбрах молча выбирает первый/дефолтный. Поскольку fan-in
легитимен только как composite source, резолвер получает громкую диагностику для трансформера с
несколькими inbound-рёбрами от **разных upstream-веток** (легаси-случай «несколько рёбер в один
порт» из вложенных флоу — отдельно проверить на живом корпусе перед включением; если корпус
пользуется — диагностика только при расхождении source-листьев).

Сейчас: диагностики нет — при нескольких inbound-рёбрах резолвер берёт ребро, ведущее в дефолтный входной
порт трансформера, иначе первое (`DataFlowPathResolver.walk`); инвариант
`db-coverage.fan-in-loud-diagnostic` не внедрён.

---
type: ADR
schema_version: 2
title: "Группировка и порядок — runtime-шаги потока; сводка — отдельный database-шаг"
description: >-
  Группировка строк таблицы — runtime-шаг `group { by }` (строки остаются строками, группы едут в табличный
  payload); сводка — database-шаг `summarize { by, agg, value, distinct }`; порядок — два шага, `order`
  (database) и `sort` (runtime); носитель шага задаёт его объявление в словаре.
status: accepted
implementation: >-
  Реализовано. Группировка — runtime-шаг `group { by }` (объявление
  src/DashSpec.Modeling.Parse/stdlib/transforms/runtime/group.ds): `GroupByBatchTransform.Apply`
  (src/DashSpec.Execution.Runtime) стабильно упорядочивает батч по ключу и собирает смежные группы
  (`RowGroupRun`: ключ, смещение, длина; `TypedRowBatch.WithGroups`), шаг диспетчеризует
  `DataFlowBatchExecutor.ApplyStep`; группы едут в табличный payload (`TablePayload.GroupRuns`,
  `GroupFieldName` — `ChartDataBuilder.BuildTable`). Сводка — database-шаг `summarize`
  (data/transform/group-by-branch), `agg` обязателен (`GroupByStepSpec.Parse`). Порядок —
  `order { by, direction }` (database, `ORDER BY`; `OrderByStepSpec`, stdlib database/order.ds) и
  `sort { by, direction }` (runtime; `OrderByBatchTransform`, stdlib runtime/sort.ds); database-шаг
  всегда стоит раньше runtime-шагов цепи (`DataFlowProjector.checkStepLayering`). Тесты —
  tests/DashSpec.Modeling.Parse.Tests/GroupByBranchTests.fs (`group transform parses as a runtime step`,
  `layering is loud when a database step follows a runtime one`, `unknown transform id does not compile`).
  Не внедрено: ни один рендер-плагин `GroupRuns` не читает и группы не отрисовывает; тестов на
  `GroupByBatchTransform` и `OrderByBatchTransform` нет. Интерактивная группировка таблицы в коде есть —
  штатная группировка компонента Radzen через меню колонки
  (plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/TypedTableGrid.razor.cs); с шагом `group` она не
  связана. Отличия от черновика — абзац «Изменено по коду» в теле.
language: ru-RU
tags: [dashspec, adr, data, transform, dashflow, grouping]

dod:
  domain: data
  object: transform
  decision: runtime-grouping

boundaries:
  why: >-
    Пользовательская фича «группировка таблиц» дважды заваливалась на определениях.
    Группировка — строки остаются строками, таблица раскладывает их под сворачиваемые заголовки
    по значению колонки (▼ 1965 → Иванов, Сидоров); ничего не считается и не выбрасывается.
    Сводка — «сколько родилось в каждый год»: строки заменяются агрегатом по группам.
    Database-носитель `group_by { by, agg }` (`data/transform/group-by-branch`) дал SQL-семантику
    (GROUP BY + агрегатная функция), то есть сводку; попытка выжать из него группировку со
    строками — ошибка категории: SQL GROUP BY по определению схлопывает. Нативный
    группировочный рендер Radzen требует POCO-свойств у строк — динамические колонки этого не
    дают без рефлексии (запрещена линией проекта), и группирует он только загруженную страницу.
    Носитель для группировки уже есть: runtime-трансформеры
    (`data/dataflow/data-plane`, `presentation/filter/filters-as-flow-nodes`) — преобразование
    payload→payload, как `to_zone` (поток не меняется — меняется представление; рендер остаётся
    тупым).
  when: >-
    Применяется к группировке строк табличного payload и к порядку строк в потоке. Интерактив и
    сахар — вне первого среза: сначала явный transform-узел в спеке и живой покупатель;
    кнопки/драг в хедере таблицы родятся из кейса. Группируются строки, дошедшие до рантайма
    (страница/поток): полный охват больших таблиц требует явного управления TOP, как и везде.
  where:
    include:
      - src/DashSpec.Execution.Runtime/GroupByBatchTransform.cs
      - src/DashSpec.Execution.Runtime/GroupByStepSpec.cs
      - src/DashSpec.Execution.Runtime/OrderByStepSpec.cs
      - src/DashSpec.Execution.Runtime/OrderByBatchTransform.cs
      - src/DashSpec.Execution.Runtime/ChartDataBuilder.cs
      - src/DashSpec.Abstractions/Data/TypedRowBatch.cs
      - src/DashSpec.Execution.Runtime/DataFlowBatchExecutor.cs
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - src/DashSpec.Modeling.Parse/DataFlow/DataFlowProjector.fs
      - src/DashSpec.Modeling.Parse/stdlib/transforms/runtime/group.ds
      - src/DashSpec.Modeling.Parse/stdlib/transforms/runtime/sort.ds
      - src/DashSpec.Modeling.Parse/stdlib/transforms/database/summarize.ds
      - src/DashSpec.Modeling.Parse/stdlib/transforms/database/order.ds
      - tests/DashSpec.Core.Tests/GroupByStepTests.cs
      - tests/DashSpec.Modeling.Parse.Tests/GroupByBranchTests.fs
    exclude: []

decision:
  what: >-
    Группировка строк — runtime-шаг `group { by = <column> }`: батч строк упорядочивается по ключу и
    несёт групповую организацию — смежные группы (ключ группы, смещение, длина) поверх тех же строк; ни
    одна строка не теряется, не создаётся, не агрегируется. Сводка — отдельный database-шаг
    `summarize { by, agg, value, distinct }` (data/transform/group-by-branch). Носитель шага задаёт его
    объявление в словаре (locality = runtime | database, data/transform/plugins), а не состав
    параметров: `group` — только рантайм, `summarize` — только database, и `agg` у него обязателен.
    Групповую организацию строит трансформ и передаёт в табличный payload (`GroupRuns`,
    `GroupFieldName`); рендер-плагины её не строят. Интерактивная группировка таблицы — штатная
    группировка табличного компонента (меню колонки), она не связана с шагом `group`. Порядок строк —
    два шага с разными именами: `order { by, direction }` (database, `ORDER BY` запроса) и
    `sort { by, direction }` (runtime, сортировка загруженного батча); database-шаги всегда стоят раньше
    runtime-шагов цепи (инвариант послойности, data/transform/db-transforms-full-coverage), поэтому
    pushdown порядка через runtime-узел не возникает. Группировка упорядочивает батч сама — в памяти,
    одним проходом после сортировки, без SQL `ORDER BY` и второго запроса.
  trade_off: >-
    Батч-модель расширяется групповыми ranges (payload→payload влечёт организацию рядом с
    данными) — механика executor'а чуть сложнее плоских шагов. Группируются строки, дошедшие до
    рантайма (страница/поток), — полный охват больших таблиц требует явного управления TOP, как
    и везде.

alternatives:
  - id: radzen-native-grouping
    option: Нативный рендер Radzen (AllowGrouping).
    why: >-
      Требует POCO у строк (динамические колонки ⇒ только рефлексия/Emit — запрещены) и
      группирует лишь загруженную страницу.
  - id: grouping-in-presentation-layer
    option: Группировка в слое показа (компонент сам строит группы).
    why: >-
      Размывает «рендер только отображает»; организация данных — это преобразование, и его
      место в трансформере.
  - id: extend-database-group-by
    option: Расширить database group_by группами-со-строками.
    why: >-
      SQL GROUP BY схлопывает; получить группы строк из одного SELECT нельзя — не пытаемся
      получить от носителя то, чего он не даёт.
  - id: temp-tables
    option: Временные таблицы (#temp).
    why: >-
      Серединный путь «сначала материализуй, потом группируй как хочешь»: рабочий в SQL, но
      добавляет управление состоянием СУБД в компиляцию. Отложено до покупателя с реальным
      объёмом.

invariants:
  - id: runtime-grouping.group-is-runtime-transform
    rule: >-
      Группировка — runtime-шаг `group { by }`: батч строк упорядочивается по ключу и несёт групповую
      организацию (смежные группы поверх тех же строк); ни одна строка не теряется, не создаётся, не
      агрегируется.
    enforcement: manual
  - id: runtime-grouping.groups-travel-in-payload
    rule: >-
      Групповую организацию строит трансформ `group` и передаёт в табличном payload
      (`TablePayload.GroupRuns`, `GroupFieldName`); рендер-плагины её не строят. Интерактивная
      группировка таблицы — штатная группировка табличного компонента (меню колонки), отдельная от
      шага `group`.
    enforcement: manual
  - id: runtime-grouping.database-group-by-needs-agg
    rule: >-
      Сводка — database-шаг `summarize { by, agg, value, distinct }`; шаг без `agg` — парс-ошибка
      (loud).
    enforcement: manual
  - id: runtime-grouping.locality-selects-carrier
    rule: >-
      Носитель шага задаёт его объявление в словаре (`locality`): `group` — runtime, `summarize` —
      database; компилятор не выбирает носитель по наличию параметров.
    enforcement: manual
  - id: runtime-grouping.order-and-sort-are-two-steps
    rule: >-
      Порядок строк — два шага: `order` (database, pushdown в `ORDER BY`) и `sort` (runtime,
      сортировка того, что доехало); database-шаг всегда стоит раньше runtime-шагов цепи — иначе
      парс-ошибка.
    enforcement: test
  - id: runtime-grouping.ranges-in-one-pass
    rule: >-
      Группировка сама упорядочивает батч по ключу (стабильно) и собирает группы одним проходом по
      результату (`GroupByBatchTransform.Apply`), без второго запроса.
    enforcement: manual
  - id: runtime-grouping.order-step-arrives-as-order-by
    rule: >-
      Шаг `order` не пишет SQL: он передаёт диалекту колонку и направление
      (`ISqlDialectBackend.FormatOrderBy`), а диалект составляет текст порядка для своего языка —
      как уже делает для конца дня и лимита.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/dataflow/data-plane
    kind: complements
  - target: presentation/filter/filters-as-flow-nodes
    kind: extends
  - target: data/transform/group-by-branch
    kind: extends
  - target: data/transform/plugins
    kind: extends
  - target: data/transform/db-transforms-full-coverage
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/GroupByBatchTransform.cs
        member: GroupByBatchTransform.Apply
      role: enforces
      invariants:
        - runtime-grouping.group-is-runtime-transform
        - runtime-grouping.ranges-in-one-pass
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartDataBuilder.cs
        member: ChartDataBuilder.BuildTable
      role: enforces
      invariants: [runtime-grouping.groups-travel-in-payload]
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/TypedTableGrid.razor.cs
        member: TypedTableGrid
      role: subject
      invariants: [runtime-grouping.groups-travel-in-payload]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DataFlowBatchExecutor.cs
        member: DataFlowBatchExecutor.ApplyStep
      role: enforces
      invariants:
        - runtime-grouping.locality-selects-carrier
        - runtime-grouping.order-and-sort-are-two-steps
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/GroupByStepSpec.cs
        member: GroupByStepSpec
      role: subject
      invariants: [runtime-grouping.database-group-by-needs-agg]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/GroupByStepSpec.cs
        member: GroupByStepSpec.Parse
      role: enforces
      invariants: [runtime-grouping.database-group-by-needs-agg]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/OrderByStepSpec.cs
        member: OrderByStepSpec
      role: subject
      invariants: [runtime-grouping.order-and-sort-are-two-steps]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Query/ISqlDialectBackend.cs
        member: ISqlDialectBackend.FormatOrderBy
      role: enforces
      invariants: [runtime-grouping.order-step-arrives-as-order-by]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/QueryCompiler.cs
        member: QueryCompiler.ResolveQueryOrder
      role: enforces
      invariants: [runtime-grouping.order-step-arrives-as-order-by]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/DataFlowProjector.fs
        member: DataFlowProjector.checkStepLayering
      role: enforces
      invariants: [runtime-grouping.order-and-sort-are-two-steps]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/GroupByBranchTests.fs
        member: "group transform parses as a runtime step"
      role: subject
      invariants: [runtime-grouping.group-is-runtime-transform]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/GroupByBranchTests.fs
        member: "layering is loud when a database step follows a runtime one"
      role: enforces
      invariants: [runtime-grouping.order-and-sort-are-two-steps]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/GroupByStepTests.cs
        member: Compile_pushes_summarize_into_sql
      role: subject
      invariants: [runtime-grouping.database-group-by-needs-agg]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/GroupByStepTests.cs
        member: Compile_puts_the_order_step_into_the_query_as_order_by
      role: enforces
      invariants: [runtime-grouping.order-step-arrives-as-order-by]
---

## Что сделано в коде

Форма, проверенная тестом (tests/DashSpec.Modeling.Parse.Tests/GroupByBranchTests.fs), — внутри блока
`transformer` юнита `module flow <id>`:

```text
transformer grouped {
  transform use group {
    by = app_name
  }
}
```

Порядок: `transform use order { by = …, direction = asc|desc }` (database) и
`transform use sort { by = …, direction = asc|desc }` (runtime).

**Изменено по коду (отдельного решения нет).** Было: одно имя `group_by` с двумя носителями — носитель
выбирается по наличию `agg`; `order_by` — один шаг, носитель определяет позиция в графе; рендер только
отрисовывает группы, группировочной логики в слое показа нет; группы собираются как SQL ORDER BY плюс
программная сборка. Стало: имён два — `group` (runtime, stdlib runtime/group.ds) и `summarize` (database,
stdlib database/summarize.ds; `agg` обязателен — `GroupByStepSpec.Parse`), носитель задаёт `locality`
объявления, а не параметры; порядок — тоже два шага, `order` (database, `OrderByStepSpec`) и `sort`
(runtime, `OrderByBatchTransform`), а позицию фиксирует инвариант послойности — database-шаг не может
стоять после runtime-шага (`DataFlowProjector.checkStepLayering`,
data/transform/db-transforms-full-coverage); `GroupByBatchTransform.Apply` сортирует батч в памяти и
собирает группы одним проходом, без SQL ORDER BY. Группы едут в табличный payload
(`ChartDataBuilder.BuildTable`: `GroupRuns`, `GroupFieldName`), но ни один рендер-плагин их пока не
отрисовывает; интерактивная группировка таблицы в коде есть — штатная группировка Radzen через меню
колонки (plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/TypedTableGrid.razor.cs), то есть в слое
показа, — вариант, который черновик отклонял (альтернатива radzen-native-grouping).

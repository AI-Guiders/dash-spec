---
type: ADR
schema_version: 2
title: "Группировка и порядок — runtime-трансформеры payload→payload; сводка остаётся database group_by"
description: >-
  Группировка строк таблицы — runtime-трансформер `group_by { by }` (строки остаются строками,
  рендер только отрисовывает группы); сводка остаётся database `group_by { by, agg }`; порядок —
  шаг потока, носитель которого определяет позиция в графе.
status: draft
implementation: >-
  В оригинале: Proposed, реализация не начата. На момент переезда в коде есть и сводка, и
  группировка, но с другими именами: сводка — database-трансформ `summarize { by, agg, value,
  distinct }` (`GROUP BY`; stdlib/transforms/database/summarize.ds, тесты GroupByStepTests и
  GroupByBranchTests); группировка строк — runtime-трансформ `group { by }`
  (stdlib/transforms/runtime/group.ds, GroupByBatchTransform.Apply в DataFlowBatchExecutor,
  тест «group transform parses as a runtime step»). Порядок оформлен двумя трансформами —
  `order` (database, `ORDER BY`) и `sort` (runtime), а не одним шагом `order_by` с носителем по
  позиции; `DashflowBatchExecutor` в коде назван `DataFlowBatchExecutor`. Правило «одно имя —
  два носителя» в коде не выполнено: имён два. Групповые ranges в payload, рендер и pushdown
  порядка при переезде не проверялись.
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
      - src/DashSpec.Execution.Runtime/DataFlowBatchExecutor.cs
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - src/DashSpec.Modeling.Parse/stdlib/transforms/runtime/group.ds
      - src/DashSpec.Modeling.Parse/stdlib/transforms/database/summarize.ds
      - tests/DashSpec.Core.Tests/GroupByStepTests.cs
      - tests/DashSpec.Modeling.Parse.Tests/GroupByBranchTests.fs
    exclude: []

decision:
  what: >-
    Группировка — runtime-трансформер `group_by { by }`; сводка остаётся database
    `group_by { by, agg }` без изменений. Одно имя — два носителя, локальность (контракт узла)
    выбирает семантику. 1) Runtime-шаг `group_by { by = <column> }` (без `agg`): батч строк
    упорядочивается по ключу и несёт групповую организацию — групповые ranges (ключ группы,
    смещение, длина) поверх тех же строк; ни одна строка не теряется, не создаётся, не
    агрегируется. 2) Рендер тупой: табличный payload несёт ranges групп, рендер-плагин только
    отрисовывает их (сворачиваемые заголовки + строки); никакой группировочной логики в слое
    показа, никакого выбора данных. 3) SQL-носитель не трогаем: `group_by { by, agg }` остаётся
    сводкой; шаг без `agg` в database не компилируется (loud) — сводка требует агрегата.
    4) Различие — контракт параметров: `agg` отсутствует → рантайм (группы строк), `agg` задан →
    database (сводка); компилятор маршрутизирует по этому признаку, путаница исключена на уровне
    грамматики. 5) `order_by { by, direction }` — шаг потока; носитель определяется позицией в
    графе, не самим шагом. Pushdown в `ORDER BY` запроса корректен, только если весь путь до шага
    database: `ORDER BY` не коммутирует со схлопывающими узлами (TOP/reduce) — утащить его через
    runtime-узел значит сменить состав строк, которые вообще доедут. Правило: путь до `order_by`
    чисто database → pushdown; любой runtime-узел до него → `order_by` остаётся runtime и
    сортирует то, что доехало. Компилятор смотрит на граф (та же механика легальности, что у
    hoisting'а фильтров в `presentation/filter/filters-as-flow-nodes`), грамматика шага одна.
    Группировка опирается на него: `group_by` требует упорядоченности по ключу и сам её
    обеспечивает, после чего ranges собираются одним проходом по результатам — SQL ORDER BY плюс
    программная сборка, без второго запроса. Шаговой форме порядок принадлежит по праву:
    `order_by` диаграммы — лишь sugar её проекции. 6) Интерактив и сахар — вне первого среза.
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
      Группировка — runtime-шаг `group_by { by }` без `agg`: батч строк упорядочивается по ключу
      и несёт групповую организацию; ни одна строка не теряется, не создаётся, не агрегируется.
    enforcement: manual
  - id: runtime-grouping.renderer-only-draws
    rule: >-
      Рендер-плагин только отрисовывает ranges групп (сворачиваемые заголовки + строки);
      группировочной логики и выбора данных в слое показа нет.
    enforcement: manual
  - id: runtime-grouping.database-group-by-needs-agg
    rule: >-
      `group_by { by, agg }` остаётся сводкой; шаг без `agg` в database не компилируется (loud).
    enforcement: manual
  - id: runtime-grouping.contract-selects-carrier
    rule: >-
      `agg` отсутствует → рантайм (группы строк); `agg` задан → database (сводка); компилятор
      маршрутизирует по контракту параметров.
    enforcement: manual
  - id: runtime-grouping.order-carrier-by-position
    rule: >-
      `order_by` — один шаг потока; носитель определяет позиция в графе: чисто database путь →
      pushdown в `ORDER BY`, любой runtime-узел до него → runtime-сортировка.
    enforcement: manual
  - id: runtime-grouping.ranges-in-one-pass
    rule: >-
      Группировка требует упорядоченности по ключу, сама её обеспечивает и собирает ranges одним
      проходом — SQL ORDER BY плюс программная сборка, без второго запроса.
    enforcement: manual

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

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/GroupByBatchTransform.cs
        member: GroupByBatchTransform.Apply
      role: enforces
      invariants: [runtime-grouping.group-is-runtime-transform]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/stdlib/transforms/runtime/group.ds
        member: group
      role: subject
      invariants: [runtime-grouping.group-is-runtime-transform]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DataFlowBatchExecutor.cs
        member: DataFlowBatchExecutor.ApplyStep
      role: enforces
      invariants:
        - runtime-grouping.contract-selects-carrier
        - runtime-grouping.order-carrier-by-position
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/GroupByStepSpec.cs
        member: GroupByStepSpec
      role: subject
      invariants: [runtime-grouping.database-group-by-needs-agg]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/OrderByStepSpec.cs
        member: OrderByStepSpec
      role: subject
      invariants: [runtime-grouping.order-carrier-by-position]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/QueryCompiler.cs
        member: QueryCompiler
      role: enforces
      invariants:
        - runtime-grouping.database-group-by-needs-agg
        - runtime-grouping.ranges-in-one-pass
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/GroupByStepTests.cs
        member: Compile_pushes_summarize_into_sql
      role: subject
      invariants: [runtime-grouping.database-group-by-needs-agg]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/GroupByBranchTests.fs
        member: "group transform parses as a runtime step"
      role: subject
      invariants: [runtime-grouping.group-is-runtime-transform]
---

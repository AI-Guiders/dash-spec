---
type: ADR
schema_version: 2
title: "Группировка — ветка графа в отдельный порт карточки (database-transform)"
description: >-
  `group_by` — database-transform: группировка не мутирует основной поток, а уходит веткой графа в отдельный
  порт карточки.
status: accepted
implementation: >-
  Первый срез: SQL push-down шага `group_by` (escape-hatch узел-трансформ), типизированные выходные порты,
  слоты веток `[raw]` / `[grouped]`; param-управляемый `by` и интерактивный виджет-группировщик остаются. В
  коде шаг называется `summarize` (`GroupByStepSpec.PluginIdName`; параметры `by`, `agg`, `value`,
  `distinct`), а не `group_by`; компиляцию в SQL находит `QueryCompiler.ResolveGroupBy` через
  `GroupByStepSpec.Find`. Тесты — `GroupByStepTests`.
language: ru-RU
tags: [dashspec, adr, data]

dod:
  domain: data
  object: transform
  decision: group-by-branch

boundaries:
  why: >-
    Агрегация в DashSpec сегодня живёт во вьюхах СУБД — и это осознанно: мы не уносим в рантайм то, что должна
    делать СУБД, иначе умрём в рантайме. Push-down агрегации уже происходит, точка правды — репозиторий БД.
    Но есть фича, которую вьюхи не закрывают: группировка в таблицах. Обсуждалась не раз, не реализована
    никогда — именно потому, что по старой архитектуре она требовала кучи ручного бойлерплейта в слое показа
    (каждый визуал группирует и агрегирует сам). Диагноз старой архитектуры: агрегация делалась там, где ей
    не место. Носитель из `presentation/filter/filters-as-flow-nodes` меняет экономику: трансформы с
    контрактом локальности (`database`/`runtime`), param-порты, сворачивание database-узлов пути в один
    запрос, мульти-портовые карточки (слоты `card.<id>.<slot>` — уже в грамматике). Группировка перестаёт
    быть бойлерплейтом и становится записью в словаре трансформов.
  when: >-
    Применяется к группировке таблиц — срезам, которые выбирает автор отчёта или пользователь в рантайме.
    Вьюхи остаются инструментом агрегации там, где срез стабилен и принадлежит владельцу данных. Двух точек
    правды нет: вьюха материализует, `group_by` считает в полёте; выбор между ними — по тому, кто владеет и
    как часто меняется.
  where:
    include:
      - src/DashSpec.Execution.Runtime/GroupByStepSpec.cs
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - tests/DashSpec.Core.Tests/GroupByStepTests.cs
    exclude: []

decision:
  what: >-
    `group_by` — database-transform; группировка — не мутация пути, а ветка графа в отдельный порт карточки.
    Локальность `database`: узел компилируется в `GROUP BY` запроса источника вместе с остальными
    database-узлами пути (фильтры, reduce — один `SELECT … WHERE … GROUP BY … TOP`); словарь локальностей
    расширяется этой записью через настоящий ADR. Выходной тип ≠ входному: `rows EventRow -> rows (key,
    aggregate)`; типизация портов заявляет выходной row type честно, фильтр по сырой колонке после
    группировки — compile-ошибка несоответствия типов, а не пустая таблица. Ветка, а не мутация: основной
    поток не трогается, raw-порт живёт своей жизнью, drill по сырым строкам работает в полную силу; инверсия
    кликов (G⁻¹) невозможна только на grouped-ветке — локально и честно. `by` может быть param-портом:
    интерактивная группировка — пользователь меняет колонку → перекомпилируется один запрос ветки, `[raw]`
    не замечает; параметр едет в `GROUP BY`, а не в `WHERE`; виджет-группировщик (список доступных колонок)
    — tap по входному потоку узла, не словарь таблицы. Параметры: `by` (колонка или param),
    `agg = count|sum|max|min|avg`, `value` (колонка-аргумент агрегата; для `count` не нужна). Sugar не
    заводится без покупателя: escape hatch-форма (явный узел) достаточна для первого среза; авторский
    синтаксис родится из живого кейса.
  trade_off: >-
    Grouped-ветка необратима для инверсии кликов (G⁻¹) — задокументировано, локализовано веткой. Это первая
    трансформа с изменением row type — типизация портов должна довестись до честного выходного типа (вход в
    реализацию).

alternatives:
  - id: group-by.do-nothing-yagni
    option: "Не делать (YAGNI): агрегация уже push-down'ится вьюхами."
    why: >-
      Есть заблокированная фича (группировка таблиц), не реализованная именно из-за цены бойлерплейта в слое
      показа — покупатель существует, просто боль никогда не стала кодом.
  - id: group-by.grouping-in-presentation-layer
    option: "Группировка в слое показа (по-старому): ручная агрегация в каждом визуале."
    why: >-
      Это и есть тот бойлерплейт, из-за которого фича не родилась.
  - id: group-by.sql-in-reports
    option: >-
      SQL в отчётах, подход Metabase (расширение SQL прямо в спеках, визуальный query builder).
    why: >-
      Неизвестный формат, магические подстановки, всё тыкается мышкой; спека перестаёт быть текстом-проекцией
      графа и теряет reviewability/git-историю как источник правды. Наша линия — декларативные узлы над
      типизированными потоками, SQL собирает компилятор.
  - id: group-by.path-mutation
    option: "Мутация пути (group_by внутри основного потока)."
    why: >-
      Ломает drill/инверсию для всего пути и требует семантики «переключаемых режимов» на одном порте; ветка
      в отдельный порт решает то же без переключателей.

invariants:
  - id: group-by.database-locality-one-query
    rule: >-
      Узел `group_by` компилируется в `GROUP BY` запроса источника вместе с остальными database-узлами
      пути — один `SELECT … WHERE … GROUP BY … TOP`.
    enforcement: test
  - id: group-by.output-type-differs-from-input
    rule: >-
      Выходной тип ≠ входному (`rows EventRow -> rows (key, aggregate)`); фильтр по сырой колонке после
      группировки — compile-ошибка несоответствия типов, а не пустая таблица.
    enforcement: manual
  - id: group-by.branch-not-mutation
    rule: >-
      Группировка — ветка в отдельный порт карточки; основной поток (`[raw]`) не трогается.
    enforcement: manual
  - id: group-by.params-by-agg-value
    rule: >-
      Параметры шага: `by` (колонка или param), `agg = count|sum|max|min|avg`, `value` — колонка-аргумент
      агрегата (для `count` не нужна).
    enforcement: test
  - id: group-by.no-sugar-without-buyer
    rule: >-
      Авторский sugar не заводится без покупателя: достаточна escape hatch-форма (явный узел).
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/filter/filters-as-flow-nodes
    kind: extends
  - target: data/dataflow/data-plane
    kind: complements
  - target: data/types/dashflow-type-system
    kind: complements
  - target: data/transform/db-transforms-full-coverage
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/GroupByStepSpec.cs
        member: GroupByStepSpec.Parse
      role: enforces
      invariants: [group-by.params-by-agg-value]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/GroupByStepSpec.cs
        member: GroupByStepSpec.Find
      role: subject
      invariants: [group-by.branch-not-mutation]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/QueryCompiler.cs
        member: QueryCompiler.ResolveGroupBy
      role: enforces
      invariants: [group-by.database-locality-one-query]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/GroupByStepTests.cs
        member: Compile_pushes_summarize_into_sql
      role: enforces
      invariants: [group-by.database-locality-one-query]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/GroupByStepTests.cs
        member: Compile_uses_the_aggregate_argument_column
      role: enforces
      invariants: [group-by.params-by-agg-value]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/GroupByStepTests.cs
        member: Parse_is_loud_about_a_missing_by
      role: enforces
      invariants: [group-by.params-by-agg-value]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/GroupByStepTests.cs
        member: Parse_is_loud_about_an_unknown_aggregate
      role: enforces
      invariants: [group-by.params-by-agg-value]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/GroupByStepTests.cs
        member: Parse_is_loud_about_a_missing_value_for_a_valued_aggregate
      role: enforces
      invariants: [group-by.params-by-agg-value]
---

## Ветка графа

```text
events -> to_zone ------------------------------------> [raw]     card.activity
      \-> group_by { by = app_name, agg = count } ---> [grouped]  card.activity
```

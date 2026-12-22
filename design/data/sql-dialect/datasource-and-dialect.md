---
type: ADR
schema_version: 2
title: "`sqldialect` и семантика SQL-источников"
description: >-
  `datasource view` — основной путь, `datasource sql` — аварийный выход для ad-hoc запросов;
  диалект задаётся необязательным ключом `sqldialect` блока `configuration` (по умолчанию `tsql`),
  а текст SQL проверяется на read-only при разборе и повторно при компиляции.
status: accepted
implementation: >-
  Реализовано. Значения диалекта разбирает `SqlDialectParser.parse`: `tsql` / `mssql` /
  `sqlserver`, `postgres` / `postgresql` / `pg`, `generic`; прочее — ошибка разбора. Умолчание
  `TSql` подставляют `DashboardParser.readSqlDialect` и `QueryCompiler`. Диалект читается из блока
  `configuration` модуля (`sqldialect = …`), плоской директивы `@sqldialect` в языке нет (тест
  `ReadSqlDialect_parses_file_directive`, tests/DashSpec.Core.Tests/DirectiveParserTests.cs).
  Фрагменты диалекта (конец дня, лимит таблицы, порядок запроса) вынесены в бэкенды `ISqlDialectBackend`
  (`TSqlDialectBackend`, `PostgresDialectBackend`, `GenericDialectBackend`,
  src/DashSpec.Execution.Compilation/Dialects). DU `SqlDialect` в коде — TSql / Postgres / Generic;
  `GrammarGraphTransitions.fs` ожидает для `sqldialect` значение `sqlite`, которое парсер не
  принимает, бэкенда sqlite нет. Проверка read-only: `view` и текст `query` — при разборе, текст
  `file` — только при компиляции (тесты `Compile_sql_datasource_rejects_non_readonly`,
  `Compile_sql_datasource_allows_keyword_inside_string_literal`,
  tests/DashSpec.Core.Tests/SqlDataSourceParserTests.cs). `default_dialect` в manifest коннектора
  не найден.
language: ru-RU
tags: [dashspec, adr, data]

dod:
  domain: data
  object: sql-dialect
  decision: datasource-and-dialect

boundaries:
  why: >-
    `datasource view` — основной путь: логика в SQL views БД (`schema.v_*`; в sample —
    `demo.v_*`), DashSpec только фильтры и визуал. На краях нужен native SQL (top-N, CTE,
    прототип до migrate) без дублирования всей модели в views. Разные коннекторы дают разный
    синтаксис дат и лимитов (`DATEADD` vs `INTERVAL`).
  when: >-
    Применяется к источникам данных карточки (`datasource view`, `datasource sql`) и к
    компиляции фильтров из `bind`. Не входит: hot reload `@sqldialect`; подстановка имён
    фильтров внутрь SQL-тела — фильтры только снаружи, через `bind` на card
    (`language/card/bind-only-filters`).
  where:
    include:
      - src/DashSpec.Modeling.Parse/Document/SqlDialectParser.fs
      - src/DashSpec.Modeling.Parse/DataSource/**
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - src/DashSpec.Execution.Compilation/Dialects/**
      - src/DashSpec.Execution.Runtime/SqlReadOnlyValidator.cs
      - src/DashSpec.Abstractions/Query/ISqlDialectBackend.cs
      - tests/DashSpec.Core.Tests/QueryCompilerTests.cs
      - tests/DashSpec.Core.Tests/DirectiveParserTests.cs
    exclude: []

decision:
  what: >-
    Иерархия источников: `datasource view` — default (доменные отчёты, одна правда в БД);
    `datasource sql` — escape hatch (ad-hoc, прототип, запрос не укладывается в
    `SELECT … FROM view WHERE …`); если SQL в spec живёт дольше пары итераций — перенос в
    migrate продукта (view в БД). Директивы преамбулы: `@runtime` обязателен (путь к TOML
    manifest — `data/connectors/as-plugins`, `language/document/runtime-directive`);
    `@sqldialect` не обязателен (`tsql` по умолчанию, `postgres`, `generic`) и задаёт диалект
    для компиляции фильтров из `bind` (date range, field `IN`, `TOP` vs `LIMIT`); default
    `tsql`, так как в разработке используется SqlServer connector. Компилятор одинаково для
    `query` и `file` (после resolve тела) оборачивает тело в `( <user sql> ) AS _dashspec_q`,
    снаружи добавляет `SELECT <cols> FROM (…) AS _dashspec_q WHERE 1=1 AND …` с фильтрами из
    `bind` (date / field), затем `order_by` / `TOP` (table) — как для view; `;` и несколько
    statements запрещены. Фильтры внутри SQL-тела не поддерживаются. Коннектор только
    выполняет `CompiledQuery`; диалект — зона Core / QueryCompiler. Проверка read-only идёт на
    этапе parse (`SqlReadOnlyValidator`), не на коннекторе и не в надежде на read-only учётную
    запись: view — только qualified name `schema.object`; sql — один statement, без `;`, без
    комментариев, начало `SELECT` / `WITH`, запрет DML / DDL / exec, `SELECT INTO`,
    `OPENROWSET`, `xp_*`; строковые литералы вырезаются до скана ключевых слов. Повторная
    проверка в `QueryCompiler.WrapSqlDataSource` — defense in depth при compile.
  trade_off: >-
    Ad-hoc SQL — только там, где view избыточен: SQL, который живёт в spec дольше пары
    итераций, переносится в migrate продукта.

alternatives: []

invariants:
  - id: sql-dialect.view-default-sql-escape-hatch
    rule: >-
      `datasource view` — путь по умолчанию; `datasource sql` — только ad-hoc, прототип или
      запрос, не укладывающийся в `SELECT … FROM view WHERE …`.
    enforcement: manual
  - id: sql-dialect.directive-optional-default-tsql
    rule: >-
      `@sqldialect` необязателен; без него диалект — `tsql`.
    enforcement: test
  - id: sql-dialect.compiler-owns-dialect
    rule: >-
      Коннектор только выполняет `CompiledQuery`; диалект — зона Core / QueryCompiler.
    enforcement: manual
  - id: sql-dialect.dialect-specific-date-bound-and-limit
    rule: >-
      Конец дня для date-фильтра — `col < DATEADD(day, 1, @to)` в `tsql` и
      `col < (@to::date + INTERVAL '1 day')` в `postgres`; лимит таблицы — `SELECT TOP n` в
      `tsql` и `LIMIT n` в конце в `postgres`; `generic` — как `tsql`. Порядок запроса шага `order`
      пишет диалект из колонки и направления (`ISqlDialectBackend.FormatOrderBy`,
      `ORDER BY <колонка> ASC|DESC`); шаг текст не собирает.
    enforcement: test
  - id: sql-body.single-read-only-statement
    rule: >-
      `datasource view` — только qualified name `schema.object`; `datasource sql` — один
      statement, без `;`, без комментариев, начало `SELECT` / `WITH`, без DML / DDL / exec,
      `SELECT INTO`, `OPENROWSET`, `xp_*`; строковые литералы вырезаются до скана ключевых слов.
    enforcement: manual
  - id: sql-body.checked-at-parse-and-compile
    rule: >-
      Проверка read-only выполняется на этапе parse и повторно в
      `QueryCompiler.WrapSqlDataSource` при compile.
    enforcement: manual
  - id: sql-body.filters-only-via-bind
    rule: >-
      Фильтры попадают в запрос только снаружи обёртки — через `bind` на card; внутрь SQL-тела
      ничего не подставляется.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/connectors/as-plugins
    kind: complements
  - target: language/document/runtime-directive
    kind: complements
  - target: language/data-source/sql-datasource-carriers
    kind: complements
  - target: language/card/bind-only-filters
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/SqlDialectParser.fs
        member: SqlDialectParser.parse
      role: enforces
      invariants: [sql-dialect.directive-optional-default-tsql]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DashboardParser.fs
        member: DashboardParser.readSqlDialect
      role: enforces
      invariants: [sql-dialect.directive-optional-default-tsql]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/QueryCompiler.cs
        member: QueryCompiler.WrapSqlDataSource
      role: enforces
      invariants:
        - sql-body.filters-only-via-bind
        - sql-body.checked-at-parse-and-compile
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/QueryCompiler.cs
        member: QueryCompiler.Compile
      role: enforces
      invariants: [sql-dialect.dialect-specific-date-bound-and-limit]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Query/ISqlDialectBackend.cs
        member: ISqlDialectBackend.FormatDateRangeUpperExclusive
      role: enforces
      invariants: [sql-dialect.dialect-specific-date-bound-and-limit]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Query/ISqlDialectBackend.cs
        member: ISqlDialectBackend.FormatOrderBy
      role: enforces
      invariants: [sql-dialect.dialect-specific-date-bound-and-limit]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/Dialects/TSqlDialectBackend.cs
        member: TSqlDialectBackend
      role: subject
      invariants: [sql-dialect.compiler-owns-dialect]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/Dialects/PostgresDialectBackend.cs
        member: PostgresDialectBackend
      role: enforces
      invariants: [sql-dialect.dialect-specific-date-bound-and-limit]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataSource/SqlReadOnlyValidator.fs
        member: SqlReadOnlyValidator.validateSqlBody
      role: enforces
      invariants: [sql-body.single-read-only-statement]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataSource/SqlReadOnlyValidator.fs
        member: SqlReadOnlyValidator.validateViewReference
      role: enforces
      invariants: [sql-body.single-read-only-statement]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/SqlReadOnlyValidator.cs
        member: SqlReadOnlyValidator.ValidateSqlBody
      role: enforces
      invariants: [sql-body.checked-at-parse-and-compile]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/QueryCompilerTests.cs
        member: Compile_sql_datasource_wraps_subquery_and_applies_filters
      role: enforces
      invariants: [sql-body.filters-only-via-bind]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/QueryCompilerTests.cs
        member: Compile_postgres_dialect_uses_interval_for_date_upper_bound
      role: enforces
      invariants: [sql-dialect.dialect-specific-date-bound-and-limit]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/QueryCompilerTests.cs
        member: Compile_table_uses_top_limit
      role: enforces
      invariants: [sql-dialect.dialect-specific-date-bound-and-limit]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/QueryCompilerTests.cs
        member: Compile_postgres_table_uses_trailing_limit
      role: enforces
      invariants: [sql-dialect.dialect-specific-date-bound-and-limit]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DirectiveParserTests.cs
        member: ReadSqlDialect_parses_file_directive
      role: enforces
      invariants: [sql-dialect.directive-optional-default-tsql]
---

## Директивы (преамбула)

```text
@runtime "demo.toml"
@sqldialect tsql

@dashboard demo_soak
dashboard "…" { … }
```

| Директива | Обязательность | Значения |
|-----------|----------------|----------|
| `@runtime` | **да** | путь к TOML manifest (`data/connectors/as-plugins`, `language/document/runtime-directive`) |
| `@sqldialect` | нет | `tsql` (default), `postgres`, `generic` |

В будущем: `default_dialect` в manifest коннектора, если `@sqldialect` опущен.

## Иерархия источников

| Уровень | Когда |
|---------|--------|
| **`datasource view`** | Default. Доменные отчёты, одна правда в БД. |
| **`datasource sql`** | Escape hatch: ad-hoc, прототип, запрос не укладывается в `SELECT … FROM view WHERE …`. |
| **View в БД** | Если SQL в spec живёт дольше пары итераций → перенос в migrate продукта. |

## `datasource sql`: грамматика и компиляция

Грамматика на card — только `language/data-source/sql-datasource-carriers`: `datasource sql query …`,
`datasource sql file …`.

```text
card top_users as "Top users" {
  bind usage_date, user_name
  diagram bar { x = user_sam y = peak_concurrent_apps }
  datasource sql file "sql/top-users.sql"
}
```

Компилятор (одинаково для `query` и `file` после resolve тела):

1. Оборачивает тело SQL: `( <user sql> ) AS _dashspec_q`
2. Снаружи: `SELECT <cols> FROM (…) AS _dashspec_q WHERE 1=1 AND …` — фильтры из `bind`
   (date / field), как у view.
3. `order_by` / `TOP` (table) — как для view.
4. Запрещено: `;`, несколько statements.

## Диалект и фильтры

| Конструкция | `tsql` | `postgres` |
|-------------|--------|------------|
| Конец дня (date filter) | `col < DATEADD(day, 1, @to)` | `col < (@to::date + INTERVAL '1 day')` |
| Table limit | `SELECT TOP n` | `LIMIT n` (trailing) |
| `generic` | как `tsql` | для неизвестных движков |

## Пример: ad-hoc sql, когда view избыточен

Top-N за период без отдельного view — допустимый кандидат на `datasource sql`; heatmap на view
остаётся как есть.

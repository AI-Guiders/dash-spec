---
type: ADR
schema_version: 2
title: "`datasource sql` — носители query и file (без legacy)"
description: >-
  Ad-hoc SQL объявляется только через явного носителя — `datasource sql query …` или
  `datasource sql file …`; bare `datasource sql "…"` и heredoc в языке отсутствуют.
status: accepted
implementation: >-
  Парсер носителей реализован: DataSourceParser (src/DashSpec.Modeling.Parse/DataSource/DataSourceParser.fs)
  разбирает `sql query "…"`, `sql query [[ … ]]`, `sql file "…"` и блочную форму `sql { from
  query|file … }`; bare `datasource sql "…"` даёт ошибку «datasource sql requires 'query' or 'file'».
  `datasource` требует ключевое слово `infer` перед носителем и `rows <RowType>` после него; есть вид
  `datasource xlsx file …`; `SqlReadOnlyValidator.validateSqlBody` вызывается уже при разборе `query`,
  существование файла проверяется при разборе; `SqlDataSourceResolver` — C#-класс в
  src/DashSpec.Execution.Core/Parsing/SqlDataSourceResolver.cs (вызывается из QueryCompiler вместе
  с specDirectory); тип носителя — `DataSourceSqlCarrier`; raw-блок `[[ … ]]` принимается кроме того в
  AccessorGrammar.fs (data flow `from sql query`). Парсер не подключён к грамматике документа:
  `DataSourceParser.parse` вызывается только собственными тестами
  (tests/DashSpec.Core.Tests/SqlDataSourceParserTests.cs), `CardParser` ключа `datasource` не
  разбирает, ни один спек и сэмпл форму `datasource …` не пишет — строки карточка берёт из `data flow`
  или из карточного пресета (`data/dataflow/report-page-data-flow`). Сторона компиляции носителей жива:
  `QueryCompiler` собирает SQL для `DataSourceKind.SqlQuery` / `SqlFile` / `Xlsx`. Тип
  `LoadedDashboard` в src не найден; перезагрузка watcher по `.sql` не проверялась.
language: ru-RU
tags: [dashspec, adr, data-source]

dod:
  domain: language
  object: data-source
  decision: sql-datasource-carriers

boundaries:
  why: >-
    Решение о диалекте источника данных (`data/sql-dialect/datasource-and-dialect`) задаёт
    compile-семантику и `@sqldialect`. Ранний черновик предлагал bare `datasource sql "…"` и
    heredoc `"""…"""` — они не реализовывались. После файловых include
    (`language/document/file-includes-and-stdlib`) нужны явные носители `query` и `file`.
  when: >-
    Применяется к объявлению источника данных в спеке: `datasource view` — по умолчанию (логика в
    БД), `datasource sql query` — ad-hoc SELECT / WITH до появления view, `datasource sql file` —
    SQL в `.sql` рядом со спекой (прототип, длинные отчёты). Не входит в решение v0.6:
    `datasource sql from view` (дублирует `datasource view`), подстановка `[[filters]]` внутрь
    SQL-файла, `sql stdlib <…>` (как PlantUML).
  where:
    include:
      - src/DashSpec.Modeling.Parse/DataSource/**
      - src/DashSpec.Execution.Core/Parsing/SqlDataSourceResolver.cs
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - src/DashSpec.Modeling.Parse/Lexing/DashSpecLexer.fs
    exclude: []

decision:
  what: >-
    Иерархия носителей не меняется по смыслу: `datasource view` остаётся короткой формой для
    view; `datasource sql` имеет ровно двух носителей — `query` (inline-строка или raw-блок
    `[[ … ]]`) и `file` (относительный путь). `datasource sql from view` не вводится. Многострочный
    inline — только `query [[ … ]]`: raw-блок допустим лишь после `datasource sql query` (или
    `from query` в блочной форме); heredoc `"""…"""` не вводится. Модель: `DataSourceKind.View` →
    Value = qualified name; `DataSourceKind.Sql` → носитель Query | File, Value = тело SQL или
    относительный путь. Путь `file` — относительно каталога корневого документа (как `include
    diagram`); тело `file` читается при compile (`QueryCompiler` + `specDirectory`), содержимое
    проходит `SqlReadOnlyValidator`. Dev watcher перезагружает отчёт при изменении `.sql` в
    каталоге спеки (как `.dashdiagram`).
  trade_off: ""

alternatives:
  - id: bare-sql-string
    option: "`datasource sql \"…\"` без `query` / `file`."
    why: >-
      Удалено: никогда не было в парсере либо снято.
  - id: heredoc-literal
    option: "Heredoc `\"\"\"…\"\"\"` из черновика решения о диалекте."
    why: >-
      Путаница с C#/Python, отдельный тип литерала в лексере.
  - id: sql-from-view
    option: "`datasource sql from view`."
    why: >-
      Дублирует `datasource view`.

invariants:
  - id: sql-datasource.carrier-is-explicit
    rule: >-
      `datasource sql` требует явного носителя `query` или `file`; bare `datasource sql "…"`
      отбрасывается.
    enforcement: manual
  - id: sql-datasource.no-heredoc
    rule: >-
      Многострочный SQL — только raw-блок `[[ … ]]`; heredoc `"""…"""` в языке отсутствует.
    enforcement: manual
  - id: sql-datasource.raw-block-only-after-query
    rule: >-
      Raw-блок `[[ … ]]` допустим только после `datasource sql query` (или `from query` в блочной
      форме).
    enforcement: manual
  - id: sql-datasource.file-relative-to-root
    rule: >-
      Путь `file` разрешается относительно каталога корневого документа; тело файла читается при
      compile и проверяется `SqlReadOnlyValidator`.
    enforcement: manual
  - id: sql-datasource.view-stays-short
    rule: >-
      Для view остаётся короткий `datasource view`; `datasource sql from view` не вводится.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/document/file-includes-and-stdlib
    kind: complements
  - target: language/card/bind-only-filters
    kind: complements
  - target: data/sql-dialect/datasource-and-dialect
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataSource/DataSourceParser.fs
        member: DataSourceParser.parseSqlInline
      role: enforces
      invariants: [sql-datasource.carrier-is-explicit]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataSource/DataSourceParser.fs
        member: DataSourceParser.readSqlQueryText
      role: enforces
      invariants: [sql-datasource.raw-block-only-after-query]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataSource/DataSourceParser.fs
        member: DataSourceParser.validateSqlFileExists
      role: enforces
      invariants: [sql-datasource.file-relative-to-root]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataSource/SqlReadOnlyValidator.fs
        member: SqlReadOnlyValidator.validateSqlBody
      role: enforces
      invariants: [sql-datasource.file-relative-to-root]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/Parsing/SqlDataSourceResolver.cs
        member: SqlDataSourceResolver.ResolveSqlBody
      role: enforces
      invariants: [sql-datasource.file-relative-to-root]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/QueryCompiler.cs
        member: QueryCompiler
      role: subject
      invariants: [sql-datasource.file-relative-to-root]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Lexing/DashSpecLexer.fs
        member: DashSpecLexer
      role: subject
      invariants: [sql-datasource.no-heredoc]
---

Сейчас: в грамматике карточки ключа `datasource` нет — `DataSourceParser` ни откуда не вызывается, кроме
собственных тестов; строки карточка берёт из `data flow` или из карточного пресета
(`data/dataflow/report-page-data-flow`, `language/document/one-language`). Ниже — формы носителей так,
как их разбирает `DataSourceParser`.

## Иерархия (без изменений по смыслу)

| Синтаксис | Когда |
|-----------|--------|
| **`datasource view`** | Default — логика в БД (`schema.v_*`) |
| **`datasource sql query …`** | Ad-hoc SELECT / WITH до появления view |
| **`datasource sql file …`** | SQL в `.sql` рядом со spec (прототип, длинные отчёты) |

## Грамматика (inline + block, без legacy)

```text
datasource view demo.v_hourly_activity

datasource sql query "SELECT user_sam, MAX(n) AS peak FROM t GROUP BY user_sam"

datasource sql query [[
  SELECT user_sam, MAX(n) AS peak
  FROM t
  GROUP BY user_sam
]]

datasource sql file "sql/top-users.sql"

datasource sql {
  from query [[ … ]]
}

datasource sql {
  from file "sql/top-users.sql"
}
```

## Многострочный inline: `query [[ … ]]`

| Форма | Когда |
|-------|--------|
| `query "…"` | одна строка |
| `query [[ … ]]` | несколько строк без экранирования `"` |
| `file "…"` | длинный SQL в `.sql` рядом со spec (предпочтительно для отчётов) |

Legacy `where [[filter]]` на card снят (`language/card/bind-only-filters`); с TOML
`[[plugins.load]]` в `.dashspec` raw-блок не пересекается.

## Модель

```text
DataSourceKind.View  → Value = qualified name
DataSourceKind.Sql   → SqlCarrier = Query | File
                       Value = SQL body | relative path
```

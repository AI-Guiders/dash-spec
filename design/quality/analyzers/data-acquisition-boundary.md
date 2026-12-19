---
type: ADR
schema_version: 2
title: "Data Acquisition и Data Flow — границы и анализаторы DSPEC"
description: >-
    Граница между получением данных, их потоком и показом закреплена анализаторами Roslyn DSPEC по
    логическим путям репозитория, без regex-гвардов в JSON.
status: accepted
implementation: >-
    Внедрено: `DSPEC020`/`DSPEC021` — `DataAcquisitionIoBoundaryAnalyzer`, `DSPEC030` —
    `UntypedRowBagAnalyzer`, `DSPEC031–034` — `TypedRowWireAnalyzer`, `DSCHOST001–003` —
    `HostShellLayerAnalyzer`; все с серьёзностью Error. Анализатор подключён как `Analyzer` из Host,
    Execution.Core, Execution.Runtime, Execution.Compilation, Surface.Blazor, коннекторов (Postgres,
    SqlServer, WitDb) и `DashSpec.Publishing.SqlServer`. Слой acquisition в коде — `connectors/**` и
    `publishing/**` (`DashSpecLayerPaths.IsConnectorAcquisitionLayer`). Тесты: классификация путей
    (`DashSpecLayerPathsTests`, `LogicalPathCompatTests`) и сборочная проверка
    `LayerDependencyTests.Execution_Runtime_must_not_reference_SqlClient`; тестов, запускающих сами
    анализаторы (срабатывание `DSPEC020`/`DSPEC021`/`DSPEC030`), нет. Не внедрено: фаза A2 —
    `FlowGraphValidation` в дереве не найден; ни один проект не ссылается на пакет Paths, и
    `PathBoundary.ToLogical` в репозитории не используется.
language: ru-RU
tags: [dashspec, adr, analyzers]

dod:
  domain: quality
  object: analyzers
  decision: data-acquisition-boundary

boundaries:
  why: >-
    Рантайм всё ещё материализует данные карточки как `IReadOnlyDictionary<string, object?>`, хотя
    целевая модель — типизированные строки (data/dataflow/data-plane). SQL I/O должен оставаться в
    плагинах коннекторов (data/connectors/as-plugins). В платформе аналогичные границы уже защищены
    анализаторами (DAL vs CCU, CDPCOPE020) и `LogicalPath` (GUIDERS-ADR-0050) — Cockpit/CIDE.
  when: >-
    Применяется к границе трёх слоёв: Data Acquisition (`connectors/**`), Data Flow (трансформации
    `src/DashSpec.Execution.*` и `FlowGraph` моделирования — типизированные порты, без новых
    SQL-соединений) и Present (рендеринг хоста и полезные нагрузки viz — потребляют батчи, без SQL).
    Не входит: замена анализаторов IDE Health / Cockpit в репозитории dash-spec; FSharp.Analyzers в
    фазе A0 (Modeling сначала закрывается тестами валидации).
  where:
    include:
      - src/DashSpec.Analyzers/DataAcquisitionIoBoundaryAnalyzer.cs
      - src/DashSpec.Analyzers/UntypedRowBagAnalyzer.cs
      - src/DashSpec.Analyzers/TypedRowWireAnalyzer.cs
      - src/DashSpec.Analyzers/HostShellLayerAnalyzer.cs
      - src/DashSpec.Analyzers/DashSpecLayerPaths.cs
      - src/DashSpec.Analyzers/LogicalPathCompat.cs
      - tests/DashSpec.Analyzers.Tests/DashSpecLayerPathsTests.cs
      - tests/DashSpec.Analyzers.Tests/LogicalPathCompatTests.cs
      - tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
    exclude:
      - architecture/host-source-guards.json

decision:
  what: >-
    Слои разделены и защищены анализаторами. Data Acquisition — слой acquisition: `connectors/**`
    (`IDataSourceConnector`, SqlClient/Npgsql, таймауты, `max_rows`) и `publishing/**` (DDL делает
    публикация, не хост — data/views/managed-views). Data Flow — трансформации
    `src/DashSpec.Execution.*` и `FlowGraph` моделирования: типизированные порты, без новых
    SQL-соединений. Present — рендеринг хоста и полезные нагрузки viz: потребляют батчи, без SQL.
    Префиксы слоёв — логические пути относительно репозитория (`connectors/`, `publishing/`,
    `src/DashSpec.Execution.Runtime/`, …), сопоставляемые по тем же правилам нормализации, что
    `LogicalPath`; `DashSpec.Analyzers` поставляет
    `LogicalPathCompat` (netstandard2.0, RS1041/RS1035 — без ссылки на
    `AIGuiders.Platform.Modeling.Paths`), а рантайм-инструменты и тесты должны использовать
    `PathBoundary.ToLogical` из пакета Paths там, где позволяет целевая платформа. Regex-гварды
    путей для правил acquisition не заводятся. Правила Roslyn (`DashSpec.Analyzers`, серьёзность
    Error): `DSPEC020` — типы SQL-клиентов (`SqlConnection`, `NpgsqlConnection`, …) запрещены вне
    слоя acquisition (`connectors/**`, `publishing/**`); `DSPEC021` — `File` / `Directory` /
    `FileInfo` / `DirectoryInfo` / `Process` / `HttpClient` запрещены под
    `src/DashSpec.Execution.Runtime/**`; `DSPEC030` — `Dictionary<string, object?>` /
    `IReadOnlyDictionary<string, object?>` запрещены в data plane и `DashSpec.Abstractions`, кроме
    материализации acquisition (область правила уточнена решением data/row-types/batch-analyzers);
    `DSPEC031–034` — типизированный перенос строк (data/row-types/batch-analyzers);
    `DSCHOST001–003` — без изменений (quality/architecture-tests/build-guards). Сборочная защита: в
    `DashSpec.Architecture.Tests` Execution.Runtime не зависит от `Microsoft.Data.SqlClient`.
    Легаси-эвристики `host-source-guards.json` для acquisition не расширяются — новые правила идут в
    Roslyn `DSPEC*` или NetArchTest.
  trade_off: ""

alternatives: []

invariants:
  - id: acquisition.sql-clients-in-connectors
    rule: >-
      Типы SQL-клиентов запрещены вне слоя acquisition — `connectors/**`, `publishing/**`
      (DSPEC020; публикация добавлена решением data/views/managed-views).
    enforcement: static-analysis
  - id: acquisition.no-external-io-in-execution-runtime
    rule: >-
      `File` / `Directory` / `FileInfo` / `DirectoryInfo` / `Process` / `HttpClient` запрещены под
      `src/DashSpec.Execution.Runtime/**` (DSPEC021).
    enforcement: static-analysis
  - id: acquisition.no-untyped-row-bags-outside-connectors
    rule: >-
      `Dictionary<string, object?>` / `IReadOnlyDictionary<string, object?>` запрещены в data plane
      и `DashSpec.Abstractions`, кроме материализации acquisition (DSPEC030; область правила
      уточнена решением data/row-types/batch-analyzers).
    enforcement: static-analysis
  - id: acquisition.logical-paths-not-regex
    rule: >-
      Префиксы слоёв — логические пути относительно репозитория с нормализацией `LogicalPath`;
      regex-гварды путей для правил acquisition не заводятся, `host-source-guards.json` для них не
      расширяется.
    enforcement: manual
  - id: acquisition.execution-runtime-no-sqlclient
    rule: >-
      Execution.Runtime не зависит от `Microsoft.Data.SqlClient` — проверка сборки в
      `DashSpec.Architecture.Tests`.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/dataflow/data-plane
    kind: complements
  - target: data/types/dashflow-type-system
    kind: complements
  - target: data/dataflow/cockpit-separation
    kind: complements
  - target: quality/architecture-tests/build-guards
    kind: complements
  - target: language/document/one-language
    kind: complements
  - target: data/connectors/as-plugins
    kind: complements
  - target: data/row-types/batch-analyzers
    kind: complements
  - target: data/views/managed-views
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Analyzers/DataAcquisitionIoBoundaryAnalyzer.cs
        member: DataAcquisitionIoBoundaryAnalyzer.ForbiddenSqlRule
      role: enforces
      invariants: [acquisition.sql-clients-in-connectors]
    - anchor:
        family: code
        file: src/DashSpec.Analyzers/DataAcquisitionIoBoundaryAnalyzer.cs
        member: DataAcquisitionIoBoundaryAnalyzer.ForbiddenExternalIoRule
      role: enforces
      invariants: [acquisition.no-external-io-in-execution-runtime]
    - anchor:
        family: code
        file: src/DashSpec.Analyzers/UntypedRowBagAnalyzer.cs
        member: UntypedRowBagAnalyzer
      role: enforces
      invariants: [acquisition.no-untyped-row-bags-outside-connectors]
    - anchor:
        family: code
        file: src/DashSpec.Analyzers/DashSpecLayerPaths.cs
        member: DashSpecLayerPaths
      role: enforces
      invariants: [acquisition.logical-paths-not-regex]
    - anchor:
        family: code
        file: src/DashSpec.Analyzers/LogicalPathCompat.cs
        member: LogicalPathCompat
      role: enforces
      invariants: [acquisition.logical-paths-not-regex]
    - anchor:
        family: code
        file: architecture/host-source-guards.json
      role: exception
      invariants: [acquisition.logical-paths-not-regex]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
        member: LayerDependencyTests.Execution_Runtime_must_not_reference_SqlClient
      role: enforces
      invariants: [acquisition.execution-runtime-no-sqlclient]
    - anchor:
        family: code
        file: tests/DashSpec.Analyzers.Tests/DashSpecLayerPathsTests.cs
        member: DashSpecLayerPathsTests
      role: enforces
      invariants: [acquisition.logical-paths-not-regex]
---

## Слои

| Слой | Место в репозитории (логический путь) | Роль |
|------|---------------------------------------|------|
| **Data Acquisition** | `connectors/**`, `publishing/**` | чтение: `IDataSourceConnector`, SqlClient/Npgsql, таймауты, `max_rows`; DDL публикации (data/views/managed-views) |
| **Data Flow** (будущее) | трансформации `src/DashSpec.Execution.*`, `FlowGraph` моделирования | типизированные порты, без новых SQL-соединений |
| **Present** | рендеринг хоста, полезные нагрузки viz | потребляют батчи; без SQL |

## Анализаторы Roslyn (`DashSpec.Analyzers`)

Анализатор подключается как `Analyzer` из Host, Execution.Core, Execution.Runtime, Execution.Compilation,
Surface.Blazor, коннекторов (Postgres, SqlServer, WitDb) и `DashSpec.Publishing.SqlServer`.
Серьёзность — Error.

| Id | Правило |
|----|---------|
| **DSPEC020** | типы SQL-клиентов (`SqlConnection`, `NpgsqlConnection`, …) запрещены вне слоя acquisition (`connectors/**`, `publishing/**`) |
| **DSPEC021** | `File` / `Directory` / `FileInfo` / `DirectoryInfo` / `Process` / `HttpClient` запрещены под `src/DashSpec.Execution.Runtime/**` |
| **DSPEC030** | `Dictionary<string, object?>` / `IReadOnlyDictionary<string, object?>` запрещены в data plane и `DashSpec.Abstractions`, кроме материализации acquisition |
| **DSPEC031–034** | типизированный перенос строк — data/row-types/batch-analyzers |
| **DSCHOST001–003** | без изменений — quality/architecture-tests/build-guards |

## Постановка по фазам

| Фаза | Результат |
|------|-----------|
| **A0** | DSPEC020/021 + ссылки на анализатор + NetArchTest на SqlClient |
| **A1** (заменена) | нетипизированный `RowBatch` — заменено решением data/row-types/batch-analyzers |
| **A1b** (фаза B0 решения data/row-types/batch-analyzers) | `TypedRowBatch` / `DashValue` + DSPEC031–034 |
| **A2** | F# `FlowGraphValidation` + NetArchTest Modeling.* |

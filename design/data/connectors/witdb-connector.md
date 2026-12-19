---
type: ADR
schema_version: 2
title: "Коннектор witdb: встроенная база как источник данных"
description: >-
  Встроенный коннектор `DashSpec.Connector.WitDb` (`Id = "witdb"`) читает внешние `.witdb`-файлы
  каталога и системную базу телеметрии через ADO.NET-провайдер и материализует выборки в
  `TypedRowBatch` общим материализатором.
status: accepted
implementation: >-
  Реализовано (исходный статус был Proposed). connectors/DashSpec.Connector.WitDb: `WitDbConnector`
  (`QueryAsync`, `QueryDistinctStringsAsync`; параметры запроса — имя с префиксом `@`, `DbType =
  ResolvedDbType`, `CommandTimeout`), `WitDbConnectorPlugin` (`IConnectorPlugin`: Id = "witdb",
  DisplayName = "OutWit WitDatabase"; регистрирует `IDataSourceConnector` как singleton и опции
  `WitDbConnectorOptions` из секции `Providers:WitDb`), общий реестр соединений `WitDbSharedConnections`
  — в том же файле WitDbConnector.cs, отдельного файла нет: одно открытое `WitDbConnection` на файл
  (ключ — полный путь Data Source без учёта регистра; `:memory:` — по строке соединения), доступ под
  `SemaphoreSlim(1,1)`. Материализация — `SqlRowMaterializer.ResolveColumnOrdinals` + `ReadRow`
  (src/DashSpec.Abstractions/Data/Acquisition/SqlRowMaterializer.cs). Пакет OutWit.Database.AdoNet
  14.0.2 (connectors/DashSpec.Connector.WitDb/DashSpec.Connector.WitDb.csproj); Host ссылается на
  проект напрямую и копирует dll в папку connectors\ (src/DashSpec.Host/DashSpec.Host.csproj).
  Экземпляры: для стартового манифеста — `ConnectorRegistry`, для остальных —
  `ConnectorInstanceFactory.Create` (src/DashSpec.Host/Services/Connectors/ConnectorInstanceFactory.cs;
  `witdb` входит в поддерживаемые id). Системный источник: `HostTelemetryStore.InitializeDatabase`
  (src/DashSpec.Host/Services/Telemetry/HostTelemetryStore.cs) создаёт host-telemetry.witdb рядом с
  базой настроек, пишет host-telemetry.runtime.toml (`[providers.witdb]`, `command_timeout_seconds =
  30`, `max_rows = 50000`) и таблицы query_telemetry, host_metrics, host_logs; отчёт самодиагностики —
  встроенный src/DashSpec.Execution.Core/stdlib/monitoring/self_monitoring.ds, поток —
  telemetry_flows.ds (`use provider witdb`); запросы самого witdb в телеметрию не пишутся
  (`HostTelemetryStore.RecordQuery`, `HostReportConnectorResolver`). Внешние `.witdb`-файлы каталога:
  коннектор берёт файл из `connection_string` записи `[providers.witdb]`; примера или теста с внешним
  `.witdb` в дереве нет. Тестов коннектора нет (в tests упоминания witdb — только HostOpsResolutionTests
  и путь базы настроек в DashSpecWebApplicationFactory); отчёт самодиагностики собирает
  `Embedded_self_monitoring_report_compiles_and_builds_slot_plane`
  (tests/DashSpec.Execution.Compilation.Tests/DashSpecAssembledDiagnosticsTests.cs).
language: ru-RU
tags: [dashspec, adr, data, connectors]

dod:
  domain: data
  object: connectors
  decision: witdb-connector

boundaries:
  why: >-
    Собственная реляционная СУБД `WitDatabase` уже встроена в хост: по решению
    `host/control-center/witdb-settings` в `DashSpec.Host` работает встроенный движок `OutWit.Database`
    (`WitDB`) с ADO.NET-провайдером (`OutWit.Database.AdoNet`: `WitDbConnection`, `WitDbCommand`,
    `DbDataReader`), а материализатор `SqlRowMaterializer` в `DashSpec.Abstractions` работает поверх
    стандартного `DbDataReader`.
  when: >-
    Применяется к чтению `.witdb`-файлов отчётами: внешние файлы каталога и системный источник
    `host-telemetry.witdb`.
  where:
    include:
      - connectors/DashSpec.Connector.WitDb/**
      - src/DashSpec.Abstractions/Data/Acquisition/SqlRowMaterializer.cs
      - src/DashSpec.Host/Services/Telemetry/HostTelemetryStore.cs
      - src/DashSpec.Host/Services/Connectors/ConnectorInstanceFactory.cs
    exclude: []

decision:
  what: >-
    Создаётся встроенный коннектор `DashSpec.Connector.WitDb` (`IDataSourceConnector`, `Id = "witdb"`):
    использует `WitDbConnection` и `WitDbCommand` из `OutWit.Database.AdoNet`, материализует выборки
    через общий `SqlRowMaterializer.ReadRow(reader, schema, columnOrdinals, query.DateTimeFrame)` в
    `TypedRowBatch`, поддерживает внешние `.witdb`-файлы каталога и системный источник
    `host-telemetry.witdb`. Все обращения к одному файлу `.witdb` идут через одно открытое соединение
    под семафором (`WitDbSharedConnections`) — и чтение отчётов коннектором, и запись телеметрии
    хоста. Параметры провайдера — запись `[providers.witdb]` манифеста: `connection_string`,
    `command_timeout_seconds` (по умолчанию 30) и `max_rows` (по умолчанию 100 000); выборка сверх
    `max_rows` — ошибка.
  trade_off: ""

alternatives: []

invariants:
  - id: self-monitoring.witdb-connector-contract
    rule: >-
      Коннектор `DashSpec.Connector.WitDb` реализует `IDataSourceConnector` с `Id = "witdb"`,
      материализует выборки через `SqlRowMaterializer` в `TypedRowBatch` и поддерживает внешние
      `.witdb`-файлы и системный `host-telemetry.witdb`.
    enforcement: manual
  - id: self-monitoring.witdb-one-connection-per-file
    rule: >-
      На один файл `.witdb` держится одно открытое соединение `WitDbConnection`, доступ к нему
      сериализован семафором (`WitDbSharedConnections.Execute` / `ExecuteAsync`); коннектор и запись
      телеметрии хоста пользуются этим реестром.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: host/control-center/witdb-settings
    kind: complements
  - target: host/host-telemetry/channel-backed-telemetry-store
    kind: complements
  - target: quality/analyzers/data-acquisition-boundary
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: connectors/DashSpec.Connector.WitDb/WitDbConnector.cs
        member: WitDbConnector
      role: enforces
      invariants: [self-monitoring.witdb-connector-contract]
    - anchor:
        family: code
        file: connectors/DashSpec.Connector.WitDb/WitDbConnector.cs
        member: WitDbSharedConnections.ExecuteAsync
      role: enforces
      invariants:
        - self-monitoring.witdb-one-connection-per-file
        - self-monitoring.witdb-connector-contract
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/Telemetry/HostTelemetryStore.cs
        member: HostTelemetryStore.FlushBatchToWitDb
      role: enforces
      invariants: [self-monitoring.witdb-one-connection-per-file]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Data/Acquisition/SqlRowMaterializer.cs
        member: SqlRowMaterializer.ReadRow
      role: enforces
      invariants: [self-monitoring.witdb-connector-contract]
---

## Выполнение запроса

1. `WitDbConnector.QueryAsync` идёт через `WitDbSharedConnections.ExecuteAsync`: берёт запись реестра
   для файла, ждёт семафор и при необходимости открывает соединение.
2. `WitDbCommand` получает параметры запроса (имя с префиксом `@`, `DbType`, значение) и `CommandTimeout`
   из `command_timeout_seconds`.
3. `SqlRowMaterializer.ResolveColumnOrdinals` сопоставляет колонки результата со схемой строки запроса,
   `ReadRow` собирает `DashValue[]`, `TypedRowBatch.Create` — батч.
4. Строк больше `max_rows` — `InvalidOperationException` «SQL result exceeded max_rows (N). Narrow
   filters or raise [providers.witdb] max_rows.»

## Общие соединения

`WitDbSharedConnections` (connectors/DashSpec.Connector.WitDb/WitDbConnector.cs) — статический реестр:
на один файл `.witdb` одно открытое `WitDbConnection`, доступ сериализован `SemaphoreSlim(1, 1)`.
Им пользуются коннектор (`ExecuteAsync<T>`) и запись телеметрии хоста (`Execute` из
`HostTelemetryStore.InitializeDatabase` и `FlushBatchToWitDb`), поэтому читатели отчёта и писатель
телеметрии не спорят за файл и не поднимают отдельный движок на каждое соединение (каждое
`WitDbConnection.Open` строит свой `WitDatabase` со страничным кэшем).

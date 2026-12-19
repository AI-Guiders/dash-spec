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
  Реализовано (исходный статус был Proposed): connectors/DashSpec.Connector.WitDb (WitDbConnector,
  материализация через SqlRowMaterializer.ReadRow).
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
    exclude: []

decision:
  what: >-
    Создаётся встроенный коннектор `DashSpec.Connector.WitDb` (`IDataSourceConnector`, `Id = "witdb"`):
    использует `WitDbConnection` и `WitDbCommand` из `OutWit.Database.AdoNet`, материализует выборки
    через общий `SqlRowMaterializer.ReadRow(reader, schema, columnOrdinals, query.DateTimeFrame)` в
    `TypedRowBatch`, поддерживает внешние `.witdb`-файлы каталога и системный источник
    `host-telemetry.witdb`.
  trade_off: ""

alternatives: []

invariants:
  - id: self-monitoring.witdb-connector-contract
    rule: >-
      Коннектор `DashSpec.Connector.WitDb` реализует `IDataSourceConnector` с `Id = "witdb"`,
      материализует выборки через `SqlRowMaterializer` в `TypedRowBatch` и поддерживает внешние
      `.witdb`-файлы и системный `host-telemetry.witdb`.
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
        file: src/DashSpec.Abstractions/Data/Acquisition/SqlRowMaterializer.cs
        member: SqlRowMaterializer.ReadRow
      role: enforces
      invariants: [self-monitoring.witdb-connector-contract]
---

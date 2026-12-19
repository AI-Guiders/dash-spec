---
type: ADR
schema_version: 2
title: "Телеметрия и логи хоста: один фоновый писатель и отчёт самодиагностики"
description: >-
  Телеметрия и логи самого хоста пишутся одним асинхронным фоновым писателем через канал в
  отдельную базу `host-telemetry.witdb` и читаются встроенным отчётом самодиагностики.
status: accepted
implementation: >-
  Реализовано в основном. Хранилище — `HostTelemetryStore : BackgroundService`
  (src/DashSpec.Host/Services/Telemetry/HostTelemetryStore.cs): `Channel<object>` (bounded 4096,
  DropOldest, один читатель), писатель `RunBatchWriterAsync` (пачка до 128 записей, без таймера),
  сэмплер метрик раз в 15 секунд; в том же файле обёртка `TelemetryRecordingConnector` (виды
  `card_query`, `field_options`) и `HostTelemetryLoggerProvider`. Отчёт самодиагностики — встроенный
  ресурс `src/DashSpec.Execution.Core/stdlib/monitoring/self_monitoring.ds` (одна доска, 12
  карточек), его собирает тест `Embedded_self_monitoring_report_compiles_and_builds_slot_plane`
  (tests/DashSpec.Execution.Compilation.Tests/DashSpecAssembledDiagnosticsTests.cs). Отличия от
  текста решения (см. «Изменено по коду» в разделе «Схема таблиц»): писатель — сам класс
  `HostTelemetryStore`, а не `HostTelemetryWriterService`; пачка пишется на одном соединении без
  явной транзакции; флага `SkipTelemetry` нет — запросы коннектора `witdb` пропускаются по id
  (`RecordQuery`), логи — по префиксам категорий `DashSpec.Host.Services.Telemetry` и
  `OutWit.Database` (`RecordLog`); `ISpecLoadTraceSink` в коде нет; сэмплер не снимает CPU. Не
  внедрено: автоматическая ротация — удаления записей по окну хранения в HostTelemetryStore.cs
  нет (`max_rows = 50000` — этот ключ код сам пишет в создаваемый им `host-telemetry.runtime.toml`;
  это лимит строк результата провайдера witdb для отчёта, не лимит таблицы); в схеме нет колонок CatalogEntryId, ReportId, CardId, FlowId, CacheHit
  (есть ConnectorId, SqlPreview), в host_metrics нет CpuPercent и ActiveCircuits.
language: ru-RU
tags: [dashspec, adr, host, host-telemetry]

dod:
  domain: host
  object: host-telemetry
  decision: channel-backed-telemetry-store

boundaries:
  why: >-
    Нужно наблюдать за работой самого `DashSpec.Host` без чтения консоли и Event Viewer: время
    выполнения SQL-запросов, попадания в кеш (`FieldOptionsCache`), потребление памяти (`Working
    Set` / `Managed Heap`), ошибки подключения к источникам данных и системные предупреждения
    пишутся только в текстовый `ILogger` (консоль / Windows Event Log), а администратору и автору
    отчётов на сервере неудобно диагностировать медленные карточки, ошибки коннекторов или всплески
    памяти.
  when: >-
    Применяется к сбору телеметрии и логов самого `DashSpec.Host` и к отчёту самодиагностики.
  where:
    include:
      - src/DashSpec.Host/Services/Telemetry/HostTelemetryStore.cs
      - src/DashSpec.Execution.Core/stdlib/monitoring/self_monitoring.ds
    exclude: []

decision:
  what: >-
    Телеметрия и логи: отдельный файл БД `host-telemetry.witdb` рядом с `host-settings.witdb`;
    единый асинхронный писатель — сам `HostTelemetryStore : BackgroundService` — поверх
    `Channel<object>` (`BoundedChannelFullMode.DropOldest`) — все продюсеры (обёртка
    коннектора `TelemetryRecordingConnector`, `ILoggerProvider` `HostTelemetryLoggerProvider`,
    сэмплер метрик процесса) не ходят в БД напрямую, а за наносекунды кладут запись через
    `Channel.Writer.TryWrite(...)`; единственный фоновый consumer-поток (`RunBatchWriterAsync`)
    вычитывает пачки (до 128 записей, таймера нет) и пишет их в `host-telemetry.witdb` на одном
    соединении (`WitDbSharedConnections.Execute`) — писатель строго один, поэтому конфликты
    транзакций (`write-write conflict`) исключены по построению. Защита от рекурсии: запросы
    коннектора с id `witdb` не записываются (`RecordQuery`), логи категорий
    `DashSpec.Host.Services.Telemetry*` и `OutWit.Database*` — тоже (`RecordLog`), чтобы просмотр
    дашборда мониторинга не порождал записи о самом себе.
    Автоматическая ротация: фоновый писатель раз в час удаляет записи старше настраиваемого окна
    хранения (по умолчанию 7 дней или `max_rows = 100_000` на таблицу).
  trade_off: ""

alternatives: []

invariants:
  - id: self-monitoring.single-background-writer
    rule: >-
      Все продюсеры телеметрии и логов только кладут запись в неблокирующий `Channel`; в БД пишет
      единственный фоновый consumer-поток пачками (до 128 записей) на одном соединении
      (`WitDbSharedConnections.Execute`), без явной транзакции.
    enforcement: manual
  - id: self-monitoring.separate-telemetry-db
    rule: >-
      Телеметрия и логи пишутся в отдельный `host-telemetry.witdb` рядом с `host-settings.witdb`, а
      не в базу настроек.
    enforcement: manual
  - id: self-monitoring.no-self-recording
    rule: >-
      Запросы коннектора с id `witdb` и логи категорий `DashSpec.Host.Services.Telemetry*` /
      `OutWit.Database*` не порождают записей телеметрии (`HostTelemetryStore.RecordQuery`,
      `RecordLog`).
    enforcement: manual
  - id: self-monitoring.retention-policy
    rule: >-
      Фоновый писатель раз в час удаляет записи старше настраиваемого окна хранения (по умолчанию
      7 дней или `max_rows = 100_000` на таблицу).
    enforcement: manual
  - id: self-monitoring.report-is-plain-ds
    rule: >-
      Отчёт самодиагностики — обычный `.ds`-отчёт на стандартном языке, встроенный ресурс; он
      компилируется и собирает slot plane.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: host/control-center/witdb-settings
    kind: complements
  - target: presentation/layout/assembled-slot-plane
    kind: complements
  - target: compiler/compiler/report-compiler-port
    kind: complements
  - target: data/connectors/witdb-connector
    kind: complements
  - target: host/surface-blazor/embedded-report-component
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/Telemetry/HostTelemetryStore.cs
        member: HostTelemetryStore.RunBatchWriterAsync
      role: enforces
      invariants: [self-monitoring.single-background-writer]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/Telemetry/HostTelemetryStore.cs
        member: HostTelemetryStore.RecordQuery
      role: enforces
      invariants: [self-monitoring.no-self-recording]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/Telemetry/HostTelemetryStore.cs
        member: HostTelemetryStore.RecordLog
      role: enforces
      invariants: [self-monitoring.no-self-recording]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/Telemetry/HostTelemetryStore.cs
        member: HostTelemetryStore.FlushBatchToWitDb
      role: enforces
      invariants: [self-monitoring.separate-telemetry-db]
    - anchor:
        family: code
        file: tests/DashSpec.Execution.Compilation.Tests/DashSpecAssembledDiagnosticsTests.cs
        member: Embedded_self_monitoring_report_compiles_and_builds_slot_plane
      role: enforces
      invariants: [self-monitoring.report-is-plain-ds]
---

## Схема таблиц `host-telemetry.witdb`

По коду (`HostTelemetryStore.InitializeDatabase`):

1. **`query_telemetry`** — статистика каждого запроса карточки / фильтров:
    - `TimestampUtc` (`DATETIME`), `ConnectorId` (`TEXT`), `Kind` (`TEXT`: `card_query |
      field_options`), `DurationMs` (`INTEGER`), `RowCount` (`INTEGER`), `Status` (`TEXT`: `OK |
      ERROR`), `SqlPreview` (`TEXT`), `ErrorMessage` (`TEXT`).
2. **`host_metrics`** — периодический срез ресурсов процесса `DashSpec.Host` (каждые 15 секунд):
    - `TimestampUtc` (`DATETIME`), `WorkingSetMb` (`REAL`), `ManagedHeapMb` (`REAL`), `GcGen0`
      (`INTEGER`), `GcGen1` (`INTEGER`), `GcGen2` (`INTEGER`), `ThreadPoolThreads` (`INTEGER`).
3. **`host_logs`** — структурированный журнал событий хоста (уровни .NET `LogLevel`, от
   `Information`):
    - `TimestampUtc` (`DATETIME`), `Level` (`TEXT`), `Category` (`TEXT`), `Message` (`TEXT`),
      `ExceptionText` (`TEXT`).

**Изменено по коду (отдельного решения нет).** Было: писатель — `HostTelemetryWriterService :
BackgroundService` поверх `Channel<TelemetryEvent>`, пачка до 100 записей или раз в 500 мс, в одной
транзакции; защита от рекурсии — флаг `SkipTelemetry`, логи категории `DashSpec.Telemetry.*`; в
`query_telemetry` колонки `Id`, `CatalogEntryId`, `ReportId`, `CardId`, `FlowId`, `CacheHit` и вид
`spec_compile`, в `host_metrics` — `CpuPercent`, `ActiveCircuits`. Стало: писатель — сам класс
`HostTelemetryStore : BackgroundService` (src/DashSpec.Host/Services/Telemetry/HostTelemetryStore.cs)
поверх `Channel<object>` с записями `QueryTelemetryEntry` / `HostMetricSample` / `HostLogEntry`;
`RunBatchWriterAsync` вычитывает пачку до 128 записей без таймера и пишет её на одном соединении
через `WitDbSharedConnections.Execute` (connectors/DashSpec.Connector.WitDb/WitDbConnector.cs) —
явной транзакции нет; `RecordQuery` пропускает записи коннектора с id `witdb`, `RecordLog` —
категории с префиксами `DashSpec.Host.Services.Telemetry` и `OutWit.Database`; колонки таблиц — как
выше; последние 500 записей каждого вида дублируются в памяти (`MaxInMemoryItems`). Автоматическая
ротация из решения в коде не внедрена.

## Встроенный `.ds`-отчёт `stdlib/monitoring/self_monitoring.ds`

Отчёт пишется на стандартном языке DashSpec (`module section self_monitoring`, `namespace
DashSpec.Std.Monitoring.Report`; типы, потоки и диаграммы импортируются из
`DashSpec.Std.Monitoring.*`) и собирается в одну доску из 12 карточек:

1. Шесть KPI: `kpi_working_set`, `kpi_managed_heap`, `kpi_thread_pool`, `kpi_total_queries`,
   `kpi_avg_latency`, `kpi_failed_queries`.
2. Четыре графика: `working_set_chart`, `managed_heap_chart`, `query_latency_chart`,
   `log_levels_chart`.
3. Две таблицы: `recent_queries` (по `query_telemetry`) и `recent_logs` (по `host_logs`).

Фильтры тулбара: `connector_id`, `query_kind`, `query_status`, `log_level`, `log_category`; отдельно
объявлен параметр `rows_top` (вид `top`, по умолчанию 100). В решении отчёт описан иначе — три
вкладки (`overview`, `queries`, `logs`) в `stdlib/reports/`.

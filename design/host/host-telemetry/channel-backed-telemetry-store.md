---
type: ADR
schema_version: 2
title: "Телеметрия и логи хоста: один фоновый писатель и отчёт самодиагностики"
description: >-
  Телеметрия и логи самого хоста пишутся одним асинхронным фоновым писателем через канал в
  отдельную базу `host-telemetry.witdb` и читаются встроенным отчётом самодиагностики.
status: accepted
implementation: >-
  Реализовано в основном (исходный статус был Proposed). В коде есть хранилище HostTelemetryStore
  (src/DashSpec.Host/Services/Telemetry/HostTelemetryStore.cs): BackgroundService с каналом
  Channel<object> (bounded 4096, DropOldest), пакетный писатель RunBatchWriterAsync, сэмплер метрик
  раз в 15 секунд, обёртка TelemetryRecordingConnector и HostTelemetryLoggerProvider; встроенный
  отчёт — src/DashSpec.Execution.Core/stdlib/monitoring/self_monitoring.ds (в решении —
  stdlib/reports/); тест Embedded_self_monitoring_report_compiles_and_builds_slot_plane
  (tests/DashSpec.Execution.Compilation.Tests/DashSpecAssembledDiagnosticsTests.cs) собирает его
  (12 карточек). Расхождения: класса HostTelemetryWriterService и флага SkipTelemetry нет — запросы
  коннектора witdb пропускаются по id коннектора (RecordQuery); в схеме query_telemetry нет колонок
  CatalogEntryId, ReportId, CardId, FlowId, CacheHit (есть SqlPreview), в host_metrics нет CpuPercent и
  ActiveCircuits; удаления записей по окну хранения в HostTelemetryStore.cs не найдено, а max_rows =
  50000 в runtime TOML — лимит строк провайдера witdb (так его описывает сообщение коннектора).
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
    единый асинхронный писатель (`HostTelemetryWriterService : BackgroundService`) поверх
    `Channel<TelemetryEvent>` (`BoundedChannelFullMode.DropOldest`) — все продюсеры (обёртка
    коннектора, `ISpecLoadTraceSink`, `ILoggerProvider`, сэмплер памяти/CPU) не ходят в БД напрямую,
    а за наносекунды кладут запись через `Channel.Writer.TryWrite(...)`; единственный фоновый
    consumer-поток вычитывает пачки (batch до 100 записей или раз в 500 мс) и записывает их в
    `host-telemetry.witdb` в одной транзакции — писатель строго один, поэтому конфликты транзакций
    (`write-write conflict`) исключены по построению. Защита от рекурсии (`SkipTelemetry`): запросы
    самого коннектора `witdb` к `host-telemetry.witdb` и логи категории `DashSpec.Telemetry.*`
    помечаются флагом, чтобы просмотр дашборда мониторинга не порождал записи о самом себе.
    Автоматическая ротация: фоновый писатель раз в час удаляет записи старше настраиваемого окна
    хранения (по умолчанию 7 дней или `max_rows = 100_000` на таблицу).
  trade_off: ""

alternatives: []

invariants:
  - id: self-monitoring.single-background-writer
    rule: >-
      Все продюсеры телеметрии и логов только кладут запись в неблокирующий `Channel`; в БД пишет
      единственный фоновый consumer-поток пачками в одной транзакции.
    enforcement: manual
  - id: self-monitoring.separate-telemetry-db
    rule: >-
      Телеметрия и логи пишутся в отдельный `host-telemetry.witdb` рядом с `host-settings.witdb`, а
      не в базу настроек.
    enforcement: manual
  - id: self-monitoring.no-self-recording
    rule: >-
      Запросы коннектора `witdb` к `host-telemetry.witdb` и логи категории `DashSpec.Telemetry.*` не
      порождают новых записей о самих себе.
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
        file: tests/DashSpec.Execution.Compilation.Tests/DashSpecAssembledDiagnosticsTests.cs
        member: Embedded_self_monitoring_report_compiles_and_builds_slot_plane
      role: enforces
      invariants: [self-monitoring.report-is-plain-ds]
---

## Схема таблиц `host-telemetry.witdb`

1. **`query_telemetry`** — статистика каждого запроса карточки / фильтра / загрузки спецификации:
    - `Id` (`INTEGER PRIMARY KEY`), `TimestampUtc` (`TEXT`), `CatalogEntryId` (`TEXT`), `ReportId`
      (`TEXT`), `CardId` (`TEXT`), `FlowId` (`TEXT`), `ConnectorId` (`TEXT`), `Kind` (`TEXT`:
      `card_query | field_options | spec_compile`), `DurationMs` (`INTEGER`), `RowCount`
      (`INTEGER`), `CacheHit` (`INTEGER`), `Status` (`TEXT`: `ok | error | timeout`),
      `ErrorMessage` (`TEXT`).
2. **`host_metrics`** — периодический срез ресурсов процесса `DashSpec.Host` (каждые 15 секунд):
    - `TimestampUtc` (`TEXT`), `WorkingSetMb` (`REAL`), `ManagedHeapMb` (`REAL`), `GcGen0`
      (`INTEGER`), `GcGen1` (`INTEGER`), `GcGen2` (`INTEGER`), `CpuPercent` (`REAL`),
      `ActiveCircuits` (`INTEGER`), `ThreadPoolThreads` (`INTEGER`).
3. **`host_logs`** — структурированный журнал событий хоста (`Information`, `Warning`, `Error`,
    `Critical`):
    - `Id` (`INTEGER PRIMARY KEY`), `TimestampUtc` (`TEXT`), `Level` (`TEXT`), `Category` (`TEXT`),
      `Message` (`TEXT`), `ExceptionText` (`TEXT`).

## Встроенный `.ds`-отчёт `stdlib/reports/self_monitoring.ds`

Отчёт пишется на стандартном языке DashSpec (`namespace DashSpec.Std.Monitoring`) и включает три
вкладки (`tab`):

1. **Обзор и ресурсы (`overview`):**
    - KPI-карточки: `Working Set (MB)`, `Managed Heap (MB)`, `Active Sessions`, `Avg Query (ms)`,
      `Cache Hit (%)`, `Errors (24h)`.
    - Линейные графики (`line`, `grid_lines = both`): динамика памяти/GC и времени ответа запросов
      по времени.
2. **Статистика запросов (`queries`):**
    - Топ самых долгих карточек и потоков (`bar`) с кликом в компактную дрилл-таблицу
      (`use table_compact`) конкретных запусков.
    - Статистика популярности отчётов каталога (из `catalog_usage`).
3. **Журнал событий (`logs`):**
    - Детальная таблица (`use table_detail`) по `host_logs` с фильтрами по `Level` (`Error`,
      `Warning`, `Information`), `Category`, дате/времени и кнопкой быстрого копирования
      столбца/ошибки.

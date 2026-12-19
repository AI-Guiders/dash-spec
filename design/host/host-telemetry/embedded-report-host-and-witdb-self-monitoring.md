---
type: ADR
schema_version: 2
title: "Встраиваемая поверхность отчёта, коннектор WitDB и самодиагностика хоста"
description: >-
  Любой `.ds`-отчёт встраивается в произвольную страницу хоста изолированным компонентом, а
  телеметрия и логи самого Host пишутся одним фоновым писателем в отдельную базу и читаются
  встроенным отчётом самодиагностики через коннектор `witdb`.
status: accepted
implementation: >-
  Реализовано в основном (исходный статус был Proposed). Целевая архитектура: компонент <DashSpecEmbeddedReport /> с изолированным DashboardSession /
  DashboardPageController для встраивания любого .ds-отчёта в любую страницу хоста (/admin/monitoring,
  /studio, модальные панели); коннектор DashSpec.Connector.WitDb (id = witdb); асинхронный
  неблокирующий сборщик телеметрии и логов через Channel<T> в host-telemetry.witdb (query_telemetry,
  host_metrics, host_logs) и встроенный отчёт stdlib/reports/self_monitoring.ds. На момент переезда
  в коде есть: компонент DashSpecEmbeddedReport
  (src/DashSpec.Surface.Blazor/Components/Dashboard/DashSpecEmbeddedReport.razor, регистрируется в
  SurfaceCompositionServices), коннектор connectors/DashSpec.Connector.WitDb (WitDbConnector,
  материализация через SqlRowMaterializer.ReadRow), хранилище HostTelemetryStore
  (src/DashSpec.Host/Services/Telemetry/HostTelemetryStore.cs): BackgroundService с каналом
  Channel<object> (bounded 4096, DropOldest), пакетный писатель RunBatchWriterAsync, сэмплер метрик
  раз в 15 секунд, обёртка TelemetryRecordingConnector и HostTelemetryLoggerProvider; встроенный
  отчёт — src/DashSpec.Execution.Core/stdlib/monitoring/self_monitoring.ds (в решении —
  stdlib/reports/); тест Embedded_self_monitoring_report_compiles_and_builds_slot_plane
  (tests/DashSpec.Execution.Compilation.Tests/DashSpecAssembledDiagnosticsTests.cs) собирает его
  (12 карточек). Расхождения: класса HostTelemetryWriterService и флага SkipTelemetry нет — запросы
  коннектора witdb пропускаются по id коннектора (RecordQuery); EmbeddedSpecSource.FromStdlib не
  найден — HostAdminSection.razor передаёт SpecText="@TelemetryStore.SelfMonitoringSpecText"; в
  схеме query_telemetry нет колонок CatalogEntryId, ReportId, CardId, FlowId, CacheHit (есть
  SqlPreview), в host_metrics нет CpuPercent и ActiveCircuits; удаления записей по окну хранения в
  HostTelemetryStore.cs не найдено, а max_rows = 50000 в runtime TOML — лимит строк провайдера
  witdb (так его описывает сообщение коннектора).
language: ru-RU
tags: [dashspec, adr, host-telemetry]

dod:
  domain: host
  object: host-telemetry
  decision: embedded-report-host-and-witdb-self-monitoring

boundaries:
  why: >-
    Нужно наблюдать за работой самого `DashSpec.Host` без чтения консоли и Event Viewer: время
    выполнения SQL-запросов, попадания в кеш (`FieldOptionsCache`), потребление памяти (`Working
    Set` / `Managed Heap`), ошибки подключения к источникам данных и системные предупреждения
    пишутся только в текстовый `ILogger` (консоль / Windows Event Log), а администратору и
    автору отчётов на сервере неудобно диагностировать медленные карточки, ошибки коннекторов или
    всплески памяти. Собственная реляционная СУБД `WitDatabase` уже встроена в хост: по решению
    `host/control-center/witdb-settings` в `DashSpec.Host` работает встроенный движок `OutWit.Database`
    (`WitDB`) с ADO.NET-провайдером (`OutWit.Database.AdoNet`: `WitDbConnection`, `WitDbCommand`,
    `DbDataReader`), а материализатор `SqlRowMaterializer` в `DashSpec.Abstractions` работает поверх
    стандартного `DbDataReader`. Рендеринг `.ds`-отчётов не должен быть привязан только к корневому
    маршруту `/`: ядро отображения (`DashboardTabBoard`, `HostTabBoardSlot`, `DashboardCardSlot`,
    `DashboardCardView`) зависит только от экземпляра `DashboardPageController` и `DashboardSession`,
    а не от URL страницы.
  when: >-
    Применяется к встраиванию `.ds`-отчёта в любую страницу хоста — Control Center (`/admin/monitoring`
    и `/admin/logs`), `/studio` (предпросмотр и профилировщик запросов), пользовательские или
    плагинные маршруты — и к сбору телеметрии и логов самого `DashSpec.Host`.
  where:
    include:
      - src/DashSpec.Host/Services/Telemetry/HostTelemetryStore.cs
      - src/DashSpec.Host/Components/ControlCenter/HostAdminSection.razor
      - connectors/DashSpec.Connector.WitDb/**
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashSpecEmbeddedReport.razor
      - src/DashSpec.Surface.Blazor/Composition/SurfaceCompositionServices.cs
      - src/DashSpec.Execution.Core/stdlib/monitoring/self_monitoring.ds
    exclude: []

decision:
  what: >-
    В `DashSpec.Surface.Blazor` выделяется самодостаточный компонент `<DashSpecEmbeddedReport />`:
    он создаёт изолированные экземпляры `DashboardSession` и `DashboardPageController` (не
    перезаписывая глобальный `CatalogUsage` зрителя на `/`) и рендерит переданный `.ds`-модуль — из
    файла или встроенного ресурса `stdlib/reports/*.ds`. Создаётся встроенный коннектор
    `DashSpec.Connector.WitDb` (`IDataSourceConnector`, `Id = "witdb"`): использует `WitDbConnection`
    и `WitDbCommand` из `OutWit.Database.AdoNet`, материализует выборки через общий
    `SqlRowMaterializer.ReadRow(reader, schema, columnOrdinals, query.DateTimeFrame)` в
    `TypedRowBatch`, поддерживает внешние `.witdb`-файлы каталога и системный источник
    `host-telemetry.witdb`. Телеметрия и логи: отдельный файл БД `host-telemetry.witdb` рядом с
    `host-settings.witdb`; единый асинхронный писатель (`HostTelemetryWriterService :
    BackgroundService`) поверх `Channel<TelemetryEvent>` (`BoundedChannelFullMode.DropOldest`) — все
    продюсеры (обёртка коннектора, `ISpecLoadTraceSink`, `ILoggerProvider`, сэмплер памяти/CPU) не
    ходят в БД напрямую, а за наносекунды кладут запись через `Channel.Writer.TryWrite(...)`;
    единственный фоновый consumer-поток вычитывает пачки (batch до 100 записей или раз в 500 мс) и
    записывает их в `host-telemetry.witdb` в одной транзакции — писатель строго один, поэтому
    конфликты транзакций (`write-write conflict`) исключены по построению. Защита от рекурсии
    (`SkipTelemetry`): запросы самого коннектора `witdb` к `host-telemetry.witdb` и логи категории
    `DashSpec.Telemetry.*` помечаются флагом, чтобы просмотр дашборда мониторинга не порождал записи
    о самом себе. Автоматическая ротация: фоновый писатель раз в час удаляет записи старше
    настраиваемого окна хранения (по умолчанию 7 дней или `max_rows = 100_000` на таблицу).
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
  - id: self-monitoring.embedded-report-isolated-session
    rule: >-
      `<DashSpecEmbeddedReport />` создаёт изолированные `DashboardSession` и
      `DashboardPageController` и не перезаписывает глобальный `CatalogUsage` зрителя на `/`.
    enforcement: manual
  - id: self-monitoring.witdb-connector-contract
    rule: >-
      Коннектор `DashSpec.Connector.WitDb` реализует `IDataSourceConnector` с `Id = "witdb"`,
      материализует выборки через `SqlRowMaterializer` в `TypedRowBatch` и поддерживает внешние
      `.witdb`-файлы и системный `host-telemetry.witdb`.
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
  - target: quality/analyzers/data-acquisition-boundary
    kind: complements
  - target: presentation/layout/assembled-slot-plane
    kind: complements
  - target: plugins/studio/host-plugin
    kind: complements
  - target: compiler/compiler/language-ds-plugin-and-stdlib-presets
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
        file: src/DashSpec.Surface.Blazor/Components/Dashboard/DashSpecEmbeddedReport.razor
        member: DashSpecEmbeddedReport
      role: enforces
      invariants: [self-monitoring.embedded-report-isolated-session]
    - anchor:
        family: code
        file: src/DashSpec.Host/Components/ControlCenter/HostAdminSection.razor
        member: HostTelemetryStore
      role: subject
      invariants: [self-monitoring.embedded-report-isolated-session]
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
    - anchor:
        family: code
        file: tests/DashSpec.Execution.Compilation.Tests/DashSpecAssembledDiagnosticsTests.cs
        member: Embedded_self_monitoring_report_compiles_and_builds_slot_plane
      role: enforces
      invariants: [self-monitoring.report-is-plain-ds]
---

## Встраиваемый компонент `<DashSpecEmbeddedReport />`

```razor
<DashSpecEmbeddedReport SpecSource="@EmbeddedSpecSource.FromStdlib("reports/self_monitoring.ds")"
                        ShowCatalogSelector="false" />
```

Полноценные интерактивные `.ds`-отчёты (фильтры, графики, матрицы, дрилл, таблицы с копированием
столбцов) размещаются внутри Control Center (`/admin/monitoring` и `/admin/logs`), внутри `/studio`
и на любых пользовательских или плагинных маршрутах.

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

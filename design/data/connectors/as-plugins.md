---
type: ADR
schema_version: 2
title: "Коннекторы как плагины"
description: >-
  Коннектор источника данных — не часть ядра, а плагин: контракт лежит в абстракциях, dll
  коннектора лежит в connectors/, Host грузит его по манифесту @runtime; фильтры остаются в ядре.
status: accepted
implementation: >-
  Реализовано. Контракт — src/DashSpec.Abstractions/Connectors (IConnectorPlugin,
  IDataSourceConnector, ConnectorRegistry); загрузчик — ConnectorPluginLoader в
  src/DashSpec.Host/Plugins; в connectors/ лежат коннекторы SqlServer, Postgres и WitDb.
  Проверено на момент переезда: QueryAsync возвращает TypedRowBatch; @runtime обязателен
  («Default catalog entry .dashspec must declare @runtime»), @config — устаревший псевдоним;
  Host требует в манифесте [[plugins.load]] и хотя бы один [providers.*] connection_string;
  флаг data-plugin в коде — IsProvider (src/DashSpec.Abstractions/Plugins/DashSpecPluginManifest.cs);
  ключевое слово connector в теле отчёта разбирается (ReportBodyParser.fs). Не найдены:
  samples/demo/demo.toml, src/DashSpec.Host/dash-spec.toml, переменная окружения
  Connectors__SqlServer__ConnectionString. Bootstrap-файл Host теперь держит [host] dashhost, а не
  [dashboard] spec_path — см. host/host-shell/dashhost-module.
language: ru-RU
tags: [dashspec, adr, connectors]

dod:
  domain: data
  object: connectors
  decision: as-plugins

boundaries:
  why: >-
    В v0.1 SQL Server был зашит в `DashSpec.Data`. Нужны другие источники (Postgres, mock, Parquet)
    без раздувания host.
  when: >-
    Применяется к подключению источника данных к Host. Фильтры остаются в Core + `.dashspec` — это
    не зона коннектора. Не входит в решение v0.2: hot reload плагинов, коннектор-специфичные типы
    фильтров, Forge host plugin (отдельное решение).
  where:
    include:
      - src/DashSpec.Abstractions/Connectors/**
      - src/DashSpec.Abstractions/Plugins/DashSpecPluginManifest.cs
      - src/DashSpec.Host/Plugins/**
      - connectors/**
    exclude:
      - src/DashSpec.Modeling.Parse/Filter/**

decision:
  what: >-
    Четыре слоя. Абстракции: `IConnectorPlugin`, `IDataSourceConnector`, `CompiledQuery`,
    `ConnectorRegistry`. Ядро: парсер, `FilterDefinition`, `QueryCompiler`, полезные нагрузки
    диаграмм и таблиц. Коннекторы: отдельные dll в `connectors/`. Host: загрузчик плагинов, Blazor
    UI фильтров, оркестрация. Манифест — TOML из `@runtime` в `.dashspec` (`@config` — устаревший
    псевдоним): секции `[providers.*]`, `[plugins]`, `[[plugins.load]]` с `is_provider = true` у
    data-plugin. `@runtime` обязателен: путь к TOML-манифесту относительно `.dashspec`, без него
    host не стартует. `connector <id>` — id плагина из `[plugins]` того же TOML. Bootstrap-файл
    Host (`src/DashSpec.Host/dash-spec.toml`) содержит только `[dashboard] spec_path` — где лежит
    `.dashspec`. Новый backend = новая dll в `connectors/` плюс строка в манифесте; фильтры в
    config коннектора не дублируются.
  trade_off: ""

alternatives: []

invariants:
  - id: connectors.contract-in-abstractions
    rule: >-
      Контракт коннектора (`IConnectorPlugin`, `IDataSourceConnector`, `CompiledQuery`,
      `ConnectorRegistry`) живёт в абстракциях; коннектор — отдельная dll в `connectors/`,
      подключённая строкой в манифесте.
    enforcement: manual
  - id: connectors.runtime-manifest-required
    rule: >-
      `@runtime` обязателен: путь к TOML-манифесту задаётся относительно `.dashspec`; без
      `@runtime` host не стартует.
    enforcement: manual
  - id: connectors.filters-stay-in-core
    rule: >-
      Фильтры остаются в ядре и в `.dashspec`; в config коннектора они не дублируются.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: plugins/abstractions/sdk
    kind: complements
  - target: language/document/runtime-directive
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Connectors/IConnectorPlugin.cs
        member: IConnectorPlugin
      role: enforces
      invariants: [connectors.contract-in-abstractions]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Connectors/IDataSourceConnector.cs
        member: IDataSourceConnector.QueryAsync
      role: enforces
      invariants: [connectors.contract-in-abstractions]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Connectors/ConnectorRegistry.cs
        member: ConnectorRegistry
      role: subject
      invariants: [connectors.contract-in-abstractions]
    - anchor:
        family: code
        file: src/DashSpec.Host/Plugins/ConnectorPluginLoader.cs
        member: ConnectorPluginLoader.RegisterPlugins
      role: enforces
      invariants: [connectors.contract-in-abstractions]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/HostBootstrapService.cs
        member: HostBootstrapService.ValidateRuntimeConfig
      role: enforces
      invariants: [connectors.runtime-manifest-required]
    - anchor:
        family: code
        file: src/DashSpec.Host/Configuration/DashSpecHostApplicationBuilderExtensions.cs
        member: DashSpecHostApplicationBuilderExtensions
      role: enforces
      invariants: [connectors.runtime-manifest-required]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/Parsing/DashSpecParser.cs
        member: ReadRuntimePath
      role: subject
      invariants: [connectors.runtime-manifest-required]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Filter/FilterTypes.fs
        member: FilterDefinition
      role: subject
      invariants: [connectors.filters-stay-in-core]
---

## Слои

| Слой | Ответственность |
|------|-----------------|
| **DashSpec.Abstractions** | `IConnectorPlugin`, `IDataSourceConnector`, `CompiledQuery`, `ConnectorRegistry` |
| **DashSpec.Core** | parser, `FilterDefinition`, `QueryCompiler`, chart/table payloads |
| **DashSpec.Connector.*** | dll в `connectors/` |
| **DashSpec.Host** | plugin loader, Blazor UI фильтров, orchestration |

## Контракт

```csharp
public interface IConnectorPlugin
{
    string Id { get; }
    void ConfigureServices(IServiceCollection services, IConfiguration configuration);
}

public interface IDataSourceConnector
{
    string Id { get; }
    Task<…> QueryAsync(CompiledQuery query, …);
    Task<…> QueryDistinctStringsAsync(string sql, …);
}
```

Manifest: TOML из **`@runtime`** в `.dashspec` (alias `@config` deprecated) — секции `[providers.*]`,
`[plugins]`, `[[plugins.load]]` (`is_provider = true` на data-plugin entries).

Пример `samples/demo/demo.toml`: `connection_string`, `plugins`, `[[plugins.load]]`.

## Dashboard → connector

```text
@runtime "demo.toml"

@dashboard demo_soak
dashboard "…" {
  connector sqlserver
  …
}
```

- **`@runtime`** — **обязателен**. Путь к TOML manifest **относительно `.dashspec`**. Без `@runtime`
  host не стартует. (`@config` — deprecated alias, см. `language/document/runtime-directive`.)
- **`connector sqlserver`** — id плагина из `[plugins]` в том же TOML.

## Секреты

Правка TOML локально, `dash-spec.local.toml` в `.gitignore` как отдельный `@runtime`, или env
`Connectors__SqlServer__ConnectionString`.

## See also

- Связанное внешнее решение: FORGE-ADR-0014 (репозиторий agent-forge); в `related` не переносится,
  так как лежит вне карты адресов этого репозитория.
- Фильтры: [docs/FILTERS_RU.md](../../../docs/FILTERS_RU.md).
- Демо: `samples/demo/demo.toml` через `@runtime` в `demo-soak.dashspec`.

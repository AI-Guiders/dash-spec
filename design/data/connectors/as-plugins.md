---
type: ADR
schema_version: 2
title: "Коннекторы как плагины"
description: >-
  Коннектор источника данных — не часть ядра, а плагин: контракт лежит в абстракциях, dll
  коннектора лежит в connectors/, Host грузит его по манифесту (`runtime { manifest = … }`);
  фильтры остаются в ядре.
status: accepted
implementation: >-
  Реализовано. Контракт — src/DashSpec.Abstractions/Connectors: `IConnectorPlugin` (Id,
  DisplayName, ConfigureServices), `IDataSourceConnector` (QueryAsync(CompiledQuery,
  CancellationToken) → TypedRowBatch, QueryDistinctStringsAsync), `ConnectorRegistry`
  (Resolve(providerId, defaultProviderId)), `ConnectorPluginManifest` (DefaultProviderId, Plugins).
  Загрузчик — ConnectorPluginLoader (src/DashSpec.Host/Plugins/ConnectorPluginLoader.cs: LoadManifest,
  RegisterPlugins — грузит dll из папки connectors/, id плагина должен совпадать с id записи);
  экземпляры для остальных runtime-манифестов — ConnectorInstanceFactory
  (src/DashSpec.Host/Services/Connectors: sqlserver, postgres|postgresql, witdb). В connectors/ лежат
  коннекторы SqlServer, Postgres и WitDb.
  Манифест: блок `runtime { manifest = … }` спеки — языковые поверхности `@runtime` / `@config`
  удалены (language/document/runtime-directive); без него дефолтная запись каталога не стартует
  («Default catalog entry .dashspec must declare @runtime»,
  src/DashSpec.Host/Configuration/DashSpecHostApplicationBuilderExtensions.cs). Host требует в
  манифесте [[plugins.load]] и хотя бы один [providers.*] connection_string
  (HostBootstrapService.ValidateRuntimeConfig); манифест — TOML-файл или модуль `module runtime
  <id>` в `.ds` (DashSpecTomlLoader.LoadFile, src/DashSpec.Host/Configuration/DashSpecTomlLoader.cs);
  ключи `[connectors.*]`, `default_connector_id`, `is_connector` отвергаются. Флаг data-plugin —
  IsProvider (src/DashSpec.Abstractions/Plugins/DashSpecPluginManifest.cs; в Host — IsProvider у
  записи загрузки, DashSpecTomlLoader). Ключевое слово `connector` в теле отчёта — парс-ошибка:
  провайдер объявляется на source потока (`use provider <id>`,
  src/DashSpec.Modeling.Parse/Document/ReportBodyParser.fs). Bootstrap-файл Host держит
  `[host] dashhost`, а не `[dashboard] spec_path` (`spec_path` в коде нет) — см.
  host/host-shell/dashhost-module и host/catalog/dashcatalog. Не найдены: samples/demo/demo.toml,
  файл src/DashSpec.Host/dash-spec.toml (код ищет `dash-spec.toml` в корне содержимого —
  HostBootstrapService.cs), переменная окружения Connectors__SqlServer__ConnectionString.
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
      - src/DashSpec.Host/Services/Connectors/**
      - connectors/**
    exclude:
      - src/DashSpec.Modeling.Parse/Filter/**

decision:
  what: >-
    Четыре слоя. Абстракции: `IConnectorPlugin`, `IDataSourceConnector`, `CompiledQuery`,
    `ConnectorRegistry`. Ядро: парсер, `FilterDefinition`, `QueryCompiler`, полезные нагрузки
    диаграмм и таблиц. Коннекторы: отдельные dll в `connectors/`. Host: загрузчик плагинов, Blazor
    UI фильтров, оркестрация. Манифест — TOML, на который ссылается блок `runtime { manifest = … }`
    спеки (`language/document/runtime-directive`; поверхности `@runtime` и `@config` удалены), либо
    модуль `module runtime <id>` в `.ds`: секции `[providers.*]`, `[plugins]`, `[[plugins.load]]` с
    `is_provider = true` у data-plugin. Манифест обязателен: без него дефолтная запись каталога не
    стартует. Данные отчёта выбирает провайдер — `use provider <id>` на source потока, где `<id>` —
    запись `[providers.<id>]` того же манифеста; `connector <id>` в теле отчёта — парс-ошибка.
    Bootstrap-файл Host (`dash-spec.toml`) — инфраструктура хоста (`[host] dashhost` — путь к
    модулю хоста, `host/host-shell/dashhost-module`), а не список отчётов. Новый backend = новая dll
    в `connectors/` плюс строка в манифесте; фильтры в config коннектора не дублируются.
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
      Манифест обязателен: блок `runtime { manifest = … }` спеки задаёт путь к TOML-манифесту
      относительно файла спеки (`language/document/runtime-directive`); без него дефолтная запись
      каталога не стартует.
    enforcement: manual
  - id: connectors.filters-stay-in-core
    rule: >-
      Фильтры остаются в ядре и в спеке отчёта (`.ds`); в config коннектора они не дублируются.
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
        file: src/DashSpec.Host/Services/Connectors/ConnectorInstanceFactory.cs
        member: ConnectorInstanceFactory.Create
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
    string DisplayName { get; }
    void ConfigureServices(IServiceCollection services, IConfiguration configuration);
}

public interface IDataSourceConnector
{
    string Id { get; }
    Task<TypedRowBatch> QueryAsync(CompiledQuery query, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> QueryDistinctStringsAsync(string sql, CancellationToken cancellationToken = default);
}
```

(По src/DashSpec.Abstractions/Connectors/IConnectorPlugin.cs и IDataSourceConnector.cs.)

Manifest: TOML из **`@runtime`** в `.dashspec` (alias `@config` deprecated) — секции `[providers.*]`,
`[plugins]`, `[[plugins.load]]` (`is_provider = true` на data-plugin entries).

Сейчас — блок `runtime { manifest = "…" }` в спеке, поверхностей `@runtime` и `@config` в языке нет
(`language/document/runtime-directive`); манифест может быть и модулем `module runtime <id>` в `.ds`
(`DashSpecTomlLoader.LoadFile`).

Файла `samples/demo/demo.toml` в дереве нет. Сейчас — `samples/demo/demo.local.toml.example`
(`[providers.sqlserver]`, `[plugins] default_provider_id`, `[[plugins.load]]`) и модуль
`samples/demo/demo-runtime.ds`.

## Dashboard → connector

Пример ниже — в синтаксисе на момент решения; действующая форма — см.
`language/document/runtime-directive` и `language/document/authoring-layers`.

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

Сейчас: `connector` в теле отчёта — парс-ошибка; провайдер указывается на source потока —
`use provider <id>` (src/DashSpec.Modeling.Parse/Document/ReportBodyParser.fs,
`language/document/authoring-layers`).

## Секреты

Правка TOML локально, `dash-spec.local.toml` в `.gitignore` как отдельный `@runtime`, или env
`Connectors__SqlServer__ConnectionString`.

Сейчас: в `.gitignore` стоят локальные `dash-spec.local.toml` и `samples/demo/demo.local.toml`
(образец — `samples/demo/demo.local.toml.example`); для модуля runtime в `.ds` рядом с ним
подмешивается файл `<имя>.local.ds` (`DashSpecTomlLoader.cs`); переменная
`Connectors__SqlServer__ConnectionString` в коде не найдена.

## See also

- Связанное внешнее решение: FORGE-ADR-0014 (репозиторий agent-forge); в `related` не переносится,
  так как лежит вне карты адресов этого репозитория.
- Фильтры: [docs/FILTERS_RU.md](../../../docs/FILTERS_RU.md).
- Демо (сейчас): модуль `samples/demo/demo-runtime.ds`, отчёт `samples/demo/demo-soak.ds`; на момент
  решения — `samples/demo/demo.toml` через `@runtime` в `demo-soak.dashspec` (файла `demo.toml` в
  дереве нет).

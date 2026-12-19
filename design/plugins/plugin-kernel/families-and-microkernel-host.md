---
type: ADR
schema_version: 2
title: "Plugin families and microkernel host"
description: >-
  Host — тонкий microkernel (load, capabilities, dispatch, page shell), а расширения платформы
  делятся на plugin-семейства со слоями spine / domain / extension: новый keyword или diagram kind
  больше не требует правки Core или Host.
status: accepted
implementation: >-
  Внедрено: контракт плагина `IDashSpecPlugin` (`RegisterContributors`), tier (`PluginTier`:
  `Core` / `Extended` / `Product`) и манифест `DashSpecPluginManifest`
  (`src/DashSpec.Abstractions/Plugins`); ядро `DashSpecPluginComposition.Compose` с реестром
  `DashSpecContributorRegistry` и чтением секции `[plugins]` файла `dash-spec.toml`
  (`DashSpecPluginsToml`, `src/DashSpec.Composition/Plugins`); веб-Host оркестрирует ядро через
  `src/DashSpec.Host/Plugins/DashSpecPluginLoader.cs`. Хуки семейств — дескрипторы реестра:
  `AddDiagramKind`, `AddExtensionBlock`, `AddInteractionHandler`, `AddActionHandler`,
  `AddCardChrome`, `AddVizRenderer`; интерфейсов `IDiagramKindContributor`,
  `IInteractionContributor`, `ICardChromeContributor`, `IExtensionBlockPlugin`, `IVizRenderer`
  в коде нет. Встроенные плагины (tier `core`): `language_ds`, `scope_builtin`, `diagram_builtin`,
  `on_click_default`, `card_views`, `viewer_presentation`, `viewer_slot_position`
  (`src/DashSpec.Composition/Plugins/Builtins`), `filter_widgets_builtin`, `viz_host`,
  `viz_echarts`, `viz_radzen`, `input` (`plugins/**`); tier `extended`: `command_bar`,
  `card_export`, `card_views` (плагин `DashSpec.Plugin.ViewSwitch`), `graph_render`, `studio`,
  `dashspec_diagnostics`; tier `product`: `dashspec_admin`, `dashspec_git`, `dashspec_links`.
  Снимок capabilities отдаёт `GET /diagnostics/capabilities` (плагин `dashspec_diagnostics`,
  включается bundle'ем), а не `/dev/capabilities`. `IConnectorPlugin` грузит отдельный
  `ConnectorPluginLoader` (`src/DashSpec.Host/Plugins`). Шаблон один —
  `templates/dashspec-extension` (`dotnet new dashspec-extension`, плагин хост-расширения).
  Не внедрено: `/dev/capabilities`; `dashspec lint` и baseline-тест снимка capabilities (тестов
  на capabilities нет); переменная `DASHSPEC_PLUGIN_BUNDLE`; JSON Schema `dashspec.plugin.json`;
  интерфейс `IQueryShapeContributor`; шаблон `dotnet new dashspec-diagram`; анализаторы с id
  `DSPEC001` (есть другие — `DSPEC020–042` в `src/DashSpec.Analyzers`, про границы слоёв и
  текстовые операции, не про владение плагинов); теста на дубль `KindId` / `BlockKeyword` /
  `HandlerId` нет (дубль даёт исключение при регистрации). Версия `DashSpec.Abstractions` —
  0.2.0, не 1.x. Правило включения по `use` код не выполняет — см. абзац «Изменено по коду»
  в разделе «DSL: load vs use».
language: ru-RU
tags: [dashspec, adr, plugin-kernel]

dod:
  domain: plugins
  object: plugin-kernel
  decision: families-and-microkernel-host

boundaries:
  why: >-
    DashSpec накапливает extension points по частям: connectors — DLL + `[[plugins.load]]`
    (`data/connectors/as-plugins`); diagram kinds — hardcoded `DiagramKindRegistry`
    (`language/diagram/kinds-registry`); viz backends — `IVizPlugin` + monolithic `switch`
    (`host/host/solid-ports-viz-registry`); card blocks / click UX — Core parser + Host
    (`presentation/card-click/bounded-interactions`); extension blocks —
    `language/extension-block/plugins`. Каждый новый keyword или diagram kind тянет PR в
    Core/Host. Блочный dispatcher (`language/document/authoring-layers`) уже готов к регистрации
    handler'ов извне, но модель «один интерфейс на всё» недостаточна. Нужна единая plugin-family
    архитектура: Host — тонкий microkernel; spine plugins — generic инфраструктура семейства;
    domain plugins — конкретные kinds/blocks; extension plugins — product-specific слой на hook'ах
    domain/spine, без правки Host.
  when: >-
    Применяется ко всем точкам расширения платформы: коннекторы, kinds диаграмм, viz-рендеры,
    обработчики клика, chrome карточки, extension-блоки. Тонкое ядро не выносится в плагины без
    отдельного решения: document skeleton (`@kind`, `runtime`, `wiring`, `report`), `filter`,
    `bind`, `datasource`, базовый `QueryCompiler`, `set … from x|y|value`, `goto tab|page`, merge
    `presentation` / library presets; таксономия `DataFamily` (небольшая) — Core + отдельное
    решение на новое семейство. Произвольный SQL и выражения в spec отвергнуты. Tier D+ (своя форма
    запроса, pivot, multi-query) — отдельный контракт и отдельное решение платформы, не путь по
    умолчанию для extension.
  where:
    include:
      - src/DashSpec.Abstractions/Plugins/**
      - src/DashSpec.Composition/Plugins/**
      - src/DashSpec.Host/Plugins/**
      - src/DashSpec.Modeling.Parse/Card/ModuleExtensionsParser.fs
    exclude: []

decision:
  what: >-
    Runtime делится на три слоя: microkernel (orchestration, слияние реестров, capabilities, тонкий
    Blazor shell), spine (generic контракты и дефолтный dispatch семейства), domain (эталонные
    kinds/blocks: line, heatmap, table, default `on click`) и extension (product DLL); добавление
    плагина любого слоя не меняет Host после v1-инфраструктуры. Расширения делятся на семейства, а
    не на один `IPlugin`; семейство = общий spine + hook-контракты + опциональные extension DLL:
    connector (без изменений), diagram (spine + kinds + merged registry; query compile остаётся в
    Core — плагин декларирует required bindings, а не SQL), viz (реестр `IVizPlugin`; рендерер
    объявляет семейства данных, которые рисует, на семейство — один рендерер, и выбор идёт по
    семейству вместо hardcoded switch и `render` в спеке —
    `presentation/render-stack/renderer-resolution`), interaction (spine +
    `on_click_default` + `card_export`; Core keeps `set` / `goto`, презентация — через
    contributors), extension block. Правило product split: domain plugin владеет данными и
    основной поверхностью; extension вешается на hook interface, и domain не импортирует extension;
    без extension — degraded mode; soft dependency (extension без domain consumer) грузится с lint
    warning, без runtime error. Один контракт загрузки: loader facade (эволюция
    `ConnectorPluginLoader`) с `IDashSpecPlugin` и `RegisterContributors`, сливающим вклад в реестры
    семейств; legacy `IConnectorPlugin` остаётся. Манифест TOML: bundles и `[[plugins.load]]` с
    tier. В DSL есть load (TOML-манифест) и `extensions { use … }` в модуле: `use` сужает блоки
    расширений модуля до названных плагинов, а без `use` доступны блоки всех загруженных плагинов.
    Parser
    не получает plugin-specific tokenizer: плагин — это schema + semantics + handlers.
    Discoverability — снимок capabilities по `GET /diagnostics/capabilities`; lint и `/dev/spec`
    используют тот же snapshot. Tier (`core` / `extended` / `product`) — политика lint/CI, bundle —
    какие плагины грузятся на инстансе. Платформа гарантирует уникальность владения, экспорт схемы,
    `dashspec lint`, baseline-тест снимка capabilities в CI и стабильный `DashSpec.Abstractions`;
    продуктовая команда предпочитает одну product-сборку, а «зоопарк» подключает осознанно через
    bundle и `extensions { use }`. SDK: `dotnet new dashspec-diagram` scaffolds вертикальный пакет
    kind + render + click.
  trade_off: >-
    Единый UX между произвольными DLL не обещается: product team может собрать «зоопарк» — платформа
    даёт контракт, lint и bundles, а ответственность за зоопарк лежит на собравшей его команде.

alternatives:
  - id: single-mega-plugin-interface
    option: Single mega-`IPlugin` with all methods.
    why: >-
      violates family separation; forces Host knowledge.
  - id: plugin-custom-grammar-or-csx
    option: Plugin custom grammar / CSX.
    why: >-
      mini-PL (`presentation/card-click/bounded-interactions`).
  - id: domain-hard-depends-on-extension
    option: Domain plugin hard-depends on extension.
    why: >-
      breaks optional product layer.
  - id: auto-load-all-dlls-in-folder
    option: Auto-load all DLLs in folder without manifest.
    why: >-
      undeclared surface, security.
  - id: filters-and-datasource-as-plugins
    option: Move filters/datasource to plugins.
    why: >-
      breaks SQL lint and Core compile.
  - id: arbitrary-sql-in-spec
    option: Arbitrary SQL / expressions in spec.
    why: >-
      query compile остаётся в Core; плагин декларирует только required bindings.

invariants:
  - id: plugin-kernel.unique-ownership
    rule: >-
      Один плагин на `KindId`, `BlockKeyword`, `HandlerId`; дубликат — падение на старте.
    enforcement: manual
  - id: plugin-kernel.load-by-manifest-only
    rule: >-
      DLL грузится только по манифесту (`[[plugins.load]]` + bundle); autoload всех DLL из папки
      запрещён.
    enforcement: manual
  - id: plugin-kernel.enable-per-module-by-use
    rule: >-
      Load и enable не смешиваются: модуль может назвать включённые плагины в
      `extensions { use … }`. Если в модуле назван хотя бы один плагин, блоки расширений в нём
      доступны только от названных плагинов; если не назван ни один — доступны блоки всех
      загруженных плагинов.
    enforcement: manual
  - id: plugin-kernel.plugin-is-schema-semantics-handlers
    rule: >-
      Parser не получает plugin-specific tokenizer; плагин — schema + semantics + handlers.
    enforcement: manual
  - id: plugin-kernel.query-compile-stays-in-core
    rule: >-
      Query compile остаётся в Core: плагин декларирует required bindings; произвольный SQL и
      выражения в spec запрещены.
    enforcement: manual
  - id: plugin-kernel.thin-core-by-decision-only
    rule: >-
      Document skeleton, `filter`, `bind`, `datasource`, базовый `QueryCompiler`, `set … from
      x|y|value`, `goto tab|page` и merge `presentation` / library presets остаются в Core; вынос —
      только через отдельное решение.
    enforcement: manual
  - id: plugin-kernel.domain-does-not-import-extension
    rule: >-
      Domain plugin не импортирует extension; без extension — degraded mode; extension без domain
      consumer грузится с lint warning и без runtime error.
    enforcement: manual
  - id: plugin-kernel.tier-is-policy-bundle-is-load-set
    rule: >-
      Tier (`core` / `extended` / `product`) — политика lint/CI; bundle — набор плагинов, грузящихся
      на инстансе.
    enforcement: manual
  - id: plugin-kernel.abstractions-stable-api
    rule: >-
      Плагины ориентируются на стабильный 1.x API `DashSpec.Abstractions`.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/document/authoring-layers
    kind: extends
  - target: data/connectors/as-plugins
    kind: complements
  - target: language/diagram/kinds-registry
    kind: extends
  - target: plugins/viz/render-plugins
    kind: complements
  - target: host/host/solid-ports-viz-registry
    kind: complements
  - target: presentation/card-click/bounded-interactions
    kind: complements
  - target: host/surface-blazor/as-plugins-bff
    kind: complements
  - target: language/extension-block/plugins
    kind: complements
  - target: presentation/render-stack/renderer-resolution
    kind: complements
  - target: plugins/composition/dsc-cli-composition-root
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/IDashSpecPlugin.cs
        member: IDashSpecPlugin
      role: subject
      invariants:
        - plugin-kernel.unique-ownership
        - plugin-kernel.abstractions-stable-api
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
        member: AddDiagramKind
      role: subject
      invariants:
        - plugin-kernel.unique-ownership
        - plugin-kernel.plugin-is-schema-semantics-handlers
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/DashSpecContributorRegistry.cs
        member: DashSpecContributorRegistry.RegisterPlugin
      role: subject
      invariants: [plugin-kernel.unique-ownership]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/Builtins/DiagramBuiltinPlugin.cs
        member: RegisterKind
      role: subject
      invariants:
        - plugin-kernel.plugin-is-schema-semantics-handlers
        - plugin-kernel.query-compile-stays-in-core
    - anchor:
        family: code
        file: src/DashSpec.Host/Plugins/DashSpecPluginLoader.cs
        member: DashSpecPluginLoader.LoadManifest
      role: enforces
      invariants: [plugin-kernel.load-by-manifest-only]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/DashSpecPluginComposition.cs
        member: LoadExternalPlugin
      role: enforces
      invariants: [plugin-kernel.load-by-manifest-only]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/DashSpecPluginManifest.cs
        member: DashSpecBundleDefinition
      role: enforces
      invariants: [plugin-kernel.tier-is-policy-bundle-is-load-set]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/DashSpecPluginsToml.cs
        member: ParseTier
      role: enforces
      invariants: [plugin-kernel.tier-is-policy-bundle-is-load-set]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/ModuleExtensionsParser.fs
        member: ModuleExtensionsParser
      role: enforces
      invariants: [plugin-kernel.enable-per-module-by-use]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
        member: restrictExtensionBlocksForModule
      role: enforces
      invariants: [plugin-kernel.enable-per-module-by-use]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardClickParser.fs
        member: CardClickParser.parseSetEffect
      role: enforces
      invariants: [plugin-kernel.thin-core-by-decision-only]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardClickParser.fs
        member: CardClickParser.parseGotoEffect
      role: enforces
      invariants: [plugin-kernel.thin-core-by-decision-only]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/DashSpecPluginCapabilities.cs
        member: DashSpecPluginCapabilities
      role: subject
      invariants: [plugin-kernel.unique-ownership]
---

## Три слоя runtime

Сейчас: снимок capabilities отдаёт `GET /diagnostics/capabilities` (плагин `dashspec_diagnostics`,
`src/DashSpec.Host/Plugins/Builtins/DiagnosticsBuiltinPlugin.cs`); маршрута `/dev/capabilities`
в коде нет.

```text
                     ┌─────────────────────────────┐
    Browser / MCP ──►│  DashSpec Host (microkernel) │
                     │  · plugin loader + bundles   │
                     │  · FilterState / session     │
                     │  · GET /dev/capabilities     │
                     │  · dispatch (render/click)   │
                     └──────────────┬──────────────┘
                                    │ loads
          ┌─────────────────────────┼─────────────────────────┐
          ▼                         ▼                         ▼
    Spine (in-proc ok)        Domain (built-in)         Extension (product DLL)
    diagram-spine             diagram-chart              card-export
    interaction-spine         diagram-matrix             card-export
    viz-spine                 on-click-default           sparkline-kind
    connector (existing)
```

| Слой | Ответственность | Меняет Host при добавлении? |
|------|-----------------|------------------------------|
| **Microkernel** | orchestration, registries merge, capabilities, thin Blazor shell | нет (после v1 infra) |
| **Spine** | generic contracts, shared parsers helpers, default dispatch | нет |
| **Domain** | reference kinds/blocks (line, heatmap, table, default `on click`) | нет — register at startup |
| **Extension** | новые kinds/blocks/handlers для продукта | нет — DLL + manifest |

## Семейства плагинов (не один `IPlugin`)

Семейство = **общий spine + hook-контракты + опциональные extension DLL**.

### Connector family (existing)

Без изменений (`data/connectors/as-plugins`): `IConnectorPlugin`, `IDataSourceConnector`,
`[[plugins.load]]`.

### Diagram family

| Plugin id (example) | Role |
|---------------------|------|
| `diagram-spine` | `DataFamily` taxonomy, generic `diagram { }` parse dispatch, query-shape baseline |
| `diagram-chart` | kinds `line`, `bar`; `ChartPayload` builder; default `render=chartjs` |
| `diagram-matrix` | kind `heatmap`; `MatrixPayload` builder; default `render=css-grid` |
| `diagram-table` | kind `table` |
| `diagram-scalar` | kind `number` |
| `diagram-sparkline` (extension) | kind `sparkline`; reuses `DataFamily.Chart`; custom payload + renderer |

Hook (Abstractions) — форма, записанная решением:

```csharp
public interface IDiagramKindContributor
{
    string KindId { get; }
    DiagramDataFamily Family { get; }
    IReadOnlyList<PropertySpec> Schema { get; }
    void Validate(DiagramDefinition diagram, DiagramValidationContext ctx);
    object BuildPayload(IReadOnlyList<IDataRow> rows, DiagramDefinition diagram, DiagramBuildContext ctx);
    string? DefaultRenderPluginId { get; }
}
```

Сейчас: hook — не интерфейс, а дескриптор реестра:
`registry.AddDiagramKind(new DiagramKindContributorDescriptor(pluginId, kindId, family,
supportsTopLimit, bindings))`. Все эталонные виды объявляет один встроенный плагин `diagram_builtin`
(`src/DashSpec.Composition/Plugins/Builtins/DiagramBuiltinPlugin.cs`): `line`, `area`, `bar`,
`pie`, `donut`, `doughnut`, `scatter`, `histogram`, `table`, `number`, `heatmap`, `gantt`.
Плагинов `diagram-spine`, `diagram-chart`, `diagram-matrix`, `diagram-table`, `diagram-scalar`,
`diagram-sparkline` и вида `sparkline` в коде нет — виды без рендерера удалены
(`presentation/render-stack/renderer-resolution`).

Core `DiagramKindRegistry` → **merged registry**: built-in contributors + loaded plugins. Unknown
`diagram foo` → lint error + hint from capabilities.

**Query compile** остаётся в Core (`language/diagram/kinds-registry`): `bind` + filters → `SELECT`
columns from bindings. Plugin декларирует required bindings; **не** произвольный SQL в spec.

Tier **D+** (custom query shape, pivot, multi-query) — отдельный `IQueryShapeContributor` + решение
платформы; не default extension path. В коде `IQueryShapeContributor` нет — не внедрено.

### Viz family

| Plugin id | Role |
|-----------|------|
| `viz-spine` | `IVizPlugin` / `IVizRenderer` registry, resolve `render` from preset |
| `viz-chartjs`, `viz-css-grid`, … | render backends (`plugins/viz/render-plugins`) |

Domain diagram plugin may **bundle** viz renderer in same assembly or declare
`DefaultRenderPluginId`.

Host `CardVisualization` → dispatch by `RenderPluginId` through registry (**не** hardcoded switch
после migration).

Сейчас: рендерер — `IVizPlugin`, который объявляет семейства данных, которые рисует (`Families`);
`VizPluginRegistry.Resolve(family)` (`src/DashSpec.Composition/Plugins/VizPluginRegistry.cs`) даёт
одного рендерера на семейство. Хост слота карточки — `CardVizHost` (плагин `viz_host`); рендереры —
`viz_radzen` (`plugins/viz/DashSpec.Plugin.Viz.Radzen`), `viz_echarts`
(`plugins/viz/DashSpec.Plugin.Viz.ECharts`), `input_form`, `input_preview`
(`plugins/DashSpec.Plugin.Input`). Chart.js и css-grid удалены, `render` в спеке — ошибка разбора
(`presentation/render-stack/renderer-resolution`); типов `IVizRenderer` и `CardVisualization` в
коде нет.

### Interaction family

| Plugin id | Role |
|-----------|------|
| `interaction-spine` | click context types, `set`/`goto` core effects (Core parse), handler dispatch |
| `on_click_default` | built-in selection strip + `drill_down` (`show` / `invoke selection_list`) |
| `card_export` (extended) | `buttons` block + actions like `csv_export` |

Hooks:

```csharp
public interface IInteractionContributor
{
    string HandlerId { get; }
    bool TryHandle(ClickContext ctx, CardDefinition card, InteractionDispatch dispatch);
}

public interface ICardChromeContributor
{
    int Order { get; }
    RenderFragment Render(CardChromeContext ctx);  // buttons strip, badges, …
}
```

Сейчас: hook — дескриптор реестра. Обработчик клика —
`registry.AddInteractionHandler(new InteractionHandlerDescriptor(pluginId, handlerId, description))`;
встроенный `on_click_default` так объявляет `selection_list` и `drill_down`
(`src/DashSpec.Composition/Plugins/Builtins/OnClickDefaultPlugin.cs`). Chrome карточки —
`registry.AddCardChrome(new CardChromeContributorDescriptor(…))` и
`registry.RegisterCardChromeComponent(pluginId, componentType)`; действие —
`registry.AddActionHandler(new ActionHandlerDescriptor(…))`: плагин `card_export` объявляет блок
`buttons` и действия `csv_export`, `xlsx_export` (`plugins/DashSpec.Plugin.Export`).

Core keeps **`set` / `goto`** (`presentation/card-click/bounded-interactions`) — report wiring,
lint without plugins.

Presentation (`show`, `invoke`, custom panels) → interaction contributors
(`language/extension-block/plugins`).

### Extension-block family

Card/module-level keywords (`buttons`, `export`, …) — детали в
`language/extension-block/plugins`: `AddExtensionBlock` (дескриптор `ExtensionBlockContributorDescriptor`;
в записи решения — `IExtensionBlockPlugin`), generic property parse, `extensions { use }`.

Extension-block plugin may register **одновременно** `AddExtensionBlock` + `AddActionHandler` +
`AddCardChrome` (в записи решения — `IExtensionBlockPlugin` + `IActionHandler` +
`ICardChromeContributor`); так делает встроенный `card_views`
(`src/DashSpec.Composition/Plugins/Builtins/CardViewsBuiltinPlugin.cs`).

## Пример bundle

Capability ids, без product prefix:

```text
diagram-matrix
on_click_default
card_export
```

## Manifest (TOML)

Форма на сейчас — секция `[plugins]` файла `dash-spec.toml` (читает `DashSpecPluginsToml.ReadString`,
`src/DashSpec.Composition/Plugins/DashSpecPluginsToml.cs`; пример —
`samples/demo/demo.local.toml.example`):

```toml
[plugins]
active_bundle = "demo"
default_provider_id = "sqlserver"

[[plugins.bundles]]
name = "demo"
plugins = ["acme-interactions", "acme-export"]

[[plugins.load]]
id = "acme-export"
assembly = "acme.Product.DashSpec.dll"
tier = "product"

[[plugins.load]]
id = "sqlserver"
assembly = "DashSpec.Connector.SqlServer.dll"
tier = "core"
is_provider = true
```

Сейчас: каталоги ищутся рядом с приложением (`AppContext.BaseDirectory/plugins` и
`/connectors`, с запасным вариантом в корне содержимого — `DashSpecPluginLoader.ResolvePluginsDirectory`,
`ConnectorPluginLoader`); каталога `extensions/` и переменной `DASHSPEC_PLUGIN_BUNDLE` в коде нет.

## DSL: load vs use

| Phase | Where | Meaning |
|-------|-------|---------|
| **Load** | TOML `[[plugins.load]]` + bundle | DLL on disk |
| **Enable** | `extensions { use … }` in module | opt-in for this report |

**Изменено по коду (отдельного решения нет).** Было: загруженный плагин включается в модуле явно —
`extensions { use … }`, load и enable не смешиваются. Стало: `use` — фильтр, а не переключатель.
`ModuleExtensionsParser.parse` (`src/DashSpec.Modeling.Parse/Card/ModuleExtensionsParser.fs`) читает
`use <id>`, `import <id>` и `extension <id> [import] from "<путь>"`;
`DocumentProjector.restrictExtensionBlocksForModule`
(`src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs`) сужает `ExtensionBlockKeywords`
модуля до плагинов, названных в `use`, только если назван хотя бы один; без `use` остаются
доступны блоки всех загруженных плагинов. Записи `import … from` разбираются, но сборку по пути не
грузят — DLL грузятся только по манифесту.

Примеры ниже — в синтаксисе на момент решения; действующая форма — см.
`language/syntax/single-unit-file-type`.

```text
@tab stakeholder {
  runtime { manifest = "demo-runtime.toml" }
  extensions {
    use acme-interactions
    use acme-export
  }
  report {
    card peak {
      diagram heatmap { … }
      on click { invoke selection-list; set user_name from y; goto page detail }
      buttons {
        button csv { label = "Export"; on click run csv-export }
      }
    }
  }
}
```

Dev-only path import (`language/extension-block/plugins`):

```text
extensions {
  import acme-export from "plugins/acme.Product.DashSpec.dll"
  use acme-export
}
```

## Parse pipeline (block dispatcher + registries)

```text
1. Resolve bundle → load DLLs → RegisterContributors → merged registries
2. Prepass module: extensions { import | use }
3. ParseBlockBody(keyword):
     core keyword     → Core handler
     extension block  → ExtensionBlockParser (schema from plugin)
     diagram <kind>   → DiagramKindRegistry (core + contributors)
4. Validate: Core + per-plugin Validate
5. Compose IR (ExtensionBlockNode, DiagramDefinition, …)
6. Runtime: Host dispatches render/click/chrome via contributor registries
```

Parser **не** получает plugin-specific tokenizer. Plugin = **schema + semantics + handlers**.

## Capabilities (discoverability)

Сейчас: `GET /diagnostics/capabilities` — снимок `DashSpecPluginCapabilities`
(`src/DashSpec.Abstractions/Plugins/DashSpecPluginCapabilities.cs`; свойства — `Bundle`, `Plugins`,
`DiagramKinds`, `ExtensionBlocks`, `InteractionHandlers`, `ActionHandlers`, `VizRenderers`,
`PhraseScopes`, `PhraseTemplates`, `FilterWidgets`, `CardChromeBlocks`, `Commands`). Отдаёт плагин
`dashspec_diagnostics`, он включается bundle'ем. В записи решения: dev-only (like `/dev/spec`) —
`GET /dev/capabilities`; пример ниже — формы на момент решения.

```json
{
  "bundle": "demo",
  "plugins": [
    { "id": "diagram-matrix", "tier": "core", "kinds": ["heatmap"], "families": ["matrix"] },
    { "id": "acme-export", "tier": "product", "blocks": ["buttons"], "actions": ["csv-export"] }
  ],
  "diagramKinds": ["line", "bar", "heatmap", "table", "number"],
  "extensionBlocks": ["buttons"],
  "interactionHandlers": ["selection-list", "csv-export"],
  "vizRenderers": ["chartjs", "css-grid", "table-html", "scalar-html"]
}
```

Lint и `/dev/spec` используют тот же snapshot. Не внедрено: команды `dashspec lint` в коде нет,
страница `/dev/spec` читает `/dev/resolve` и снимок не использует, теста на снимок нет.

## Bundles and tiers

| Tier | Meaning | Examples |
|------|---------|----------|
| **core** | shipped with Host; required for reference samples | diagram-*, on-click-default, sqlserver |
| **extended** | optional platform plugins | postgres connector, sparkline |
| **product** | customer/product DLL | acme-* |

**Bundle** = which plugins load on instance. **Tier** = lint/CI policy (product plugins: approved
id list in CI).

Сейчас: tier `core` — `language_ds`, `scope_builtin`, `diagram_builtin`, `on_click_default`,
`card_views`, `viewer_presentation`, `viewer_slot_position`, `filter_widgets_builtin`, `viz_host`,
`viz_echarts`, `viz_radzen`, `input`; tier `extended` — `command_bar`, `card_export`, `card_views`
(плагин `DashSpec.Plugin.ViewSwitch`), `graph_render`, `studio`, `dashspec_diagnostics`; tier
`product` — `dashspec_admin`, `dashspec_git`, `dashspec_links`. Встроенные плагины, а также
`command_bar`, `studio` и `graph_render` входят в активный набор всегда, bundle добавляет к ним
остальные (`DashSpecPluginComposition.ResolveBundlePluginIds`). Политика lint/CI по tier и список
одобренных id не внедрены.

## Vertical diagram package (SDK)

`dotnet new dashspec-diagram` scaffolds:

- `IDiagramKindContributor`
- optional `IVizRenderer`
- optional `IInteractionContributor`
- test `.dashdiagram` + payload golden test

One assembly may export **full vertical slice** (kind + render + click) for product teams.

Не внедрено: шаблона `dotnet new dashspec-diagram` нет. Есть один шаблон —
`templates/dashspec-extension` (`dotnet new dashspec-extension`): плагин хост-расширения
`IDashSpecPlugin`, который регистрирует блок расширения через `AddExtensionBlock`; вида диаграммы,
рендерера и клика шаблон не содержит.

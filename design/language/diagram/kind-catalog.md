---
type: ADR
schema_version: 2
title: "Diagram kind — вертикальная плагинная способность и каталог-композиция (SSOT)"
description: >-
  Вид диаграммы — вертикальная плагинная способность: один плагин объявляет полный срез вида,
  а единый источник факта о виде — типизированный каталог-композиция `DiagramKindCatalog` в
  Modeling.Core, собранный из плагинных дескрипторов маппером в Execution.
status: accepted
implementation: >-
  Принято, но не внедрено: типов `DiagramKindCatalog`, `DiagramKindDefinition`, `DiagramKindId`
  (как номинального типа), `DiagramFamily`, `DiagramArchetype`, `BindingRole` и метода
  `RegisterDiagramKind` в коде нет. Вид регистрируется через
  `IDashSpecContributorRegistry.AddDiagramKind(DiagramKindContributorDescriptor(PluginId, KindId,
  DataFamily, SupportsTopLimit, BindingProperties))` во встроенном плагине `DiagramBuiltinPlugin` и
  в плагине input; `DashSpecParseOptionsProvider.CreateOptions` передаёт такие виды в
  `DiagramKindRegistry.registerPluginKind`, а встроенные виды остаются записями F#-реестра.
  Семейство — строковый id из `DataFamilyRegistry` (`DataFamilyIds`: chart, table, scalar, matrix,
  gantt); дубля `DiagramDataFamily` в C#-модели нет. `PropertyValueType` остаётся в
  `PropertySchemas` (Modeling.Parse, не Modeling.Core — вопрос 1 решён, но не исполнен); поля
  `DiagramKinds` у опций парсера нет. `DiagramBindings.SelectColumnRoles` / `IsCategoryChart` /
  `IsRadialChart` (string-switch по имени вида) и кодовый стандартный набор
  (`ViewerPluginBootstrap.RegisterBuiltInPlugins`, `DashSpecPluginComposition.ResolveBundlePluginIds`)
  существуют, то есть не снесены; embedded-конфига бандла в дереве нет. Метода `RegisterVizRenderer`
  в коде нет — рендерер регистрируется `AddVizRenderer(VizRendererDescriptor)`, а рендерер для
  семейства выбирает `VizPluginRegistry.Resolve` по семействам, объявленным `IVizPlugin`; хардкода
  `DefaultPluginIds` нет. Тестов на каталог нет.
language: ru-RU
tags: [dashspec, adr, diagram]

dod:
  domain: language
  object: diagram
  decision: kind-catalog

boundaries:
  why: >-
    Факт об одном виде диаграммы размазан по четырём-пяти местам (таблица ниже), при этом вид
    открыт: его регистрирует плагин, а «built-in» — не отдельный тир, а стандартный набор
    плагинов, активируемый bundle-конфигом `[plugins]` в TOML. Замкнутый тип вида невозможен;
    закрыты только оси (family/archetype); вертикаль вида разорвана: kind+family+topLimit+роли →
    `diagram_builtin`, рендерер → отдельные `viz_*` (по family), роли/классификация → хардкод
    `DiagramBindings`. В коде уже есть три идиомы композиции: registry-of-definitions
    (`FlowGraphKindRegistry`, `ImportKindRegistry`), номинальный каталог (`TypeCatalog` =
    `{ Definitions: dict }` + `ofDefinitions` + `validate`) и contributor aggregator
    (`DashSpecContributorRegistry`); `TypeCatalog` — ближайший образец под «каталог =
    композиция».
  when: >-
    Применяется к данным о виде диаграммы на всём пути (parse → IR → execute → render) и к тому,
    как плагин объявляет вид. Слот сетки/лейаута (`CardDiagramSlot`) не трогается — это другое
    понятие (`presentation/layout/unified-slot-plane`, `presentation/card-interior/multi-slot`).
  where:
    include:
      - src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
      - src/DashSpec.Composition/Plugins/DashSpecContributorRegistry.cs
      - src/DashSpec.Composition/Plugins/ViewerPluginBootstrap.cs
      - src/DashSpec.Composition/Plugins/DashSpecPluginComposition.cs
      - src/DashSpec.Modeling.Parse/Diagram/DiagramKindRegistry.fs
      - src/DashSpec.Modeling.Parse/PropertySchemas.fs
      - src/DashSpec.Execution.Runtime/DiagramBindings.cs
      - src/DashSpec.Modeling.Core/TypeCatalog.fs
      - src/DashSpec.Modeling.Core/FlowGraphKind.fs
      - src/DashSpec.Composition/Plugins/Builtins/DiagramBuiltinPlugin.cs
      - src/DashSpec.Composition/Plugins/DashSpecParseOptionsProvider.cs
      - src/DashSpec.Composition/Plugins/VizPluginRegistry.cs
      - src/DashSpec.Modeling.Parse/Diagram/DataFamilyRegistry.fs
    exclude: []

decision:
  what: >-
    Вид диаграммы — вертикальная плагинная способность: один плагин объявляет полный срез вида
    (id, family, archetype, topLimit, роли, схема свойств, рендерер). Тира «built-in» нет:
    стандартный набор — просто `[plugins]` в TOML (embedded-ресурс, bundle-driven: старт без
    внешнего файла, кодовых хардкодов нет). Слои (вариант B): Abstractions — плагинный контракт
    (`DiagramKindContributorDescriptor` + `RegisterDiagramKind`, loose-строки на границе);
    Modeling.Core — типизированный `DiagramKindCatalog` / `DiagramKindDefinition` +
    `DiagramKindId` (SSOT данных, F#); Execution — маппер «плагинный дескриптор →
    Modeling-каталог» и раздача в parse и потребителей. Плагины знают только Abstractions;
    Modeling остаётся базой без ссылок вверх; Execution → Modeling; маппинг и валидация
    family/archetype — в Execution. Форма каталога — как `TypeCatalog`: словарь номинальных
    определений + `ofDefinitions` (дубликат id → ошибка) + `validate`. `AddVizRenderer`
    остаётся для рендереров; вид ссылается на рендерер по id (`RendererId`), потому что
    рендерер общий. Инъекция — поле `DashSpecParseOptions.DiagramKinds` (отдельный порт не
    нужен). После миграции потребители читают каталог: `DiagramBindings` — роли и архетип из
    `DiagramKindDefinition` (switch удаляется); `VizPluginRegistry` — `RendererId`, иначе
    family-фолбэк; `SpecLibrary` / валидация — по эффективному каталогу; IR
    `DiagramDefinition.Kind` — номинальный `DiagramKindId`, не `string`. `PropertyValueType`
    переезжает в Modeling.Core; классификатор и форматтер — kind-agnostic (kind-распознавание
    только в парсере по каталогу); `PropertySchema.ValueType` в плагинном дескрипторе — строка
    на границе, валидация в Execution. Миграция — фазами P1–P5 в строгом порядке: каталог-данные,
    контракт, parse, execution, затем IR и bundle.
  trade_off: >-
    `Schema` / `PropertyValueType` переезжают в данные Modeling.Core, а классификатор в парсере
    должен стать каталог-зависимым (или kind-agnostic). Риск — несинхронный маппинг
    family/archetype (закрытые оси); лечится валидацией `validate` при сборке каталога.

alternatives: []

invariants:
  - id: diagram-kind.vertical-plugin-slice
    rule: >-
      Один плагин объявляет полный срез вида (`RegisterDiagramKind` с id / family / archetype /
      topLimit / roles / schema / renderer); Modeling и Execution при этом не меняются.
    enforcement: manual
  - id: diagram-kind.no-builtin-tier
    rule: >-
      Тира «built-in» нет: стандартный набор видов — `[plugins]` в TOML (embedded-ресурс,
      bundle-driven), без кодовых хардкодов.
    enforcement: manual
  - id: diagram-kind.catalog-single-source
    rule: >-
      SSOT данных о виде — `DiagramKindCatalog` в Modeling.Core; дубликат id при сборке — ошибка;
      family/archetype валидируются при сборке каталога.
    enforcement: manual
  - id: diagram-kind.closed-axes-only
    rule: >-
      Закрыты только оси (family/archetype); множество видов открыто — id вида номинальный
      (`DiagramKindId`), не замкнутый тип.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/diagram/kinds-registry
    kind: complements
  - target: presentation/layout/unified-slot-plane
    kind: complements
  - target: presentation/card-interior/multi-slot
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
        member: AddDiagramKind
      role: subject
      invariants: [diagram-kind.vertical-plugin-slice]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
        member: DiagramKindContributorDescriptor
      role: subject
      invariants: [diagram-kind.vertical-plugin-slice]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/DashSpecContributorRegistry.cs
        member: AddDiagramKind
      role: subject
      invariants: [diagram-kind.vertical-plugin-slice]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/TypeCatalog.fs
        member: TypeCatalog
      role: subject
      invariants: [diagram-kind.catalog-single-source]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Diagram/DiagramKindRegistry.fs
        member: DiagramKindRegistry
      role: subject
      invariants: [diagram-kind.catalog-single-source]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/PropertySchemas.fs
        member: PropertyValueType
      role: subject
      invariants: [diagram-kind.catalog-single-source]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DiagramBindings.cs
        member: SelectColumnRoles
      role: subject
      invariants: [diagram-kind.catalog-single-source]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/ViewerPluginBootstrap.cs
        member: RegisterBuiltInPlugins
      role: subject
      invariants: [diagram-kind.no-builtin-tier]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/DashSpecPluginComposition.cs
        member: ResolveBundlePluginIds
      role: subject
      invariants: [diagram-kind.no-builtin-tier]
---

**Не внедрено:** типизированный каталог видов (`DiagramKindCatalog`, `DiagramKindDefinition`, `DiagramFamily`, `DiagramArchetype`) в коде не построен. Действует реестр `language/diagram/kinds-registry`; `RegisterVizRenderer` в коде нет, рендереры регистрирует `AddVizRenderer`.

## Где какой факт живёт (на момент решения)

| Факт | Где живёт |
|------|-----------|
| kind id / keyword | F# `DiagramKindRegistry` (Parse), `DiagramKindContributorDescriptor.KindId` (Viewer), строки в RHS/IR |
| family | F# `DiagramDataFamily` (Parse), C# `DiagramDataFamily` (Core.Model), `DataFamily`-строка в дескрипторе, `IVizPlugin.DataFamily`-строка |
| topLimit | F# `DiagramKindSpec`, дескриптор, Core-фасад |
| роли/bindings | F# `PropertySchemas.chartDiagram` …, `BindingProperties` дескриптора, string-switch `DiagramBindings.SelectColumnRoles` |
| схема свойств | F# `PropertySchemas` |
| рендерер | `VizPluginRegistry.DefaultPluginIds` (family→viz, хардкод) + `render`-свойство |

Сейчас: kind id — F# `DiagramKindRegistry` и `DiagramKindContributorDescriptor.KindId`
(Abstractions); family — строковый id семейства из `DataFamilyRegistry` (`DataFamilyIds`: `chart`,
`table`, `scalar`, `matrix`, `gantt`), дубля `DiagramDataFamily` в C#-модели уже нет; роли —
`RequiredRoles` записи вида и `BindingProperties` дескриптора; схема свойств — F# `PropertySchemas`;
рендерер — `VizPluginRegistry.Resolve(family)` по семействам, которые объявляет `IVizPlugin`
(хардкода `DefaultPluginIds` нет).

## Слои (вариант B)

```text
Abstractions   — плагинный контракт: DiagramKindContributorDescriptor + RegisterDiagramKind (loose, string на границе)
Modeling.Core  — типизированный DiagramKindCatalog/Definition + DiagramKindId (SSOT данных; F#)
Execution      — маппер плагинный дескриптор → Modeling-каталог; раздача в parse и потребителей
```

## Форма каталога (Modeling.Core, F#)

```fsharp
type DiagramKindId = DiagramKindId of string                 // номинальный id, открытое множество
type DiagramFamily = Chart | Table | Scalar | Matrix | Gantt // закрытая ось
type DiagramArchetype = Category | Radial | Series | Matrix | Scalar | Table | Gantt
type BindingRole = { Role: string; Keys: string list; Required: bool }
type PropertySchema = { Name: string; ValueType: PropertyValueType }   // PropertyValueType переезжает в Core

type DiagramKindDefinition =
    { Id: DiagramKindId
      Family: DiagramFamily
      Archetype: DiagramArchetype
      SupportsTopLimit: bool
      Roles: BindingRole list
      Schema: PropertySchema list
      RendererId: string option }

type DiagramKindCatalog = { Definitions: IReadOnlyDictionary<DiagramKindId, DiagramKindDefinition> }

module DiagramKindCatalog =
    val ofDefinitions : seq<DiagramKindDefinition> -> DiagramKindCatalog   // дедуп id → ошибка
    val tryGet : DiagramKindCatalog -> DiagramKindId -> DiagramKindDefinition option
    val validate : DiagramKindCatalog -> Result<unit, string list>
```

Композиция — как `TypeCatalog`: словарь номинальных определений + `ofDefinitions` (дубликат →
ошибка) + `validate`.

## Плагинный контракт (Abstractions)

```csharp
public sealed record BindingRoleDescriptor(string Role, IReadOnlyList<string> Keys, bool Required = false);
public sealed record PropertySchemaDescriptor(string Name, string ValueType);

public sealed record DiagramKindContributorDescriptor(
    string PluginId,
    string KindId,
    string DataFamily,        // loose на границе; Execution валидирует → DiagramFamily
    string Archetype,
    bool SupportsTopLimit,
    IReadOnlyList<BindingRoleDescriptor> Roles,
    IReadOnlyList<PropertySchemaDescriptor> Schema,
    string? RendererId);

// на IDashSpecContributorRegistry:
void RegisterDiagramKind(DiagramKindContributorDescriptor descriptor);   // один RegisterX на вид (вертикаль)
```

## Сборка и инъекция (Execution)

```text
TOML [plugins] active_bundle → plugins.register → DiagramKindContributorDescriptor[]
   → Execution mapper (validate family/archetype) → DiagramKindCatalog
       ├─► DashSpecParseOptions.DiagramKinds  → parse (id/schema/roles/family)
       └─► Execution consumers (bindings/render/validate)
```

## Что сносится

- F# `DiagramKindRegistry` built-in specs; diagram-часть `PropertySchemas`.
- `DiagramBindings.SelectColumnRoles` / `IsCategoryChart` / `IsRadialChart` (string-switch).
- дубль `DiagramDataFamily` (F# Parse + C# Model) — один тип.
- `VizPluginRegistry.DefaultPluginIds` хардкод (family→viz).
- хардкоды стандартного набора: `ViewerPluginBootstrap.RegisterBuiltInPlugins` (код) +
  `DashSpecPluginLoader.ResolveBundlePluginIds` (ids) → только bundle-конфиг. Сейчас:
  `ResolveBundlePluginIds` живёт в `DashSpecPluginComposition`
  (`src/DashSpec.Composition/Plugins/DashSpecPluginComposition.cs`).
- upstream-слайс Core-DU из незакоммиченной работы (замкнутый `DiagramKind` в Modeling.Core) —
  несовместим с открытым множеством; снесён в Этапе 0 (2026-10-09).

## Терминология

- **slot** — слот сетки/лейаута (`CardDiagramSlot`). Не трогаем.
- **role** — binding-роль (`x`/`y`/`value`/`series`/…). Не путать со slot.

## Закрытые вопросы (решение оператора, 2026-10-09)

| # | Вопрос | Решение |
|---|--------|---------|
| 1 | `PropertyValueType` (Scalar/String/DateRange/QualifiedName/CommaList/RestOfLine/ColumnBinding) в `Modeling.Core` | **Да** — переезжает в Core (schema живёт в каталоге) |
| 2 | Классификатор/форматтер | **Kind-agnostic** — kind-распознавание только в парсере по каталогу |
| 3 | Инъекция | **Поле `DashSpecParseOptions.DiagramKinds`** — отдельный порт не нужен |
| 4 | `PropertySchema.ValueType` в плагинном дескрипторе | **Строка (loose)** на границе; валидация в Execution (как `DataFamily`) |
| 5 | Always-active набор (`Scope`/`OnClick`/`viz*`/`filter*`/`CardViews`) | **Embedded TOML** — bundle-driven; default-бандл = embedded-ресурс: старт без внешнего файла, кодовых хардкодов нет |

Примечание по `DiagramArchetype`: оператор сомневается в необходимости оси («кажется не нужен»);
оставлена как есть («сделаем как есть, потом поправим ещё раз»). Кандидат на удаление при
следующем проходе правок. Удаление оси не задевает `Roles` — роли объявляются в
`DiagramKindDefinition` явно.

## Фазы миграции

| Phase | Deliverable | Proof |
|-------|-------------|-------|
| **P1** | `Modeling.Core`: `DiagramKindId`/`DiagramFamily`/`DiagramArchetype`/`BindingRole`/`PropertySchema`/`DiagramKindDefinition`/`DiagramKindCatalog` (+ `ofDefinitions`/`validate`) | Core unit tests: дедуп, validate |
| **P2** | `Abstractions`: расширенный `DiagramKindContributorDescriptor` + `RegisterDiagramKind`; Execution-маппер плагин→`DiagramKindCatalog` (+валидация family/archetype) | маппер-тесты |
| **P3** | Parse потребляет каталог: `DashSpecParseOptions.DiagramKinds`; schema/roles/family из каталога; лексер kind-agnostic; удаление F# `DiagramKindRegistry` + diagram `PropertySchemas` | L1 `Modeling.Parse.Tests` (в т.ч. plugin-kind блок парсится) |
| **P4** | Execution-потребители из каталога: `DiagramBindings` (роли/архетип), `VizPluginRegistry` (RendererId), `SpecLibrary` (эффективный каталог); удаление switch + дублей `DiagramDataFamily` | L2 `Execution.Compilation.Tests`, Core.Tests |
| **P5** | IR `Kind` → `DiagramKindId`; bundle-driven стандартный набор (снять хардкоды); откат upstream Core-DU; тесты | L3 `Platform.Session.Tests`, Architecture, Host.Tests |

Порядок строгий: сначала каталог-данные (P1) и контракт (P2), затем parse (P3), затем execution
(P4), затем IR/bundle (P5).

---
type: ADR
schema_version: 2
title: "dsc — CLI composition root; компилятор — библиотека за контрактом"
description: >-
  CLI `dsc` становится вторым composition root над общим ядром `DashSpec.Composition`: компилятор —
  не плагин, ядро владеет политикой и словарём, оба корня собирают одинаковый словарь.
status: accepted
implementation: >-
  Внедрено: `DashSpec.Viewer` удалён из решения (в git нет ни одного файла `src/DashSpec.Viewer/**`);
  `DashSpec.Composition` существует без `FrameworkReference` (гард
  `Composition_must_not_own_AspNetCore_dependency`); UI-биндинг и session-runtime живут в
  `src/DashSpec.Surface.Blazor/Composition` (`SurfaceCompositionServices`,
  `CardVizComponentRegistry`, `FilterWidgetComponentRegistry`, `VizCardToolbarRegistry`,
  `DashSpecActionDispatcher`). Ядро `DashSpecPluginComposition.Compose`
  (`src/DashSpec.Composition/Plugins/DashSpecPluginComposition.cs`) регистрирует builtins,
  разрешает bundle/tier, пропускает внешнюю сборку, если плагин с тем же id уже встроен,
  грузит внешние сборки (`LoadExternalPlugin`) и строит capabilities; его вызывают оба корня —
  `dsc` и веб-Host. `dsc` (`src/DashSpec.Cli`, AssemblyName `dsc`) принимает команды
  `validate <path> [--toml <dash-spec.toml>]`, `build types|bundle|views`, `generate types`,
  `doc`; `Program.cs` веб-Hosta на `validate` отвечает подсказкой-редиректом. Секция `[plugins]`
  файла `dash-spec.toml` читается для `dsc` в `DashSpecPluginsToml.Read`
  (`src/DashSpec.Composition/Plugins/DashSpecPluginsToml.cs`), для веб-Hosta — в
  `DashSpecPluginLoader.LoadManifest(DashSpecTomlRoot)`; оба дают один `DashSpecPluginManifest`.
  Класс `DashSpecPluginLoader` остался в `src/DashSpec.Host/Plugins/` как оркестрация веб-Hosta
  (типизированный TOML-корень, встроенный плагин диагностики, каталог plugins, UI-биндинг
  поверхности между builtins и внешними сборками). Не внедрено: конфиг-стек (типов
  `TomlConfigurationProvider`, `AddTomlFile`, `DashSpecPluginsPolicy`,
  `DashSpecBuiltinContributorRegistrar` в дереве нет); `dsc check <dir>`; подключение
  `DashSpec.Composition` в LanguageServer (проект ссылается только на Execution.Compilation,
  Execution.Runtime и два проекта Modeling); переход на `AIGuiders.PluginHost.*` (пакет не
  ссылается, target `StageConnectorPlugins` остался в `DashSpec.Host.csproj`). Теста на паритет
  словаря и на размещение UI-биндинга нет.
language: ru-RU
tags: [dashspec, adr, composition]

dod:
  domain: plugins
  object: composition
  decision: dsc-cli-composition-root

boundaries:
  why: >-
    Host доведён до микроядра-композитора (`plugins/plugin-kernel/families-and-microkernel-host`,
    `host/host/shell-composed-view`, `presentation/layout/host-shell-slot-plane`,
    `presentation/layout/assembled-slot-plane`): viz/filter/stack/surfaces — плагины, Host всё
    меньше владеет, всё больше собирает. Компилятор (`DashSpec.Execution.Compilation` за
    `DashSpec.Compiler.Contract`) — библиотека, живущая в трёх процессах: Host, LanguageServer,
    DocGen (+ тесты); кэш корпусов — статический, per-process (`DashSpecCompilerServicesHost`).
    CLI-поведение уже написано, но заперто в `Program.cs` Host (ветка `validate <файл>`) и поднимает
    только builtins («without external assemblies (CLI validate, Host startup)»); LanguageServer тоже
    не поднимает манифест-каталог. Итог: CLI-валидация и рантайм видят разный словарь — спека с
    extension-блоком внешнего плагина проверяется не тем языком, которым живёт хост. Первый кусок
    композиции уже вынесен из Host в проект `DashSpec.Viewer`, но это смесь трёх ролей: (а)
    композиция — реестры (`DashSpecContributorRegistry`, viz/filter-widget/toolbar),
    `ViewerPluginBootstrap`, builtins-регистратор, `DashSpecParseOptionsProvider`, `ViewerPluginHost`
    (порт `IViewerPluginHost` — в `DashSpec.Abstractions`); (б) UI-биндинг —
    `CardVizComponentRegistry` / `FilterWidgetComponentRegistry` регистрируют `IComponent`-типы
    (порт `ICardVizComponentResolver` — в `DashSpec.Viz`; отсюда `FrameworkReference: AspNetCore.App`
    в csproj); (в) session-runtime — `DashSpecActionDispatcher` с `IJSRuntime`, его единственный
    внешний потребитель — `Surface.Blazor/DashboardPageController`. Имя — артефакт эры «Web Host =
    viewer» (`host/surface-blazor/platform-surfaces-viewer-split`). Механизм плагин-хостинга уже
    стандартизован в отдельном репозитории организации (`guiders-plugin-host`:
    `AIGuiders.PluginHost.*` — manifest schema, collectible ALC, assembly resolver, layout-таргеты).
    dash-spec его пока не ссылает: `DashSpecPluginLoader` в Host — ручная реализация того же класса
    задач.
  when: >-
    Применяется к композиции корней приложения (web-Host и CLI `dsc`) и к границе между ядром языка
    и плагинами. Не входит: out-of-process компилятор-демон (пересмотреть по факту боли, не раньше);
    миграция механизма загрузки на `AIGuiders.PluginHost` — отдельным ADR после `dsc`.
  where:
    include:
      - src/DashSpec.Composition/**
      - src/DashSpec.Cli/**
      - src/DashSpec.Surface.Blazor/Composition/**
      - tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
    exclude:
      - src/DashSpec.Composition/bin/**
      - src/DashSpec.Composition/obj/**
      - src/DashSpec.Cli/bin/**
      - src/DashSpec.Cli/obj/**

decision:
  what: >-
    Четыре пункта. (1) `dsc` — тонкий exe, второй composition root. Не плагин. Компилятор — ядро
    языка, не точка расширения: плагинный ABI (`DashSpec.Abstractions.Plugins`) лежит ниже
    `Compiler.Contract`, а плагины — это словарь (parse options: `ExtensionBlockKeywords`,
    `KnownClickSources`, `KnownActionHandlers`…), который ест компилятор. Направление зависимостей:
    плагины → registry → parse options → компилятор. Плагонизировать надо то, у чего есть
    вариативность; реализация языка одна, и Host с LanguageServer хотят именно её. (2)
    `DashSpec.Viewer` расщепляется по ролям; композиция получает чистый дом — `DashSpec.Composition`.
    В ядро идут реестры семейств, `ViewerPluginBootstrap`, builtins, `DashSpecParseOptionsProvider`,
    plugin-host — без `AspNetCore`-зависимости. UI-биндинг (`IComponent`-реестры) и session-runtime
    (`DashSpecActionDispatcher`) уходят в `DashSpec.Surface.Blazor` — там их потребители; проект
    `DashSpec.Viewer` ликвидируется. В `DashSpec.Composition` же переезжают из `DashSpec.Host/Plugins`
    `DashSpecPluginLoader` и TOML-манифест (`dash-spec.toml`): ядро владеет политикой и доменом
    (bundles/tiers/providers, словарь, builtin-dedup). Механизм (manifest schema, ALC-политика,
    layout пакета) уже вынесен в `AIGuiders.PluginHost.*` — целевое состояние: `DashSpec.Composition`
    сидит на нём вместо собственного лоадера; миграция — отдельным ADR после `dsc`. Ядро — шов,
    который переживёт эту смену незаметно для корней: Host и `dsc` — равные корни над
    `DashSpec.Composition`; Host перестаёт владеть механизмом. (3) Паритет словаря — обязательное
    свойство корней: `dsc` собирает тот же манифест и тот же каталог плагинов, что и web-Host.
    Ветка `validate` переезжает из `Program.cs` Host в `dsc` (в Host — подсказка-редирект на один
    релиз). (4) Out of scope — out-of-process компилятор-демон: боль (изоляция крашей/памяти) не
    зафиксирована, а граница требует сериализации F# IR (против
    `quality/architecture-tests/surfaces-read-ir-must-not-parse`) и добавляет латентность в
    редакторские сценарии.
  trade_off: >-
    Инвариант ядра — владение, не замыкание: гард проверяет, что `DashSpec.Composition` не владеет
    UI-зависимостью, но транзитивное замыкание касается AspNetCore by design — builtin-viz-плагины
    суть Razor-библиотеки, а render-контексты `DashSpec.Viz` / `DashSpec.Filters` Blazor-образны по
    своей природе; разрыв этой связи — редизайн слоя рендера, вне рамок этого решения.

alternatives:
  - id: compiler-as-plugin
    option: Компилятор как плагин.
    why: >-
      Движок становится peer'ом собственных точек расширения (его пришлось бы грузить после всего
      словаря); выгоды нет, вариативности нет.
  - id: out-of-proc-daemon-now
    option: Out-of-proc демон сейчас.
    why: >-
      Граница ради границы — боль не зафиксирована, а цена (сериализация F# IR, латентность) очевидна.
  - id: keep-validate-in-host
    option: Оставить `validate` в Host.
    why: >-
      CI-проверка тянет web-хост бинарник, а словарь расходится с рантаймом (расхождение
      зафиксировано док-комментарием `RegisterBuiltins`).
  - id: rename-viewer-to-composition
    option: Rename всего `DashSpec.Viewer` → `DashSpec.Composition`.
    why: >-
      Проект не только композиция: `IComponent`-реестры (UI-биндинг) и `IJSRuntime`-диспетчер
      (session-runtime) не композиционные; переименование закрепило бы смесь под честным именем.
  - id: new-project-beside-existing-core
    option: Новый проект рядом с уже существующим ядром.
    why: >-
      Ядро есть внутри Viewer; плодить дубль — хуже, чем расщепить существующий.
  - id: name-core-dash-spec-plugin-host
    option: Имя `DashSpec.PluginHost` для ядра.
    why: >-
      В смежных репозиториях организации `AIGuiders.PluginHost.*` означает механизм
      (ALC/manifest/layout); наша сущность — политика и домен. Тень-совпадение имён разной
      семантики — ложь похуже «Viewer».
  - id: keep-viewer-name-for-core
    option: Оставить имя `Viewer` ядру композиции.
    why: >-
      Имя врёт: ни одного визуального компонента там нет. Появление второго composition root (dsc),
      которому «Viewer» не нужен вовсе, делает эту ложь слышимой.

invariants:
  - id: composition.compiler-is-library-not-plugin
    rule: >-
      Компилятор — библиотека за `DashSpec.Compiler.Contract`, не плагин и не точка расширения;
      плагины — словарь (parse options), который ест компилятор.
    enforcement: manual
  - id: composition.core-owns-no-ui-dependency
    rule: >-
      Ядро композиции не владеет UI-зависимостью: в csproj `DashSpec.Composition` нет
      `FrameworkReference` / пакетов AspNetCore, в его коде нет типов AspNetCore.
    enforcement: test
  - id: composition.roots-share-vocabulary
    rule: >-
      Второй composition root (`dsc`) собирает тот же манифест и тот же каталог плагинов, что и
      web-Host, — паритет словаря.
    enforcement: manual
  - id: composition.ui-binding-and-session-live-in-surface
    rule: >-
      UI-биндинг (`IComponent`-реестры) и session-runtime (`DashSpecActionDispatcher`) живут в
      `DashSpec.Surface.Blazor`, рядом с потребителями.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: plugins/plugin-kernel/families-and-microkernel-host
    kind: complements
  - target: host/surface-blazor/platform-surfaces-viewer-split
    kind: complements
  - target: host/host/shell-composed-view
    kind: complements
  - target: language/document/document-compile-pipeline
    kind: complements
  - target: language/syntax/single-unit-file-type
    kind: complements
  - target: language/document/one-language
    kind: complements
  - target: quality/architecture-tests/surfaces-read-ir-must-not-parse
    kind: complements
  - target: presentation/layout/host-shell-slot-plane
    kind: complements
  - target: presentation/layout/assembled-slot-plane
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Cli/Program.cs
        member: Program
      role: enforces
      invariants: [composition.roots-share-vocabulary]
    - anchor:
        family: xml
        file: src/DashSpec.Cli/DashSpec.Cli.csproj
        member: AssemblyName
      role: subject
      invariants: [composition.roots-share-vocabulary]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/DashSpecPluginComposition.cs
        member: DashSpecPluginComposition
      role: enforces
      invariants: [composition.roots-share-vocabulary]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/ViewerPluginBootstrap.cs
        member: ViewerPluginBootstrap.RegisterBuiltInPlugins
      role: enforces
      invariants: [composition.roots-share-vocabulary]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/DashSpecParseOptionsProvider.cs
        member: DashSpecParseOptionsProvider
      role: enforces
      invariants: [composition.compiler-is-library-not-plugin]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/DashSpecContributorRegistry.cs
        member: DashSpecContributorRegistry
      role: subject
      invariants: [composition.compiler-is-library-not-plugin]
    - anchor:
        family: code
        file: src/DashSpec.Host/Program.cs
        member: validate
      role: subject
      invariants: [composition.roots-share-vocabulary]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Composition/SurfaceCompositionServices.cs
        member: SurfaceCompositionServices
      role: enforces
      invariants: [composition.ui-binding-and-session-live-in-surface]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Composition/CardVizComponentRegistry.cs
        member: CardVizComponentRegistry
      role: enforces
      invariants: [composition.ui-binding-and-session-live-in-surface]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Composition/FilterWidgetComponentRegistry.cs
        member: FilterWidgetComponentRegistry
      role: enforces
      invariants: [composition.ui-binding-and-session-live-in-surface]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Composition/VizCardToolbarRegistry.cs
        member: VizCardToolbarRegistry
      role: enforces
      invariants: [composition.ui-binding-and-session-live-in-surface]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Composition/DashSpecActionDispatcher.cs
        member: DashSpecActionDispatcher
      role: enforces
      invariants: [composition.ui-binding-and-session-live-in-surface]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
        member: Composition_must_not_own_AspNetCore_dependency
      role: enforces
      invariants: [composition.core-owns-no-ui-dependency]
---

## Незавершённые шаги плана

Сейчас (сверено с кодом): конфиг-стек не внедрён — типов `TomlConfigurationProvider`,
`AddTomlFile`, `DashSpecPluginsPolicy`, `DashSpecBuiltinContributorRegistrar` в дереве нет. Вход
`dsc`: ветка `validate` перенесена (`dsc validate <path> [--toml <dash-spec.toml>]`,
классификация content-first по module-корню — `Program.Classify` в `src/DashSpec.Cli/Program.cs`);
compat-чтения по легаси-расширениям не осталось — единственный тип файла `.ds`
(`language/syntax/single-unit-file-type`); `dsc check <dir>` не появился. Кроме `validate`, у `dsc`
есть команды из других решений: `build types` (`data/row-types/compiled-by-dsc`), `build bundle`
(`compiler/compiler/precompiled-report-bundles`), `build views` (`data/views/managed-views`),
`generate types` (`data/row-types/authored-surface-for-inferred-types`), `doc`
(`language/syntax/doc-comments-and-self-documenting-language`). LanguageServer не подключён к
`DashSpec.Composition`. Переход на `AIGuiders.PluginHost` не начат: ядро грузит внешние сборки
собственным кодом (`DashSpecPluginComposition.LoadExternalPlugin`,
`AssemblyLoadContext.Default.LoadFromAssemblyPath`), target `StageConnectorPlugins` остался в
`DashSpec.Host.csproj`.

**Конфиг-стек.** Политика читается каноническим стеком: `TomlConfigurationProvider` (собственный
`IConfigurationProvider` над Tomlyn) + слои `dash-spec.toml → .dev → .local → env` через
`AddTomlFile`; manifest строится из `IOptions<DashSpecPluginsPolicy>` — вместо моста «typed root →
`Flatten()` → `AddInMemoryCollection`». Оба корня получают идентичный конфиг-стек одним вызовом.
Доменные каталоги (команд, корпус `.ds`) — не через Configuration: там типизированные парсеры
(CommandSources-паттерн).

**Вход `dsc`.** Миграция ветки `validate`: вход — `.ds`, классификация content-first по module-корню
(`language/syntax/single-unit-file-type`); легаси-расширения (`.dashcatalog`, `.dashhost` и др.) —
compat-чтение, не первый класс. Далее `dsc check <dir>` — корпус целиком, diagnostics в stdout/JSON,
exit code для CI.

**LanguageServer.** Подключение `DashSpec.Composition` для plugin-aware словаря — отдельным шагом,
не блокирует `dsc`.

**Переход на `AIGuiders.PluginHost`** — параллельной веткой, не блокирует остальные шаги (шов
`DashSpec.Composition` прячет её от корней):

- **механизм**: `LoadFromAssemblyPath(Default ALC)` + shared-assembly resolution →
  `AIGuiders.PluginHost.Runtime` (pins + collectible ALC — бонусом выгрузка, которой сейчас нет);
  layout-таргеты `AIGuiders.PluginHost.Build` вместо `StageConnectorPlugins`;
- **политика остаётся дома**: bundles/tiers/providers — `dash-spec.toml`; манифест-схема PluginHost —
  про ALC/порядок/пакеты, не про активацию. `host-runtime.manifest.json` — производный,
  генерируется. Расширение общего механизма политиками — только по запросу второго потребителя;
- **поверхность миграции мала**: динамически грузятся 4 DLL (Export, ViewSwitch, SqlServer,
  Postgres) — viz/filter/stack статические ссылки;
- **гейты слияния**: Host.E2E + conformance (`AIGuiders.PluginHost.Conformance`) + smoke 4 внешних
  плагинов.

---
type: ADR
schema_version: 2
title: "Предкомпилированные пакеты отчётов (Precompiled Report Bundles) и двухрежимная загрузка в IReportSpecBootstrap"
description: >-
  Каталог отчётов предкомпилируется в пакет командой `dsc build bundle`, а `ReportSpecBootstrap` грузит отчёт
  из пакета, когда манифест актуален, иначе — живой компиляцией через `IReportCompiler`.
status: draft
implementation: >-
  Целевая архитектура (запись на момент решения): CLI-команда `dsc build bundle <corpus-dir>` (расширение
  решений о composition root CLI и о `dsc build types`), сериализация скомпилированного графа
  (`DashboardDocument` + `DiagramLibrary` + `AssembledSlotPlane` + SHA-256 манифест исходных модулей) рядом с
  `DashSpec.TypedRows.dll`, fast-path загрузчик `PrecompiledReportBundleLoader` за портом `IReportCompiler` /
  `IReportSpecBootstrap`. На момент переезда в коде есть иная реализация: `PrecompiledReportBundle` —
  JSON-манифест `DashSpec.ReportBundle.json` (`BundleManifest` с `CorpusHash`, `Files` с `Sha256`, `Reports` с
  `SpecSha256`) и кеш скомпилированного графа в памяти (`DashboardDocument` + `SpecLibrary` + `SlotPlane`),
  `System.Text.Json` вместо `MemoryPack`; `ReportSpecBootstrap` вызывает
  `PrecompiledReportBundle.TryGetOrCompile`, DevFileWatcher — `InvalidateAll`; команда
  `dsc build bundle <corpus-dir> [--out <dir>]` есть в `src/DashSpec.Cli/Program.cs`. Не найдены:
  `PrecompiledReportBundleLoader`, `CorpusContentHash`, `CompiledFlowPlan`, `CompiledReportEntries`,
  `StudioPreviewCompiler`, `StudioAuthorSession`, `DraftOverlay`, `build-dashspec-setup.ps1`. Специального
  теста на пакет не найдено (`TryGetOrCompile` вызывается попутно в `InputPluginTests` и
  `DashSpecAssembledDiagnosticsTests`); выполнение `types` + `bundle` по умолчанию не проверял.
language: ru-RU
tags: [dashspec, adr, compiler]

dod:
  domain: compiler
  object: compiler
  decision: precompiled-report-bundles

boundaries:
  why: >-
    Начальная стоимость парсинга и сборки графа `.ds` в рантайме: при открытии или переключении отчёта
    `ReportSpecBootstrap.LoadFromTextAsync` читает с диска корневой `.ds` и все транзитивно импортируемые
    модули (`layouts`, `diagrams`, `flows`, `presentations`, `palettes`, `texts`), строит `ParseTree`,
    компилирует `DashboardDocument`, компонует `DiagramLibrary`, прогоняет `SpecResolver.Resolve` и собирает
    `AssembledSlotPlane` (`SlotPlaneBuilder.Build`). Половина предкомпиляции уже существует: `dsc build types
    <corpus-dir>` компилирует `module types` в `catalogs/DashSpec.TypedRows.dll`
    (`data/row-types/compiled-by-dsc`), а весь фронтенд парсинга `.ds` изолирован за контрактом
    `IReportCompiler` в плагине `language_ds`
    (`compiler/compiler/language-ds-plugin-and-stdlib-presets`). У Authoring-контура (Dev / Studio) и
    Production-контура (Viewer / Forge Release) разные требования: в контуре зрителя (`/`) опубликованный
    каталог неизменен между коммитами — повторно парсить десятки `.ds`-файлов на каждом холодном старте или
    переключении отчёта избыточно; в корпоративных поставках (и при выкладке через Forge) востребован режим,
    когда на production-сервер поставляется уже проверенный предкомпилированный пакет каталога
    (`DashSpec.TypedRows.dll` + предкомпилированный граф отчётов) с мгновенным стартом (`~0 мс` на загрузку
    спецификации); при этом в разработке и при публикации из `/studio` (`StudioGitService`) система должна
    прозрачно пересобирать пакет или переключаться на живую компиляцию через `language_ds`, если файлы `.ds`
    на диске изменились.
  when: >-
    Применяется к загрузке отчётов каталога в Host. В Production (без DevFileWatcher) отчёт грузится из
    пакета; в Development / при включённом Studio — из пакета, пока SHA-256 манифеста совпадает с файлами на
    диске, иначе живой компиляцией. Когда пакета нет — живая компиляция через плагин `language_ds`
    (`IReportCompiler`).
  where:
    include:
      - src/DashSpec.Execution.Compilation/Compiler/PrecompiledReportBundle.cs
      - src/DashSpec.Execution.Compilation/Bootstrap/ReportSpecBootstrap.cs
      - src/DashSpec.Compiler.Contract/IReportCompiler.cs
      - src/DashSpec.Execution.Runtime/Platform/IReportSpecBootstrap.cs
      - src/DashSpec.Cli/Program.cs
      - src/DashSpec.Host/Services/Dev/DevSpecFileWatcherService.cs
      - plugins/DashSpec.Plugin.Studio/Services/StudioGitService.cs
      - tests/DashSpec.Execution.Compilation.Tests/ReportSpecBootstrapTests.cs
    exclude: []

decision:
  what: >-
    Вводится артефакт предкомпилированного пакета каталога `catalogs/DashSpec.ReportBundle.bin` (или
    `DashSpec.ReportBundle.dll`), создаваемый командой `dsc build bundle <corpus-dir>`; `dsc build` по
    умолчанию выполняет `build types` + `build bundle`. Пакет содержит `BundleManifest` (версия формата и
    версия компилятора `dsc`; корневой SHA-256 хеш корпуса `CorpusContentHash` и карта
    `RelativePath -> SHA-256` всех `.ds` и `.sql` файлов, вошедших в сборку; скомпилированный
    `CatalogDocument` и `HostModuleConfiguration`) и `CompiledReportEntries` для каждого `entry` каталога
    (готовый `DashboardDocument`; скомпонованная и разрешённая `DiagramLibrary` после
    `SpecLibraryComposer.Load` и `SpecResolver.Resolve`; предвычисленная плоскость слотов `AssembledSlotPlane`
    (`SlotPlaneBuilder.Build`); предкомпилированные шаблоны запросов потоков `CompiledFlowPlan`). Для
    бинарной сериализации иммутабельного графа используется `MemoryPack`. Двухрежимный резолв в
    `IReportSpecBootstrap` / `IReportCompiler`: `ReportSpecBootstrap` проверяет наличие и актуальность
    пакета — в Production мгновенная десериализация (Document, Library, SlotPlane) из памяти/кеша пакета за
    < 1 мс; в Development / при включённом Studio сверка SHA-256 манифеста с файлами на диске: совпадает —
    fast-path из пакета (< 1 мс), изменились — live-компиляция через `language_ds` + фоновое обновление
    кеша; пакета нет — live-компиляция через `IReportCompiler`.
  trade_off: ""

alternatives: []

invariants:
  - id: report-bundle.two-mode-resolve
    rule: >-
      `ReportSpecBootstrap` грузит отчёт из пакета, только когда пакет есть и актуален (Production — без
      сверки; Development / Studio — сверка SHA-256 манифеста с файлами на диске); иначе — живая компиляция
      через `IReportCompiler`.
    enforcement: manual
  - id: report-bundle.manifest-hashes-corpus
    rule: >-
      Манифест несёт версию формата и версию компилятора `dsc`, корневой SHA-256 хеш корпуса и карту
      `RelativePath -> SHA-256` всех `.ds` и `.sql` файлов, вошедших в сборку.
    enforcement: manual
  - id: report-bundle.contains-compiled-graph-per-entry
    rule: >-
      Для каждого `entry` каталога пакет содержит готовый `DashboardDocument`, разрешённую `DiagramLibrary`,
      `AssembledSlotPlane` и `CompiledFlowPlan`.
    enforcement: manual
  - id: report-bundle.build-validates-whole-catalog
    rule: >-
      `dsc build bundle` валидирует все `entry` каталога, все `import`, `flow` и соответствие слотов ещё до
      выкладки.
    enforcement: manual
  - id: report-bundle.studio-drafts-use-live-compiler
    rule: >-
      Черновики Studio компилируются живым `IReportCompiler` поверх `DraftOverlay` в памяти; при публикации
      `StudioGitService` пересобирает пакет (и `DashSpec.TypedRows.dll` при изменении `module types`) и
      вызывает `DevSpecReloadNotifier.Notify()`.
    enforcement: manual
  - id: report-bundle.installer-ships-bundle
    rule: >-
      Шаг `0) dsc build` сборки дистрибутива и пайплайна Forge генерирует `DashSpec.TypedRows.dll` и
      `DashSpec.ReportBundle.bin`, которые упаковываются прямо в инсталлятор.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/layout/assembled-slot-plane
    kind: complements
  - target: plugins/composition/dsc-cli-composition-root
    kind: extends
  - target: data/row-types/compiled-by-dsc
    kind: extends
  - target: plugins/studio/host-plugin
    kind: complements
  - target: compiler/compiler/language-ds-plugin-and-stdlib-presets
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/Compiler/PrecompiledReportBundle.cs
        member: PrecompiledReportBundle.TryGetOrCompile
      role: enforces
      invariants: [report-bundle.two-mode-resolve]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/Compiler/PrecompiledReportBundle.cs
        member: PrecompiledReportBundle.BuildCorpusBundle
      role: enforces
      invariants: [report-bundle.build-validates-whole-catalog]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/Compiler/PrecompiledReportBundle.cs
        member: BundleManifest
      role: enforces
      invariants: [report-bundle.manifest-hashes-corpus]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/Compiler/PrecompiledReportBundle.cs
        member: CachedCompiledReport
      role: subject
      invariants: [report-bundle.contains-compiled-graph-per-entry]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/Bootstrap/ReportSpecBootstrap.cs
        member: ReportSpecBootstrap.LoadFromTextAsync
      role: enforces
      invariants: [report-bundle.two-mode-resolve]
    - anchor:
        family: code
        file: src/DashSpec.Compiler.Contract/IReportCompiler.cs
        member: IReportCompiler
      role: subject
      invariants: [report-bundle.two-mode-resolve]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/Platform/IReportSpecBootstrap.cs
        member: IReportSpecBootstrap
      role: subject
      invariants: [report-bundle.two-mode-resolve]
    - anchor:
        family: code
        file: src/DashSpec.Cli/Program.cs
        member: BuildBundle
      role: enforces
      invariants: [report-bundle.installer-ships-bundle]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/Dev/DevSpecFileWatcherService.cs
        member: InvalidateAll
      role: subject
      invariants: [report-bundle.two-mode-resolve]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Studio/Services/StudioGitService.cs
        member: StudioGitService
      role: subject
      invariants: [report-bundle.studio-drafts-use-live-compiler]
---

## Команда и состав пакета

```text
dsc build bundle <corpus-dir>
```

Пакет содержит:

1. **`BundleManifest`**:
   - версия формата пакета и версия компилятора `dsc`;
   - корневой SHA-256 хеш корпуса (`CorpusContentHash`) и карта `RelativePath -> SHA-256` всех `.ds` и `.sql`
     файлов, вошедших в сборку;
   - скомпилированный `CatalogDocument` и `HostModuleConfiguration`.
2. **`CompiledReportEntries`** (для каждого `entry` каталога):
   - готовый `DashboardDocument`;
   - скомпонованная и разрешённая `DiagramLibrary` (после `SpecLibraryComposer.Load` и `SpecResolver.Resolve`);
   - предвычисленная плоскость слотов `AssembledSlotPlane` (`SlotPlaneBuilder.Build`);
   - предкомпилированные шаблоны запросов потоков (`CompiledFlowPlan`).

## Двухрежимный резолв в `IReportSpecBootstrap` / `IReportCompiler`

```text
┌─────────────────────────────────────────────────────────────────────────┐
│                    ReportSpecBootstrap.LoadAsync                        │
│                                                                         │
│  1. Есть ли catalogs/DashSpec.ReportBundle.bin?                         │
│     ├─ ДА:                                                              │
│     │   • В Production (без DevFileWatcher):                            │
│     │       Мгновенная десериализация (Document, Library, SlotPlane)    │
│     │       из памяти/кеша бандла за < 1 мс.                            │
│     │   • В Development / при включённом Studio:                        │
│     │       Сверка SHA-256 манифеста бандла с файлами на диске.         │
│     │       ├─ Совпадает ──► Fast-path из бандла (< 1 мс).              │
│     │       └─ Изменились ─► Live-компиляция через плагин `language_ds` │
│     │                        + фоновое обновление кеша.                 │
│     └─ НЕТ:                                                             │
│         • Live-компиляция через плагин `language_ds` (IReportCompiler). │
└─────────────────────────────────────────────────────────────────────────┘
```

## Интеграция со Studio (`plugins/studio/host-plugin`) и инсталлятором

1. **В `StudioAuthorSession` (черновики):** пока автор редактирует черновик в `/studio`,
   `StudioPreviewCompiler` использует живой `IReportCompiler` (`language_ds`) поверх `DraftOverlay` в памяти.
2. **При публикации в `StudioGitService` (`Publish & Commit`):** после атомарной записи `.ds` на диск и
   проверки компиляции `StudioGitService` пересобирает `DashSpec.ReportBundle` (и при изменении `module types`
   — `DashSpec.TypedRows.dll`), после чего вызывает `DevSpecReloadNotifier.Notify()`.
3. **В скрипте сборки дистрибутива (`build-dashspec-setup.ps1`) и пайплайне Forge:** шаг `0) dsc build`
   генерирует и `DashSpec.TypedRows.dll`, и `DashSpec.ReportBundle.bin`, которые упаковываются прямо в
   инсталлятор.

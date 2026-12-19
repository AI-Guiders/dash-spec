---
type: ADR
schema_version: 2
title: "Dev spec resolve, dashboard palette"
description: >-
  Автору нужна видимая итоговая диаграмма без чтения TOML: палитра уровня dashboard, dev-endpoints
  разбора спецификации, инспектор `/dev/spec` и автоперезагрузка в Development.
status: accepted
implementation: >-
  Реализовано в Host и Surface.Blazor; endpoints, инспектор и watcher регистрируются только в
  Development. Палитра уровня dashboard, её учёт в экспорте и цветах серий закрыты тестами (см.
  code_correspondence). По тексту решения в демо `palette demo_apps` задана в `demo-soak.dashspec`,
  а `color_palette` убран из библиотеки пресетов диаграмм — при переезде не проверялось. Два
  follow-up в дереве отсутствуют: endpoint `GET /dev/stdlib` и команда CLI `dash-spec resolve` (в
  `dsc` есть только `validate` и `build`).
language: ru-RU
tags: [dashspec, adr, dev-spec]

dod:
  domain: host
  object: dev-spec
  decision: resolve-and-dashboard-palette

boundaries:
  why: >-
    Разбиение spec на `.dashspec` + `@diagramlibrary` улучшает DRY, но ухудшает authoring UX:
    `use demo_dau_bar` не показывает effective diagram/presentation без просмотра TOML. Runtime UX
    (Host) не страдает — merge уже есть в Core (`SpecResolver`).
  when: >-
    Применяется в окружении Development: endpoints `/dev/*`, инспектор и watcher существуют только
    там. Не входит в решение (v1): VS Code extension / LSP; resolve загруженной spec (только
    настроенный путь); prod-версии `/dev/*` endpoints. CLI `dash-spec resolve` — отдельный шаг
    (повторное использование Core-экспортёра).
  where:
    include:
      - src/DashSpec.Host/Endpoints/DevSpecEndpoints.cs
      - src/DashSpec.Host/Services/Dev/**
      - src/DashSpec.Host/Configuration/DashSpecHostApplicationBuilderExtensions.cs
      - src/DashSpec.Surface.Blazor/Components/Pages/Spec.razor
      - src/DashSpec.Execution.Core/Resolution/SpecResolveExporter.cs
      - src/DashSpec.Execution.Runtime/ChartColorResolver.cs
      - src/DashSpec.Modeling.Parse/Document/ReportBodyParser.fs
      - tests/DashSpec.Core.Tests/SpecModulesTests.cs
    exclude:
      - src/DashSpec.Cli/**

decision:
  what: >-
    Четыре составные части. (1) Палитра уровня dashboard: в блоке dashboard задаётся
    `palette <id>` — базовый `[palette.*]` для всех chart-карточек; `diagram.color_palette` и
    `presentation` её переопределяют; цвета серий вычисляет `ChartColorResolver` со стабильным
    хэшем по имени (решение `presentation/charts/series-colors`). (2) Dev resolve API (Host,
    Development only): `GET /dev/resolve` отдаёт JSON `ResolvedSpecExport` — все карточки после
    merge; `GET /dev/resolve/card/{id}` — одну карточку. Источник — файл на диске
    (`dash-spec.local.toml` → `spec_path`), не состояние сессии; экспорт строит
    `SpecResolveExporter.Export(document, library)`. (3) Инспектор спецификации: страница
    `/dev/spec` — accordion карточек с diagram / presentation / transform / effective palette;
    навигация «Dashboard | Spec» в topbar (только Development). (4) Автоперезагрузка:
    `DevSpecFileWatcherService` следит за каталогом root `.dashspec` (`.dashspec`, `.toml`) и через
    `DevSpecReloadNotifier` перезагружает сессию dashboard без рестарта Host — правка TOML → save
    обновляет и dashboard, и `/dev/spec`.
  trade_off: ""

alternatives: []

invariants:
  - id: dev-spec.resolve-endpoints-development-only
    rule: >-
      Endpoints `/dev/*`, инспектор `/dev/spec` и watcher существуют только в Development; в prod
      их нет.
    enforcement: manual
  - id: dev-spec.resolve-source-is-file-on-disk
    rule: >-
      Resolve читает файл на диске (`dash-spec.local.toml` → `spec_path`), а не состояние сессии.
    enforcement: manual
  - id: dev-spec.export-merged-cards
    rule: >-
      `GET /dev/resolve` отдаёт `ResolvedSpecExport` — все карточки после merge, с эффективной
      палитрой.
    enforcement: test
  - id: dev-spec.dashboard-palette-is-base-layer
    rule: >-
      Палитра уровня dashboard — базовый слой для всех chart-карточек; `diagram.color_palette` и
      `presentation` её переопределяют.
    enforcement: test
  - id: dev-spec.watcher-reloads-without-host-restart
    rule: >-
      Изменение `.dashspec` / `.toml` в каталоге корневой спецификации перезагружает сессию
      dashboard без рестарта Host.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/charts/series-colors
    kind: complements
  - target: language/document/tab-modules
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/Dev/DevSpecResolveService.cs
        member: DevSpecResolveService.ResolveConfiguredSpec
      role: enforces
      invariants: [dev-spec.resolve-source-is-file-on-disk]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/Resolution/SpecResolveExporter.cs
        member: SpecResolveExporter.Export
      role: enforces
      invariants: [dev-spec.export-merged-cards]
    - anchor:
        family: code
        file: src/DashSpec.Host/Endpoints/DevSpecEndpoints.cs
        member: DevSpecEndpoints.MapDevEndpoints
      role: subject
      invariants: [dev-spec.resolve-endpoints-development-only]
    - anchor:
        family: code
        file: src/DashSpec.Host/Configuration/DashSpecHostApplicationBuilderExtensions.cs
        member: DashSpecHostApplicationBuilderExtensions
      role: enforces
      invariants: [dev-spec.resolve-endpoints-development-only]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Pages/Spec.razor
        member: Spec
      role: subject
      invariants: [dev-spec.resolve-endpoints-development-only]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/Dev/DevSpecFileWatcherService.cs
        member: DevSpecFileWatcherService
      role: enforces
      invariants: [dev-spec.watcher-reloads-without-host-restart]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/Dev/DevSpecReloadNotifier.cs
        member: DevSpecReloadNotifier.Notify
      role: enforces
      invariants: [dev-spec.watcher-reloads-without-host-restart]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartColorResolver.cs
        member: ChartColorResolver.ResolveScheme
      role: enforces
      invariants: [dev-spec.dashboard-palette-is-base-layer]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportBodyParser.fs
        member: ReportBodyParser.tryParseStatement
      role: subject
      invariants: [dev-spec.dashboard-palette-is-base-layer]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SpecModulesTests.cs
        member: ChartColorResolver_applies_dashboard_palette_when_diagram_has_none
      role: enforces
      invariants: [dev-spec.dashboard-palette-is-base-layer]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SpecModulesTests.cs
        member: SpecResolveExporter_includes_dashboard_palette_and_effective_card
      role: enforces
      invariants: [dev-spec.export-merged-cards]
---

## Палитра уровня dashboard

```text
dashboard "Demo — Dev Soak" {
  palette demo_apps
  …
}
```

| Слой | Сила |
|------|------|
| `dashboard.palette` | базовый `[palette.*]` для всех chart-карточек |
| `diagram.color_palette` | override |
| `presentation` | override |

Цвета серий: `ChartColorResolver` + stable hash по имени (`presentation/charts/series-colors`).

## Dev resolve API (Host, Development only)

| Endpoint | Ответ |
|----------|--------|
| `GET /dev/resolve` | JSON `ResolvedSpecExport` — все карточки после merge |
| `GET /dev/resolve/card/{id}` | одна карточка |

Источник — **файл на диске** (`dash-spec.local.toml` → `spec_path`), не session state.
Core: `SpecResolveExporter.Export(document, library)`.

## Инспектор спецификации

- страница `/dev/spec` — accordion карточек: diagram / presentation / transform / effective palette;
- навигация **Dashboard | Spec** в topbar (только Development).

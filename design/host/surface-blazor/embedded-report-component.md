---
type: ADR
schema_version: 2
title: "Встраиваемый компонент отчёта с изолированной сессией"
description: >-
  Любой `.ds`-отчёт встраивается в произвольную страницу хоста самодостаточным компонентом
  `<DashSpecEmbeddedReport />`, который создаёт изолированные экземпляры сессии и контроллера
  страницы.
status: accepted
implementation: >-
  Реализовано. Компонент `DashSpecEmbeddedReport`
  (src/DashSpec.Surface.Blazor/Components/Dashboard/DashSpecEmbeddedReport.razor) регистрируется
  как плагинный компонент `DashSpecPluginComponents.EmbeddedReport`
  (src/DashSpec.Surface.Blazor/Composition/SurfaceCompositionServices.cs). Параметры: `SpecText` +
  `SpecFullPath` (текст модуля и путь для import / runtime), `CatalogEntryId`, `SourceLabel`,
  `CardKind` + `MissingCardMessage` (превью одной карточки, plugins/input/input-module).
  `EmbeddedSpecSource.FromStdlib` и `ShowCatalogSelector` в коде нет. Отчёт самодиагностики
  передаётся текстом из HostAdminSection.razor (`SpecText="@TelemetryStore.SelfMonitoringSpecText"`):
  `HostTelemetryStore` читает встроенный ресурс `stdlib/monitoring/self_monitoring.ds` через
  `IReportCompiler.ReadEmbeddedUnit`. Изоляция — новый DI-скоп компонента, из которого берётся
  `DashboardPageController` со своей сессией; запись выбора каталога (`RecordCatalogUsage`)
  выполняется только при непустом `ActiveCatalogEntryId`. Используется в Control Center
  (`/admin/monitoring`) и в плагинах Admin и Input (`PreviewCardViz`); на `/studio` (плагин Studio)
  компонент не используется.
language: ru-RU
tags: [dashspec, adr, host, surface-blazor]

dod:
  domain: host
  object: surface-blazor
  decision: embedded-report-component

boundaries:
  why: >-
    Рендеринг `.ds`-отчётов не должен быть привязан только к корневому маршруту `/`: ядро
    отображения (`DashboardSectionBoard`, `HostSectionBoardSlot`, `DashboardCardSlot`,
    `DashboardCardView`) зависит только от экземпляра `DashboardPageController` и `DashboardSession`,
    а не от URL страницы.
  when: >-
    Применяется к встраиванию `.ds`-отчёта в любую страницу хоста — Control Center
    (`/admin/monitoring` — раздел «Monitoring & Logs»; отдельного `/admin/logs` нет), `/studio`,
    пользовательские или плагинные маршруты (сейчас компонент используют раздел `monitoring`
    Control Center и плагины Admin и Input; на `/studio` он не используется).
  where:
    include:
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashSpecEmbeddedReport.razor
      - src/DashSpec.Surface.Blazor/Composition/SurfaceCompositionServices.cs
      - src/DashSpec.Host/Components/ControlCenter/HostAdminSection.razor
    exclude: []

decision:
  what: >-
    В `DashSpec.Surface.Blazor` выделяется самодостаточный компонент `<DashSpecEmbeddedReport />`:
    он создаёт изолированные экземпляры `DashboardSession` и `DashboardPageController` (не
    перезаписывая глобальный `CatalogUsage` зрителя на `/`) и рендерит переданный `.ds`-модуль —
    текстом (`SpecText` + `SpecFullPath`, в том числе встроенный ресурс stdlib, прочитанный через
    `IReportCompiler.ReadEmbeddedUnit`) или запись каталога (`CatalogEntryId`).
  trade_off: ""

alternatives: []

invariants:
  - id: self-monitoring.embedded-report-isolated-session
    rule: >-
      `<DashSpecEmbeddedReport />` создаёт изолированные `DashboardSession` и
      `DashboardPageController` и не перезаписывает глобальный `CatalogUsage` зрителя на `/`.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: host/host-telemetry/channel-backed-telemetry-store
    kind: complements
  - target: plugins/studio/host-plugin
    kind: complements

code_correspondence:
  anchors:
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
---

## Встраиваемый компонент `<DashSpecEmbeddedReport />`

Сейчас (src/DashSpec.Host/Components/ControlCenter/HostAdminSection.razor):

```razor
<DashSpecEmbeddedReport SpecText="@TelemetryStore.SelfMonitoringSpecText"
                        SpecFullPath="@TelemetryStore.SelfMonitoringSpecPath"
                        SourceLabel="self-monitoring-witdb" />
```

Параметры: `SpecText`, `SpecFullPath`, `SourceLabel`, `CatalogEntryId`, `CardKind`,
`MissingCardMessage`; параметров `SpecSource` / `ShowCatalogSelector` в коде нет.

Полноценные интерактивные `.ds`-отчёты (фильтры, графики, матрицы, дрилл, таблицы с копированием
столбцов) размещаются внутри Control Center (`/admin/monitoring` — раздел «Monitoring & Logs»),
внутри `/studio` и на любых пользовательских или плагинных маршрутах; сейчас компонент используют
раздел `monitoring` и плагины Admin и Input (`PreviewCardViz`), на `/studio` он не используется.

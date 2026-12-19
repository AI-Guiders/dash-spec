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
  Реализовано (исходный статус был Proposed). В коде есть компонент DashSpecEmbeddedReport
  (src/DashSpec.Surface.Blazor/Components/Dashboard/DashSpecEmbeddedReport.razor, регистрируется в
  SurfaceCompositionServices). EmbeddedSpecSource.FromStdlib не найден — HostAdminSection.razor
  передаёт SpecText="@TelemetryStore.SelfMonitoringSpecText".
language: ru-RU
tags: [dashspec, adr, host, surface-blazor]

dod:
  domain: host
  object: surface-blazor
  decision: embedded-report-component

boundaries:
  why: >-
    Рендеринг `.ds`-отчётов не должен быть привязан только к корневому маршруту `/`: ядро
    отображения (`DashboardTabBoard`, `HostTabBoardSlot`, `DashboardCardSlot`,
    `DashboardCardView`) зависит только от экземпляра `DashboardPageController` и `DashboardSession`,
    а не от URL страницы.
  when: >-
    Применяется к встраиванию `.ds`-отчёта в любую страницу хоста — Control Center
    (`/admin/monitoring` и `/admin/logs`), `/studio` (предпросмотр и профилировщик запросов),
    пользовательские или плагинные маршруты.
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
    перезаписывая глобальный `CatalogUsage` зрителя на `/`) и рендерит переданный `.ds`-модуль — из
    файла или встроенного ресурса `stdlib/reports/*.ds`.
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

```razor
<DashSpecEmbeddedReport SpecSource="@EmbeddedSpecSource.FromStdlib("reports/self_monitoring.ds")"
                        ShowCatalogSelector="false" />
```

Полноценные интерактивные `.ds`-отчёты (фильтры, графики, матрицы, дрилл, таблицы с копированием
столбцов) размещаются внутри Control Center (`/admin/monitoring` и `/admin/logs`), внутри `/studio`
и на любых пользовательских или плагинных маршрутах.

---
type: ADR
id: DASHSPEC-ADR-0140
title: "Трёхветвевой рендер-конвейер под DashSpec.Surface.Blazor: Reports (Viz + Filters), Portal (DashSpec.Portal) и Admin (DashSpec.Admin)"
status: "Accepted"
implementation: "Реализовано: DashSpec.Host полностью освобождён от Components/Pages/Admin.razor (0 прикладных страниц в хосте), в DashSpec.Surface.Blazor выделены три тонкие страницы-роута (Home.razor, Help.razor, Admin.razor), созданы контракты DashSpec.Portal (IPortalRendererRegistry, PortalRenderContext) и DashSpec.Admin (IAdminRendererRegistry, AdminRenderContext, IAdminSettingsGateway) и стековые рендер-плагины DashSpec.Plugin.Portal.{Radzen,Builtins} и DashSpec.Plugin.Admin.{Radzen,Builtins}. DashSpec.Viz и DashSpec.Plugin.Viz.Radzen полностью очищены от кода портала документации. Архитектурные инварианты проверены в DashSpec.Architecture.Tests (18/18)."
date: 2026-11-26
tags: [dashspec, adr, architecture, surface, portal, admin, viz, render-stack, plugins, documentation]
language: ru-RU
relates:
  - DASHSPEC-ADR-0112
  - DASHSPEC-ADR-0131
  - DASHSPEC-ADR-0135
  - DASHSPEC-ADR-0137
  - DASHSPEC-ADR-0138
---

# DASHSPEC-ADR-0140: Трёхветвевой рендер-конвейер под `DashSpec.Surface.Blazor`: `Reports`, `Portal` и `Admin`

## Context

В текущей кодовой базе три поверхности приложения (`/` — отчёты, `/help` — портал документации, `/admin` — администрирование и мониторинг) были реализованы несимметрично и с нарушением границ слоёв:

1. **Портал документации (`/help`) был размазан между `Surface.Blazor` и `Viz`:**
   - В `DashSpec.Surface.Blazor` (`Help.razor`, ~840 строк) была зашита полная HTML-реализация портала документации для `SelfMade`-стека.
   - В интерфейс `ICardChromeControlsOverride` (`DashSpec.Viz`) были добавлены `StackDocPortalContext` и `ResolveDocPortal()`, а в плагин диаграмм `DashSpec.Plugin.Viz.Radzen` — `RadzenDocPortal.razor` (~750 строк), хотя документация не является диаграммой или карточкой отчёта.
2. **Админка (`/admin`) была зашита напрямую в `DashSpec.Host`:**
   - Страница `src/DashSpec.Host/Components/Pages/Admin.razor` (~400 строк) жила прямо в исполняемом проекте хоста и рендерила секции настроек (`access`, `catalog`, `sync`, `presentation`) сырой HTML-разметкой (`<input class="input">`, `<button class="btn">`), игнорируя активный рендер-стек (`render = radzen | selfmade`).

## Decision

### 1. Единый закон поверхностей и три ветви рендер-конвейера

`DashSpec.Host` полностью освобождается от прикладных страниц (`Components/Pages/`).
`DashSpec.Surface.Blazor` является единственным общим верхним слоем поверхности (содержит только тонкие страницы-роуты `Home.razor`, `Help.razor`, `Admin.razor` и общую раскладку слотов), а под ним рендер-конвейер делится на три симметричные ветви, управляемые активным `IRenderStackSettings.HostStack` (`"radzen"` | `"selfmade"`):

```text
DashSpec.Host  (0 прикладных страниц: только bootstrap, DI, endpoints и запуск)
  └── DashSpec.Surface.Blazor  (тонкие страницы Home.razor (/), Help.razor (/help), Admin.razor (/admin))
        ├── Reports → DashSpec.Viz + DashSpec.Filters
        │               ├── DashSpec.Plugin.Viz.Radzen
        │               ├── DashSpec.Plugin.Viz.Builtins
        │               ├── DashSpec.Plugin.Viz.ECharts
        │               └── DashSpec.Plugin.Filter.Builtins
        ├── Portal  → DashSpec.Portal
        │               ├── DashSpec.Plugin.Portal.Radzen
        │               └── DashSpec.Plugin.Portal.Builtins
        └── Admin   → DashSpec.Admin
                        ├── DashSpec.Plugin.Admin.Radzen
                        └── DashSpec.Plugin.Admin.Builtins
```

### 2. Разделение ответственности по слоям

| Слой / Проект | Ответственность | Чего в нём быть НЕ должно |
|---|---|---|
| **`DashSpec.Host`** | Точка входа процесса, конфигурация, DI, регистрация плагинов | Прикладных страниц `Components/Pages/*.razor` (в т.ч. `Admin.razor`) |
| **`DashSpec.Surface.Blazor`** | Тонкие роут-компоненты `Home.razor` (`/`), `Help.razor` (`/help`), `Admin.razor` (`/admin`, `/admin/{SectionId}`), топбар и передача `RenderEmbeddedReport` (`<DashSpecEmbeddedReport />`) в конвейер | Вёрстки дерева документации, таблиц символов и форм настроек админки |
| **`DashSpec.Viz`** + **`DashSpec.Plugin.Viz.*`** | Визуализация карточек отчётов по семействам данных (`Chart`, `Table`, `Scalar`, `Matrix`, `Gantt`) и контролы хрома карточек (`ICardChromeControlsOverride`: `Button`, `ViewSwitch`, `Sidebar`, `TabBar`) | `StackDocPortalContext`, `ResolveDocPortal()`, `RadzenDocPortal.razor` |
| **`DashSpec.Portal`** (`src/DashSpec.Portal`) | Контракт рендеринга портала документации (`IPortalRenderer`, `IPortalRendererRegistry`, `PortalRenderContext`) и выбор рендерера по `IRenderStackSettings.HostStack` | Зависимостей от `Radzen.Blazor` или зашитой HTML-разметки |
| **`DashSpec.Plugin.Portal.{Radzen,Builtins}`** (`plugins/portal/*`) | Рендереры портала документации (`tree`, `article`, `toc`, таблицы и карточки символов) на компонентах `Radzen` (`RadzenPanelMenu`, `RadzenDataGrid`, `RadzenBreadCrumb`, `RadzenCard`, `RadzenBadge`) или нативном HTML (`SelfMade`) | Диаграмм отчётов |
| **`DashSpec.Admin`** (`src/DashSpec.Admin`) | Компиляция декларативной `.ds`-спецификации админки `src/DashSpec.Modeling.Core/stdlib/admin/host_admin.ds` через `UnitGrammar.UnitEnvelope` в универсальную модель `AdminCompiledBook` (`Sections`, `Fields`, `Actions`, `EmbeddedReportUnit`), контракт `IAdminRendererRegistry`, `AdminRenderContext` и порт `IAdminSettingsGateway` | Зависимостей от `DashSpec.Host` или `Radzen.Blazor`, захардкоженных DTO по секциям или текстов в C# |
| **`DashSpec.Plugin.Admin.{Radzen,Builtins}`** (`plugins/admin/*`) | Универсальные рендереры `AdminCompiledBook` под стек `radzen` (`RadzenPanelMenu`, `RadzenTextBox`, `RadzenPassword`, `RadzenCheckBox`, `RadzenNumeric`, `RadzenButton`, `RadzenAlert`) и стек `selfmade` (нативные HTML-формы) без единого `IsSection(...)`, с текстами из `stdlib/texts/surface.{ru,en}.ds` и рендером вкладки `monitoring` через `DashSpecEmbeddedReport` | Зашитых веток по именам секций (`if (IsSection(...))`) или прямого доступа к БД `HostSettingsDbContext` в обход `IAdminSettingsGateway` |

### 3. Архитектурные инварианты (`DashSpec.Architecture.Tests`)

1. В `DashSpec.Host` нет файлов `Components/Pages/*.razor`.
2. В `DashSpec.Viz` и `DashSpec.Plugin.Viz.*` нет типов `*DocPortal*` или `*Admin*`.
3. `DashSpec.Surface.Blazor` не ссылается напрямую на `DashSpec.Plugin.Portal.*` и `DashSpec.Plugin.Admin.*` — разрешение рендереров идёт через `IPortalRendererRegistry` (`DashSpec.Portal`) и `IAdminRendererRegistry` (`DashSpec.Admin`).

## Consequences

- **Полная симметрия трёх поверхностей (`/`, `/help`, `/admin`):** каждая поверхность имеет тонкий роут в `DashSpec.Surface.Blazor`, чистый контракт (`DashSpec.Viz`, `DashSpec.Portal`, `DashSpec.Admin`) и реализации под активный рендер-стек (`Radzen` и `Builtins`).
- **Чистый `DashSpec.Host`:** хост не содержит прикладных Razor-страниц.
- **Единый визуальный язык стека:** при `render = radzen` и отчёты, и портал документации, и админка рендерятся нативными компонентами Radzen; при `render = selfmade` — нативными компонентами SelfMade.

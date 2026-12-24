---
type: ADR
schema_version: 2
title: "Dashboard API: типовые команды на Modeling + Execution"
description: >-
  HTTP API над моделью дашборда для агентов и автоматизации: каталог из документа,
  типовые команды на FilterState, чтение payload'ов. Без Surface-типов и без браузера.
status: proposed
implementation: >-
  Verified against the code. Modeling: DashboardDocument / ReportPageDefinition /
  CardDefinition / FilterDefinition (src/DashSpec.Modeling.Parse/Document/DocumentTypes.fs,
  src/DashSpec.Modeling.Parse/Card/CardTypes.fs). Execution: FilterState + DashboardBootstrap
  (src/DashSpec.Execution.Runtime/FilterState.cs, DashboardBootstrap.cs), QueryCompiler
  (src/DashSpec.Execution.Compilation/QueryCompiler.cs), DataFlowCardDataPipeline
  (src/DashSpec.Execution.Runtime/DataFlowCardDataPipeline.cs). Endpoint pattern:
  src/DashSpec.Host/Endpoints/AccessEndpoints.cs; corpus compile path:
  src/DashSpec.Host/Services/Health/DashSpecCatalogHealthService.cs. Командный слой
  используется полностью (headlessly: DashboardFilterUiState — словари без Blazor,
  место в неймспейсе Surface — не связанность). Отклонено: браузерная автоматизация
  (Blazor Server держит состояние в циркуитах) и проксирование CommandRunResult
  (UI-breadcrumbs) как результата.
dod:
  domain: presentation
  object: api
  decision: dashboard-api-on-modeling
boundaries:
  why: >-
    Агентам и автоматизации нужен доступ к дашборду без UI. Командный слой как есть
    Surface-coupled: контекст типизирован на UiState, результат — UI-breadcrumbs.
  when: >-
    Applies to the Host's HTTP surface and to the MCP wrapper (tools/dashspec-mcp).
  where:
    include:
      - src/DashSpec.Host/Endpoints/DashboardApiEndpoints.cs
      - src/DashSpec.Host/Services/DashboardApi/DashboardApiSessionHolder.cs
      - src/DashSpec.Execution.Runtime/FilterState.cs
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - src/DashSpec.Execution.Runtime/DataFlowCardDataPipeline.cs
    exclude:
      - src/DashSpec.Surface.Blazor
decision:
  what: >-
    API исполняет командный слой headlessly и возвращает модель после команды. Контекст
    команд собирается без UI: DashboardFilterUiState — словари без Blazor (usings —
    Execution.Runtime / Abstractions / Viz.Platform; место в неймспейсе Surface — не
    связанность), DashboardFilterContext — record, executor — обычный класс. Поток:
    построить контекст по сессии → TryExecute(line) → UiState → SyncToSession →
    FilterState → RenderCardAsync задетой карточки → payload. Каталог — BuildCatalog
    по тому же контексту (динамический: карточки, виды, фильтры, даты). Результат —
    модель: route {entry, page, card, view} + filters + payload. Эндпоинты:
    GET /api/dashboard/{entry}/commands, POST /api/dashboard/{entry}/command,
    GET /api/dashboard/{entry}/state. Типовые команды параллельно командному слою
    не вводить — дублируют каталог и алиасы.
  trade_off: ""
alternatives:
  - >-
    Браузерная автоматизация (Playwright) — отклонено: Blazor Server держит состояние
    в циркуитах, инструмент получается кожевным и хрупким.
  - >-
    Результат команды как CommandRunResult-проксирование — отклонено: там
    UI-breadcrumbs (pending-строки); API возвращает модель после команды.
    Сам командный слой — используется полностью (headlessly).
invariants:
  - id: dashboard-api.framework-free-command-path
    rule: >-
      Путь API не трогает Blazor: контекст команд, UiState-словари, executor и каталог —
      framework-free классы; связан с поверхностью только пользовательский ввод/вывод
      (палитра, рендер), в путь API не входящий.
    enforcement: review
  - id: dashboard-api.command-plane-reuse
    rule: >-
      API исполняет существующий командный слой (каталог + executor + алиасы);
      параллельные типовые команды не вводить — дубликат работающей машины.
    enforcement: review
  - id: dashboard-api.model-rich-result
    rule: >-
      Результат команды несёт маршрут, состояние фильтров и payload задетой
      карточки; UI-breadcrumbs (CommandRunResult) в ответ не попадают.
    enforcement: review
supersedes: []
superseded_by: []
depends_on: []
related: []
code_correspondence:
  anchors: []
---

## Формат

Командные эндпоинты уже существуют в плагине
(`Endpoints/DashboardCommandEndpoints.cs`): `/api/v1/commands/capabilities`,
`/complete`, `/execute` — каталог, дополнения, исполнение
(LoadFromSession → TryExecute → SyncToSession: команда меняет состояние,
UI следует за ним). Остаток работы:

1. Provision сессии для API-запроса: scoped `IDashboardSession` свеж при каждом
   запросе и не загружен — нужен LoadCatalogEntryAsync в рамках запроса либо холдер.
2. Богатый результат execute: сейчас `{ success }` — добавить route + filters +
   payload задетой карточки.
3. `GET /api/v1/commands/state` — payload'ы карточек (RenderCardAsync).

MCP-обёртка (`tools/dashspec-mcp/`) — три неизменяемых инструмента поверх этих
эндпоинтов: `dash_capabilities(entry)`, `dash_execute(entry, line)`,
`dash_state(entry)`.

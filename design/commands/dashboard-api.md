---
type: Design
schema_version: 2
title: "Dashboard API: headless command plane + state reads"
description: >-
  HTTP API over the dashboard command layer and model state for agents and automation.
  The API composes model-rich results (route, filters, affected card payload) on the session
  and document; it never proxies the UI's CommandRunResult breadcrumbs.
status: draft-implementation
language: ru-RU
tags: [dashspec, design, commands, api, mcp]

---

# Dashboard API: headless командный слой + чтение состояния

## Задача

Агентам и автоматизации нужен доступ к дашборду без UI: тестирование отчётов,
регресс-проверки, интеграции. Слой команд уже существует
(`DashboardCommandExecutor.TryExecuteSlashLine`, каталог команд с `card.view`,
фильтрами, датами); Host уже имеет паттерн минимальных эндпоинтов. Не хватает
тонкого HTTP-фасада и MCP-обёртки над ним.

## Принципы (проверены разбором)

1. **API = командный слой целиком, без ручного выбора глаголов.** Каталог
   динамический (экспандер строит команды по карточкам/видам страницы), поэтому
   новые команды появляются в API сами.
2. **Результат команды — модель после команды, не `CommandRunResult`.**
   `CommandRunResult` — навигационная записка UI-слоя (pending id-строки для
   Blazor-роутинга): богатство модели в нём потеряно. API собирает свой результат
   на сессии и документе (см. контракт ниже) и не проксирует UI-тип.
3. **Headless-сессия собирается теми же службами, что и viewer.**
   `DashboardSessionService` (IDashboardSession) — scoped-сервис viewer'а;
   для API держим singleton-холдер сессий по catalog entry, собранных
   `CatalogSourceState` + `IReportCompiler` (как `DashSpecCatalogHealthService`).
4. **Blazor Server ⇒ не HTTP-переводчик кожи, а ход в модель.** Состояние
   дашборда живёт в циркуитах; API работает с моделью (документ + фильтры +
   компиляция запросов), а не с UI-объектами.

## Контракт

```
GET  /api/dashboard/{entry}/commands   → каталог: глаголы + аргументы (динамический)
POST /api/dashboard/{entry}/command    { line }  →
    outcome
    route     { entry, page, card, view }        — структурно, не id-строки
    filters   { dates: {name: {from,to}}, fields: {name: [values]} }
    affected  { card, view?, payload }           — payload задетой карточки:
                                                   matrix { xLabels, yLabels, cells }
                                                   | scalar { number, scale }
GET  /api/dashboard/{entry}/state         → все карточки + payload'ы + активный маршрут
```

MCP-обёртка (тонкий stdio-сервер, `tools/dashspec-mcp/`) — три инструмента,
не меняющиеся при росте каталога:
`dash_catalog(entry)`, `dash_command(entry, line)`, `dash_state(entry)`.

## Слой сборки

- Сессия: `IDashboardSession.LoadAsync(entry)` тем же путём, что viewer
  (`DashboardSessionService` — scoped у UI; для API — singleton-холдер
  `DashboardApiSessionHolder` с ленивым кэшем по entry).
- Контекст команд: `DashboardFilterContext` — обычный record, собирается
  headlessly (ReportId, FilterIndex, ToolbarFilterNames, CommandAliases,
  UiState, GetFieldOptions, ReportPages, ActivePageId, TodayUtc).
- Исполнение: `DashboardFilterCommandService.TryExecute(line, context)` →
  `UiState` мутируется → `SyncToSession` → `FilterState` → компиляция запросов
  карточек (`QueryCompiler` + `DataFlowCardDataPipeline`) → payload'ы.
- Записи в `Endpoints/DashboardApiEndpoints.cs` — по дому Host
  (как `AccessEndpoints`/`DevSpecEndpoints`).

## Этапы

1. [x] Разведка: командный слой, сессия, контекст, катал Health-паттерн.
2. [ ] `DashboardApiSessionHolder` + эндпоинты `commands`/`state` (чтение).
3. [ ] Эндпоинт `command` + богатый результат (route/filters/affected).
4. [ ] MCP-обёртка `tools/dashspec-mcp/`.
5. [ ] Живая проверка на рабочем каталоге (перепись тепловых карт одной командой).

## Открытое

- Клетки календаря RadzenDatePicker не штампуются data-testid (внутренности
  Radzen); для API-пути не нужно — даты задаются командами, не кликами.
- Сериализация payload'ов: v1 отдаёт матрицы (xLabels/yLabels/cells) и
  скаляры; тултипы и форматирование — позже по потребности.

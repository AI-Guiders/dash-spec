---
type: ADR
schema_version: 2
title: "Палитра команд фильтров (адаптер к CommandPlane)"
description: >-
  Командная строка `/select …` и палитра `Ctrl+K` меняют тот же `FilterState`, что и виджеты тулбара,
  через платформенный слой команд: хост DashSpec — адаптер к CommandPlane, а не второй язык фильтров.
status: accepted
implementation: >-
  Реализовано в плагине `plugins/DashSpec.Plugin.Commands` (перенесён туда из хоста): контекст, фабрика
  реестра, команды, командная строка, палитра и HTTP-endpoint для агента. Типов `DashboardCommandRegistry`
  и `DashboardFilterCommandCatalog` из текста решения в коде нет — реестр собирает
  `DashboardCommandRegistryFactory.Create`, каталог — `DashboardCommandCatalogBuilder` и
  `DashboardCommandCatalogExpander`. Пакет CommandPlane ссылается только плагин: Surface.Blazor и хост
  его не видят (архитектурный тест), тогда как решение говорило, что пакет подключает хост. Блок
  `commands` (alias → id фильтра) парсит `CommandAliasesParser` и закрывают два теста; тесты самого
  плагина команд не искал.
language: ru-RU
tags: [dashspec, adr, commands]

dod:
  domain: presentation
  object: commands
  decision: filter-command-palette

boundaries:
  why: >-
    Тулбарные фильтры (`filter`, `toolbar`, chips и виджеты дат) были единственным способом сменить
    срез данных в хосте. Для опытного пользователя и паритета с агентом нужна командная строка
    (`/select …`), как в Forge, — но без второго языка фильтров в `.dashspec`. В платформе уже есть
    слой команд: каталог (обнаруживаемость: дескриптор, путь, помощь, хвост аргументов), реестр
    (`PlatformCommandRegistry<TContext>` → `TryExecute(commandId, …)`), команда и параллельные
    поверхности вызова (slash-строка, `Ctrl+K`, тулбар, агент) — поэтому хост DashSpec остаётся
    адаптером к `AIGuiders.Platform.CommandPlane`, а не собственным slash-движком.
  when: >-
    Применяется к командам над существующими фильтрами отчёта (`filter date`, `filter field`,
    `filter top`). Не входит в v1: slash-синтаксис в теле `.dashspec` (нет `@command`-модуля); второй
    исполнитель фильтров вне CommandPlane; замена тулбара на «только палитра»; `/select` для
    локальных фильтров карточки без явного токена области; новые типы фильтров. Инструмент для
    агента с тем же `commandId` — необязательная ступень v1.1.
  where:
    include:
      - plugins/DashSpec.Plugin.Commands/Commands/DashboardFilterContext.cs
      - plugins/DashSpec.Plugin.Commands/Commands/DashboardCommandRegistryFactory.cs
      - plugins/DashSpec.Plugin.Commands/Commands/DashboardCommandExecutor.cs
      - plugins/DashSpec.Plugin.Commands/Commands/SelectDateFilterCommand.cs
      - plugins/DashSpec.Plugin.Commands/Commands/SelectFieldFilterCommand.cs
      - plugins/DashSpec.Plugin.Commands/Components/DashboardFilterCommandBar.razor
      - plugins/DashSpec.Plugin.Commands/Components/DashboardCommandPalette.razor
      - plugins/DashSpec.Plugin.Commands/Endpoints/DashboardCommandEndpoints.cs
      - src/DashSpec.Modeling.Parse/Toolbar/CommandAliasesParser.fs
      - tests/DashSpec.Core.Tests/CommandAliasesParserTests.cs
    exclude: []

decision:
  what: >-
    Одно состояние — много поверхностей: команды мутируют тот же `FilterState` отчётной сессии, что и
    chips и выбор даты, а после выполнения идёт тот же конвейер обновления. Контекст —
    `DashboardFilterContext` (id отчёта, разобранные определения тулбарных фильтров, текущий
    `FilterState`, коннектор для выборки distinct-значений); реестр —
    `PlatformCommandRegistry<DashboardFilterContext>`; каталог — встроенные дескрипторы `select/date`
    и `select/<alias>` плюс вклады плагинов; команды — `SelectDateFilterCommand`,
    `SelectFieldFilterCommand` и другие, по одному `Execute`. Обработчики поверхностей вызывают
    только `registry.TryExecute(commandId, context)` — без математики фильтров в обработчике.
    Префикс v1 — `/select`; пресеты дат — таблица на стороне хоста, а не ключевые слова `.dashspec`.
    Ядро не парсит slash: опциональный блок `commands` содержит только соответствия alias → id
    фильтра, без блока каталог использует id фильтра как сегмент пути.
  trade_off: ""

alternatives:
  - id: dashspec-owned-slash-parser
    option: Собственный slash-парсер в DashSpec.
    why: Дублирует CommandPlane и ломает паритет с агентом.
  - id: filter-commands-in-spec-dsl
    option: Команды фильтров в DSL спеки.
    why: Два источника правды против модели «фильтры только через bind».
  - id: palette-mutates-sql
    option: Палитра правит SQL напрямую.
    why: Обходит `FilterState` и компилятор bind.
  - id: remote-forge-command-endpoint
    option: Удалённый вызов `POST /commands/execute` хоста Forge.
    why: Хост DashSpec — самостоятельный продукт; берётся тот же паттерн, но реестр локальный.

invariants:
  - id: filter-command.shared-filter-state
    rule: >-
      Команды меняют тот же `FilterState`, что и виджеты тулбара; после `Execute` идёт тот же
      конвейер обновления.
    enforcement: manual
  - id: filter-command.registry-only
    rule: >-
      Обработчики поверхностей (slash-строка, палитра, поверхность агента) вызывают только
      `registry.TryExecute(commandId, context)`.
    enforcement: manual
  - id: filter-command.spec-holds-aliases-only
    rule: >-
      Ядро не парсит slash; опциональный блок `commands` — только соответствие alias → id фильтра.
    enforcement: test
  - id: filter-command.presets-are-host-table
    rule: Пресеты дат — таблица на стороне хоста, а не ключевые слова в `.dashspec`.
    enforcement: manual
  - id: filter-command.toolbar-scope-in-v1
    rule: >-
      Команда v1 меняет только тулбарные фильтры отчёта; `/select` для локальных фильтров карточки
      требует явного токена области и в v1 не входит.
    enforcement: manual
  - id: filter-command.url-state-shared
    rule: >-
      Состояние фильтров сериализуется в строку запроса; команды пишут те же ключи, что и виджеты.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/card/bind-only-filters
    kind: complements
  - target: language/toolbar/spec-ergonomics
    kind: complements
  - target: presentation/layout/toolbar-ref-and-layout-board
    kind: complements
  - target: presentation/filter/scopes-and-toolbar-grouping
    kind: complements
  - target: host/control-center/witdb-settings
    kind: complements
  - target: presentation/commands/date-filter-value-constructor
    kind: complements
  - target: language/document/tab-modules
    kind: complements
  - target: presentation/tooltip/inspect-tooltip-presentation-split
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/DashboardFilterCommandService.cs
        member: DashboardFilterCommandService.TryExecute
      role: enforces
      invariants: [filter-command.shared-filter-state]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/DashboardCommandExecutor.cs
        member: DashboardCommandExecutor.TryExecuteSlashLine
      role: enforces
      invariants: [filter-command.registry-only]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/DashboardCommandRegistryFactory.cs
        member: DashboardCommandRegistryFactory.Create
      role: enforces
      invariants: [filter-command.registry-only]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Commands/Commands/DateFilterPresets.cs
        member: DateFilterPresets.TryResolve
      role: enforces
      invariants: [filter-command.presets-are-host-table]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Toolbar/CommandAliasesParser.fs
        member: CommandAliasesParser
      role: enforces
      invariants: [filter-command.spec-holds-aliases-only]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CommandAliasesParserTests.cs
        member: Parse_commands_block_maps_aliases_to_filter_ids
      role: enforces
      invariants: [filter-command.spec-holds-aliases-only]
---

## Одно состояние, много поверхностей

```text
Spec:   filter app_name … widget = chips
        toolbar usage_date, app_name

Host:   FilterState (SSOT на report session)
          ↑                    ↑
     toolbar widgets      /select app AutoCAD
     (Surface)            (Surface → Registry → Command)
```

## Проводка CommandPlane в хосте DashSpec

| Pattern | DashSpec |
|---------|----------|
| **Context** | `DashboardFilterContext : ICommandContext` — report id, разобранные определения тулбарных фильтров, текущий `FilterState`, коннектор для distinct-значений picker'а |
| **Registry** | `DashboardCommandRegistry` (= `PlatformCommandRegistry<DashboardFilterContext>`) |
| **Catalog** | встроенные дескрипторы `select/date`, `select/<alias>`; слияние вкладов плагинов |
| **Commands** | `SelectDateFilterCommand`, `SelectFieldFilterCommand`, … — по одному `Execute` |

Правило платформы (GUIDERS-ADR-0009): обработчики поверхностей (slash в JS, палитра Blazor, агент)
вызывают только `registry.TryExecute(commandId, context)` — без математики фильтров в обработчике.

## Slash-грамматика (хост, не спека)

Префикс: `/select` (v1). Аргументы разбираются `SlashLineResolver` и механикой ArgTail из CommandPlane.

### Фильтры дат

Цель — первый date-фильтр на тулбаре отчёта (или alias из необязательного блока `commands`).

| Вызов | Эффект |
|-------|--------|
| `/select date today` | `today..today` |
| `/select date last-week` | preset → `-7d..today` |
| `/select date last-month` | preset → календарный предыдущий месяц `YYYY-MM-01..YYYY-MM-last` |
| `/select date 2026-07` | `2026-07-01..2026-07-31` |
| `/select date 2026-07-08..2026-07-15` | явный диапазон (та же грамматика, что `default` фильтра) |

### Полевые фильтры (app, user, …)

Цель — field-фильтр по alias или id фильтра (`app_name`, `user_sam`, …).

| Вызов | Мощность | Эффект |
|-------|----------|--------|
| `/select app AutoCAD` | single | одно значение; нечёткое совпадение; неоднозначность → picker |
| `/select app all` | reset | снять ограничение (разрешены все значения) |
| `/select app [AutoCAD, Revit, Civil 3D]` | multi | список; каждый неоднозначный токен → picker |

Подсказка виджета: `widget = combobox` → по умолчанию single; `widget = chips` → по умолчанию multi.
Команда может переопределить мощность для вызова; модель состояния остаётся «один id фильтра».
Picker использует тот же источник distinct/options, что и chips тулбара (коннектор + привязанная
колонка).

## Поверхности (v1)

| Поверхность | Примечание |
|-------------|------------|
| **Виджеты тулбара** | существующие; без изменений |
| **Командная строка / slash** | ввод `/select …`; автодополнение из каталога |
| **Палитра команд (`Ctrl+K`)** | тот же каталог; подсказка в стиле Forge ([FORGE-ADR-0048](https://github.com/AI-Guiders/agent-forge/blob/main/design/FORGE-ADR-0048-human-primary-surface-and-command-palette.md)) |
| **Агент / MCP** | необязательно в v1.1: инструмент с тем же `commandId` ([FORGE-ADR-0025](https://github.com/AI-Guiders/agent-forge/blob/main/design/FORGE-ADR-0025-human-command-parity.md)) |

Поверхности параллельны — палитра не заменяет тулбар. Control Center
(host/control-center/witdb-settings) — другая ось: настройки, а не состояние фильтров.

## Необязательные alias в спеке (только эргономика)

```text
commands
  date = usage_date
  app = app_name
  user = user_sam
end commands
```

Без блока каталог использует id фильтра как сегмент пути (`/select app_name …`).

## Области

| Область | Поведение |
|---------|-----------|
| **Тулбар отчёта** | цель `/select` по умолчанию |
| **Локальные фильтры карточки** (`filters { … }`, `apply = manual`) | v1: команда меняет только тулбарные фильтры; локальные — через будущее `/select @card …` (не входит в v1) |
| **Встроенная вкладка** (language/document/tab-modules) | контекст = активный модуль отчёта |

## Строка запроса и шаринг

Состояние фильтров сериализуется в строку запроса (существующее поведение хоста). Команды пишут те
же ключи: `/select date last-week` — то же самое, что пользователь выбрал диапазон в виджете даты.

## Волны реализации

| Волна | Объём |
|-------|-------|
| **W0** | ADR + `DashboardFilterContext` + реестр в хосте; без UI |
| **W1** | `SelectDateFilterCommand` + пресеты; slash-строка на странице дашборда |
| **W2** | `SelectFieldFilterCommand` (single / all / multi + picker) |
| **W3** | палитра `Ctrl+K` + необязательные alias `commands { }` в парсере ядра |
| **W4** | инструмент MCP / хук плагина `RegisterCommands` |
| **W5** | конструктор значений дат в CCL (presentation/commands/date-filter-value-constructor, [GUIDERS-ADR-0035](https://github.com/AI-Guiders/guiders-platform/blob/main/docs/adr/GUIDERS-ADR-0035-slash-value-constructors.md)) |

## Связанные документы

- Модель bind фильтров: language/card/bind-only-filters.
- Тултип против фильтра: presentation/tooltip/inspect-tooltip-presentation-split — inspect отвечает
  «что показать», `/select` — «какой срез».

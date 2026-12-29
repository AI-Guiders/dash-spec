---
type: ADR
schema_version: 2
title: "Оболочка хоста как слотовая плоскость — nav-плагин и открытые контент-слоты"
description: >-
  Оболочка хоста — ещё один грид: доска со `scope host` из host-модуля задаёт слоты хрома и тела
  (`content`) и рендерится хостом до плоскости слотов отчёта; в грид кладутся слоты тем же
  механизмом, что и в досках отчёта, а навигация — плагин рендера слота `nav`.
status: accepted
implementation: >-
  Внедрено (по `presentation/layout/assembled-slot-plane`, правило «оболочка — грид из
  host-модуля»): board оболочки — модуль раскладки `scope host`, импорт `import layouts from
  <Namespace>` в host-модуле (`HostProjector.importShellLayout`,
  `src/DashSpec.Modeling.Parse/Document/UnitProjector.fs`); слоты собирает
  `ShellBoardSlotResolver.Resolve` (`src/DashSpec.Execution.Runtime/ShellBoardSlotResolver.cs`) в
  список `ViewerShellSlot` (строка / колонка / спан); без доски — встроенный `host.ds`
  (`HostShellBootstrap`, `DashSpecDefaultShell`). Словарь слотов — `ViewerShellSlotIds`
  (`src/DashSpec.Abstractions/Viewer/IViewerShellChrome.cs`): `brand`, `catalog`, `nav`,
  `external_links`, `help`, `settings`, `spec_dev`, `studio`, `command_bar`, `content` и прежние
  псевдонимы `report_picker`, `dashboard`, `commands`; неизвестный токен — ошибка. Рендер:
  `MainLayout.razor` идёт по `HostShell.ShellSlots` (ряды хрома и `<main class="shell-content">`),
  содержимое ячейки — `HostShellSlot.razor` (ветки `if / else if` по `Slot.SlotId`; `command_bar` и
  `studio` — `DynamicComponent` из реестра компонентов плагинов `DashSpecPluginComponents`).
  Тесты — `tests/DashSpec.Core.Tests/ShellBoardSlotResolverTests.cs` (в том числе
  `Content_slot_is_implicit_full_width_tail_when_not_declared`,
  `Unknown_slot_fails_loud_with_token_and_row`). `HostTopbarLayoutResolver`, `TopbarNav` и
  зашитый `<header class="topbar">` удалены. Не внедрено: scope `HostShell` в `LayoutSlotScope`
  (оболочка в плоскость не входит — `SlotPlaneBuilder`), реестр рендеров слотов оболочки, полосы
  `NavBand` и плагин `DashSpec.Plugin.Nav.Tree` (`nav_tree`) — в коде их нет; сайдбар не является
  колонкой доски: левое меню рисует `Home.razor` (`DashboardSidebar`, контрол стека
  `SidebarComponent`), когда зритель выбрал боковое меню (`sections_nav = sidebar`, по умолчанию);
  резолвер читает только верхние
  ряды доски (`board.Rows`), блоки `nest` / `group` не читаются. Миграция не закончена:
  `DashboardSectionBar` (gate `Tabs.Count > 1`) и `DashboardPagePicker` остались в `Home.razor` и
  `DashSpecEmbeddedReport.razor`, gate `Entries.Count > 1` — в `DashboardCatalogPicker.razor`;
  архитектурный guard (`architecture/host-source-guards.json`, тест
  `Host_sources_respect_architecture_guard_config`) запрещает новые `Count > 1`, а `Home.razor` и
  `DashboardPageController.cs` — в allowlist. Сэмпл остался `samples/demo/layouts/host-topbar.ds`
  (одна строка topbar), файла `layouts/host-shell.ds` нет. Модуля `HostModuleParser` в `src` нет
  (тест `HostModuleParserTests` в `tests/DashSpec.Core.Tests` остался).
language: ru-RU
tags: [dashspec, adr, layout]

dod:
  domain: presentation
  object: layout
  decision: host-shell-slot-plane

boundaries:
  why: >-
    Host-layout со `scope host` (`host/host-shell/dashhost-module`) уже декларирует слоты оболочки
    (`[ catalog ] [ nav ] [ external_links ] [ help settings spec_dev ]`), но
    `HostTopbarLayoutResolver` разворачивал board в плоский список для одной строки topbar —
    геометрия, заявленная в спеке, терялась. Полосы навигации внутри отчёта (вкладки/листы —
    `DashboardSectionBar`, `DashboardPagePicker`) рендерились в теле страницы отдельно и с
    эвристиками `Count > 1` — первая строка таблицы противоречий `host/host/shell-composed-view`.
    Запрос оператора: выбор отчётов и навигация по отчёту — полноценное меню слева; навигационный
    рендер — плагин с первого дня; хост остаётся «тупым»: он даёт раскладку и слоты. Ранняя версия
    вводила «зоны» — отдельный механизм для навигации; отзывается: оболочка уже даёт грид, в этот
    грид можно размещать что угодно — зоны дублировали бы плоскость слотов.
  when: >-
    Применяется к оболочке хоста (host-layout со `scope host`) и к контент-kind'ам, которые в неё
    кладутся. Предшественник — сборка визуальной композиции
    `presentation/layout/assembled-slot-plane`: это решение не вводит собственного поставщика
    навигационных данных, все рендеры потребляют `SlotPlane`. Вне решения: токены карточек (чёткие
    границы, KPI-акцент) — правка `tokens.css`/`cards.css`.
  where:
    include:
      - src/DashSpec.Execution.Runtime/SlotPlaneBuilder.cs
      - src/DashSpec.Execution.Runtime/ShellBoardSlotResolver.cs
      - src/DashSpec.Abstractions/Viewer/IViewerShellChrome.cs
      - src/DashSpec.Host/Configuration/HostShellBootstrap.cs
      - src/DashSpec.Modeling.Parse/Layout/LayoutTypes.fs
      - src/DashSpec.Modeling.Parse/Layout/SlotPlane.fs
      - src/DashSpec.Surface.Blazor/Components/Layout/HostShellSlot.razor
      - src/DashSpec.Surface.Blazor/Components/Layout/MainLayout.razor
      - src/DashSpec.Surface.Blazor/Components/Pages/Home.razor
      - samples/demo/layouts/host-topbar.ds
      - architecture/host-source-guards.json
      - tests/DashSpec.Core.Tests/ShellBoardSlotResolverTests.cs
      - tests/DashSpec.Core.Tests/SlotPlaneBuilderTests.cs
      - tests/DashSpec.Architecture.Tests/HostSourceGuardTests.cs
    exclude: []

decision:
  what: >-
    Оболочка — ещё один грид (изменено решением `presentation/layout/assembled-slot-plane`; в этом
    решении — новый scope `HostShell` единой плоскости слотов рядом с `HostSectionBoard` и
    `HostPageToolbar`): доска — модуль раскладки со `scope host`, импортированный в host-модуль,
    теперь вся оболочка, а не только topbar; в плоскость слотов отчёта она не входит — её слоты
    собирает `ShellBoardSlotResolver`, и хост рендерит её до отчёта. Слот — ячейка доски из
    словаря `ViewerShellSlotIds` (`catalog`, `nav`, `external_links`, `help`, `settings`,
    `spec_dev`, `studio`, `command_bar` плюс `content` и `brand`; неизвестный токен — громкая
    ошибка); placement — те же веса и nest-доски, грамматика не меняется; рендер — dispatch по
    `(scope, content kind)` через реестр рендеров (плагины и built-ins), Host итерирует
    `LayoutSlotDescriptor` по placement без ad-hoc Razor-веток. Новые контент-kind'ы — два, оба не
    о навигации: `content` (тело отчёта; слот `content` в доске = тело рисуется в этой ячейке) и
    `brand` (блок заголовка оболочки). Набор слотов оболочки — закрытый словарь (изменено решением
    `presentation/layout/assembled-slot-plane`; в этом решении набор был открыт — в грид кладётся
    что угодно тем же механизмом, без правки ядра); содержимое слотов `command_bar` и `studio`
    подключается плагинами через реестр компонентов `DashSpecPluginComponents`. Меню слева —
    обычная доска оболочки: узкая колонка с весом `:1`, в которой слоты складываются вертикально;
    «зон» нет, место навигации определяется placement'ом слота. Слот `nav` — плагин с первого
    дня: данные навигации — полосы `NavBand` в `SlotPlane` (узлы-гриды со слотами-`Item` по id
    каталога/табов/страниц; нормативный минимум §2 `host/host/shell-composed-view`:
    `BandKind = portal | section | page`, `ShowMode`, `Items[]`), активный маршрут и busy —
    сессия, а не сборка; рендер — RCL-плагин `DashSpec.Plugin.Nav.Tree` (образец —
    `DashSpec.Plugin.Viz.Builtins`): один `IDashSpecPlugin`, дескриптор `nav_tree`, компонент
    дерева «портал → разделы → листы», сервисы оболочки — инъекцией, знаний о
    `DashboardPageController` и внутренних типах страницы — ноль; реестр рендеров слотов оболочки —
    по образцу `FilterWidgetRegistry` (`presentation/filter/widget-contributor-family`):
    built-in рендеры (`catalog_dropdown`, топбарные ссылки, `content`, `brand`) плюс подключаемые
    дескрипторы плагинов, подмена вида слота — декларация. Миграция прямая и ломающая: удаляются
    `HostTopbarLayoutResolver` и плоский путь topbar-слотов, зашитые `<header class="topbar">` и
    `<TopbarNav>` в `MainLayout`, `DashboardSectionBar` / `DashboardPagePicker` в теле `Home.razor`
    с gate `Count > 1`, gate `Entries.Count > 1` в `DashboardCatalogPicker`. Слот `content`, не
    объявленный в доске, неявно занимает следующую строку всей ширины; без доски — встроенный
    `host.ds`; неизвестный слот — громкая ошибка (изменено решением
    `presentation/layout/assembled-slot-plane`; в этом решении host-модуль без shell-доски со
    слотом `content` — ошибка компиляции с читаемым сообщением и ссылкой на образец).
  trade_off: >-
    Миграция ломающая и идёт без переходной прослойки: сборка `SlotPlane` идёт первой, рендеры
    сразу потребляют граф. Хост-части спек (`demo.ds`, `layouts/host-topbar.ds`) переезжают на
    новую доску за один шаг.

alternatives:
  - id: shell-zones-as-separate-mechanism
    option: "«Зоны» — отдельный механизм навигации (ранняя версия этого решения)."
    why: >-
      Параллельный механизм рядом с уже существующей плоскостью слотов — второй способ думать об
      одном.
  - id: portal-sidebar-as-presentation-property
    option: "`presentation { portal = sidebar }` в host-модуле."
    why: >-
      Геометрия — не «оформление»; место ей — доска.
  - id: sidebar-hardcoded-in-main-layout
    option: "Сайдбар, зашитый в `MainLayout`."
    why: >-
      Хост перестаёт быть тупым; каждый новый вид навигации — правка ядра.
  - id: sidebar-as-widget
    option: "Сайдбар как widget."
    why: >-
      Widget — контрол (`language/report/author-navigation-surface`); навигация — полоса, не
      контрол.
  - id: proto-composer-as-transitional-layer
    option: "Proto-композер / `INavBandsSource` как переходная прослойка."
    why: >-
      Одноразовый код; сборка `SlotPlane` (`presentation/layout/assembled-slot-plane`) идёт
      первой — рендеры сразу потребляют граф.

invariants:
  - id: host-shell.dispatch-by-registry
    rule: >-
      Host итерирует `LayoutSlotDescriptor` по placement; рендер слота — dispatch по
      `(scope, content kind)` через реестр рендеров, без ad-hoc Razor-веток.
    enforcement: manual
  - id: host-shell.sidebar-is-a-plain-board-column
    rule: >-
      Сайдбар — не концепция и не «зона»: узкая колонка с весом `:1` в обычной доске оболочки, где
      слоты складываются вертикально; место навигации определяется placement'ом слота.
    enforcement: manual
  - id: host-shell.shell-slot-dictionary
    rule: >-
      Слоты оболочки — закрытый словарь `ViewerShellSlotIds` (`brand`, `catalog`, `nav`,
      `external_links`, `help`, `settings`, `spec_dev`, `studio`, `command_bar`, `content` и прежние
      псевдонимы `report_picker`, `dashboard`, `commands`); неизвестный токен в доске — громкая
      ошибка; содержимое слотов `command_bar` и `studio` подключается плагинами через реестр
      компонентов (изменено решением `presentation/layout/assembled-slot-plane`).
    enforcement: test
  - id: host-shell.nav-is-a-plugin
    rule: >-
      Данные навигации — полосы `NavBand` в `SlotPlane`; рендер слота `nav` — плагин (`nav_tree`)
      без знаний о `DashboardPageController` и внутренних типах страницы.
    enforcement: manual
  - id: host-shell.content-slot-implicit-tail
    rule: >-
      Слот `content`, не объявленный в доске, неявно занимает следующую строку всей ширины; без
      доски — встроенный `host.ds`; неизвестный слот — громкая ошибка (изменено решением
      `presentation/layout/assembled-slot-plane`).
    enforcement: test
  - id: host-shell.single-navigation-place
    rule: >-
      Полосы навигации рисует рендер слота `nav` — единственное место навигации; эвристики
      `Count > 1` не возвращаются.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/layout/unified-slot-plane
    kind: extends
  - target: presentation/layout/assembled-slot-plane
    kind: extends
  - target: presentation/layout/board-weights-and-filter-place
    kind: extends
  - target: presentation/layout/board-nest
    kind: extends
  - target: host/host-shell/dashhost-module
    kind: extends
  - target: host/host/shell-composed-view
    kind: complements
  - target: language/report/author-navigation-surface
    kind: complements
  - target: plugins/viz/vertical-viz-plugins
    kind: complements
  - target: presentation/filter/widget-plugins
    kind: complements
  - target: presentation/filter/widget-contributor-family
    kind: complements
  - target: language/syntax/single-unit-file-type
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/SlotPlaneBuilder.cs
        member: SlotPlaneBuilder
      role: subject
      invariants:
        - host-shell.nav-is-a-plugin
        - host-shell.sidebar-is-a-plain-board-column
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ShellBoardSlotResolver.cs
        member: ShellBoardSlotResolver
      role: enforces
      invariants:
        - host-shell.shell-slot-dictionary
        - host-shell.content-slot-implicit-tail
    - anchor:
        family: code
        file: src/DashSpec.Host/Configuration/HostShellBootstrap.cs
        member: HostShellBootstrap
      role: enforces
      invariants: [host-shell.content-slot-implicit-tail]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Viewer/IViewerShellChrome.cs
        member: ViewerShellSlotIds
      role: subject
      invariants: [host-shell.shell-slot-dictionary]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Layout/HostShellSlot.razor
        member: HostShellSlot
      role: subject
      invariants: [host-shell.dispatch-by-registry]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Layout/MainLayout.razor
      role: subject
      invariants: [host-shell.sidebar-is-a-plain-board-column]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutTypes.fs
        member: LayoutScope
      role: subject
      invariants: [host-shell.shell-slot-dictionary]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ShellBoardSlotResolverTests.cs
        member: Chrome_slots_fit_content_and_spacers_share_free_space_by_weight
      role: subject
      invariants: [host-shell.sidebar-is-a-plain-board-column]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ShellBoardSlotResolverTests.cs
        member: Content_slot_is_implicit_full_width_tail_when_not_declared
      role: enforces
      invariants: [host-shell.content-slot-implicit-tail]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ShellBoardSlotResolverTests.cs
        member: Unknown_slot_fails_loud_with_token_and_row
      role: enforces
      invariants: [host-shell.shell-slot-dictionary]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/HostSourceGuardTests.cs
        member: Host_sources_respect_architecture_guard_config
      role: enforces
      invariants: [host-shell.single-navigation-place]
---

**Устарело:** `HostTopbarLayoutResolver`, `TopbarNav` и зашитый `<header class="topbar">` удалены. Отменено или не внедрено: `NavBand`, плагин `nav_tree` и scope `HostShell`. Действует: полосы навигации рисует рендер слота `nav`.

## Понятия оболочки

| Понятие | Значение для оболочки |
|---------|----------------------|
| Scope | В решении — `HostShell` (рядом с `HostSectionBoard`, `HostPageToolbar`). Сейчас отдельного scope нет: оболочка вне плоскости отчёта (`LayoutSlotScope` в `src/DashSpec.Modeling.Parse/Layout/SlotPlane.fs`), её слоты собирает `ShellBoardSlotResolver` — `presentation/layout/assembled-slot-plane` |
| Доска | Существующий host-layout со `scope host` — теперь **вся** оболочка, а не только topbar |
| Слот | Ячейка board из словаря `ViewerShellSlotIds`: `brand`, `catalog`, `nav`, `external_links`, `help`, `settings`, `spec_dev`, `studio`, `command_bar`, `content` (псевдонимы `report_picker`, `dashboard`, `commands`) |
| Placement | Те же веса (`presentation/layout/board-weights-and-filter-place`) и nest-доски (`presentation/layout/board-nest`) — **грамматика не меняется**; сейчас резолвер оболочки читает ряды доски: слоты хрома — по контенту, `[]` — резинка, `content` — жадный |
| Рендер | Dispatch по `(scope, content kind)` через реестр рендеров — плагины и built-ins (`plugins/viz/vertical-viz-plugins` / `presentation/filter/widget-plugins` паттерн) |

Сейчас (по коду): слоты доски итерирует `MainLayout.razor`, содержимое ячейки рисует
`HostShellSlot.razor` ветками `if / else if` по `Slot.SlotId`
(`src/DashSpec.Surface.Blazor/Components/Layout`); реестра рендеров слотов оболочки нет.

## Меню слева = обычная доска оболочки

```text
scope host

[ shell_side:1 shell_main:3 ]

nest shell_side
  [ brand ]
  [ catalog ]
  [ nav ]
end nest

nest shell_main
  [ external_links help settings spec_dev ]
  [ content ]
end nest
```

Сайдбар — не концепция, а узкая колонка с весом `:1`, в которой слоты складываются вертикально.
Никаких «зон»: место навигации определяется placement'ом слота.

Сейчас (по коду): левое меню рисует `Home.razor` (`DashboardSidebar`, контрол стека
`SidebarComponent`), когда зритель выбрал боковое меню (`sections_nav = sidebar`, по умолчанию);
резолвер оболочки читает только
верхние ряды доски (`board.Rows`), колонка с `nest` из примера пока не собирается.

## Прямая миграция (ломающая; авторы спек — только мы)

| Удаляется | Взамен |
|-----------|--------|
| `HostTopbarLayoutResolver` и плоский путь topbar-слотов | Резолвер грамматики оболочки |
| Зашитые `<header class="topbar">` + `<TopbarNav>` в `MainLayout` | Грид оболочки из доски + реестр рендеров |
| `DashboardSectionBar` / `DashboardPagePicker` в теле `Home.razor` (gate `Count > 1`) | Полосы рисует рендер слота `nav` — единственное место навигации |
| Gate `Entries.Count > 1` в `DashboardCatalogPicker` | Дерево `nav_tree` рисует то, что объявлено; прятать — решение автора доски |
| `samples/demo` host-части (`demo.ds`, `layouts/host-topbar.ds`) | Доска из примера выше (`layouts/host-shell.ds`) |

Сейчас (по коду): `HostTopbarLayoutResolver`, `TopbarNav` и зашитый `<header class="topbar">` удалены;
`DashboardSectionBar` (gate `Tabs.Count > 1`) и `DashboardPagePicker` остались в `Home.razor` и
`DashSpecEmbeddedReport.razor`, gate `Entries.Count > 1` — в `DashboardCatalogPicker.razor`; новые
вхождения `Count > 1` запрещены архитектурным guard (`architecture/host-source-guards.json`),
`Home.razor` и `DashboardPageController.cs` — в allowlist; сэмпл остался
`samples/demo/layouts/host-topbar.ds`, файла `layouts/host-shell.ds` нет.

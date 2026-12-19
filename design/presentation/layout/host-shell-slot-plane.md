---
type: ADR
schema_version: 2
title: "Оболочка хоста как слотовая плоскость — nav-плагин и открытые контент-слоты"
description: >-
  Оболочка хоста — новый scope единой плоскости слотов: доска со `scope host` задаёт грид всей
  оболочки, в который тем же механизмом кладутся любые контент-kind'ы, а навигация — плагин.
status: accepted
implementation: >-
  В коде есть: словарь слотов оболочки `ViewerShellSlotIds` (включая `brand`, `content`, `nav`),
  резолвер доски оболочки `ShellBoardSlotResolver` с тестами, компоненты `HostShellSlot.razor` и
  `MainLayout.razor` в `src/DashSpec.Surface.Blazor/Components/Layout/`, `SlotPlaneBuilder`
  (`src/DashSpec.Execution.Runtime/SlotPlaneBuilder.cs`), `scope host` в сэмпле
  `samples/demo/layouts/host-topbar.ds`. Не найдены: scope `HostShell` под этим именем (в Razor
  так называется injected-сервис `IViewerShellChrome`), `NavBand`, плагин
  `DashSpec.Plugin.Nav.Tree`, дескриптор `nav_tree`, а также старые `HostTopbarLayoutResolver` и
  `TopbarNav` (удалены). Расхождения с текстом: рендер слота — цепочка `if / else if` по
  `Slot.SlotId` внутри `HostShellSlot.razor`, а не реестр рендеров с подключаемыми дескрипторами;
  `SlotPlaneBuilder` прямо исключает грид оболочки из плоскости (правка §2 решения
  `presentation/layout/assembled-slot-plane`) — оболочку собирает `ShellBoardSlotResolver`;
  `DashboardTabBar` и `DashboardPagePicker` по-прежнему рисуются в теле `Home.razor`
  (`Components/Pages/Home.razor`), строка `Page.Session.Document.Tabs.Count > 1` стоит в
  allowlist `architecture/host-source-guards.json`; сэмпл остался `layouts/host-topbar.ds` с одной
  строкой topbar, файла `host-shell.ds` нет; тест
  `Content_slot_is_implicit_full_width_tail_when_not_declared` фиксирует, что слот `content`
  добавляется молча, если доска его не объявила, — тогда как по тексту это ошибка компиляции.
  Gate `Entries.Count > 1` в `DashboardCatalogPicker` и место разбора host-модуля (модуля
  `HostModuleParser` в `src` с таким именем нет, тест `HostModuleParserTests` остался) не
  проверялись.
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
    `DashboardTabBar`, `DashboardPagePicker`) рендерились в теле страницы отдельно и с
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
      - src/DashSpec.Surface.Blazor/Components/Layout/HostShellSlot.razor
      - src/DashSpec.Surface.Blazor/Components/Layout/MainLayout.razor
      - src/DashSpec.Modeling.Parse/Layout/LayoutTypes.fs
      - samples/demo/layouts/host-topbar.ds
      - tests/DashSpec.Core.Tests/ShellBoardSlotResolverTests.cs
      - tests/DashSpec.Core.Tests/SlotPlaneBuilderTests.cs
      - tests/DashSpec.Architecture.Tests/HostSourceGuardTests.cs
    exclude: []

decision:
  what: >-
    Оболочка — новый scope единой плоскости слотов: scope `HostShell` рядом с `HostTabBoard` и
    `HostPageToolbar`; доска — существующий host-layout со `scope host`, теперь вся оболочка, а
    не только topbar; слот — ячейка доски (словарь слотов `catalog`, `nav`, `external_links`,
    `help`, `settings`, `spec_dev` плюс новые контент-kind'ы); placement — те же веса и
    nest-доски, грамматика не меняется; рендер — dispatch по `(scope, content kind)` через реестр
    рендеров (плагины и built-ins), Host итерирует `LayoutSlotDescriptor` по placement без ad-hoc
    Razor-веток. Новые контент-kind'ы — два, оба не о навигации: `content` (тело отчёта; слот
    `content` в доске = тело рисуется в этой ячейке) и `brand` (блок заголовка оболочки). Набор
    контент-kind'ов оболочки открыт: в грид кладётся что угодно (навигация, тело, вертикальные
    фильтр-виджеты, KPI-полоса, текстовая панель) тем же механизмом, без правки ядра. Меню слева —
    обычная доска оболочки: узкая колонка с весом `:1`, в которой слоты складываются вертикально;
    «зон» нет, место навигации определяется placement'ом слота. Слот `nav` — плагин с первого
    дня: данные навигации — полосы `NavBand` в `SlotPlane` (узлы-гриды со слотами-`Item` по id
    каталога/табов/страниц; нормативный минимум §2 `host/host/shell-composed-view`:
    `BandKind = portal | section | page`, `ShowMode`, `Items[]`), активный маршрут и busy —
    сессия, а не сборка; рендер — RCL-плагин `DashSpec.Plugin.Nav.Tree` (образец —
    `DashSpec.Plugin.Viz.Builtins`): один `IDashSpecPlugin`, дескриптор `nav_tree`, компонент
    дерева «портал → разделы → листы», сервисы оболочки — инъекцией, знаний о
    `DashboardPageController` и внутренних типах страницы — ноль; реестр рендеров слотов оболочки
    — по образцу `FilterWidgetRegistry` (`presentation/card/chrome-and-filter-widget-families`):
    built-in рендеры (`catalog_dropdown`, топбарные ссылки, `content`, `brand`) плюс подключаемые
    дескрипторы плагинов, подмена вида слота — декларация. Миграция прямая и ломающая: удаляются
    `HostTopbarLayoutResolver` и плоский путь topbar-слотов, зашитые `<header class="topbar">` и
    `<TopbarNav>` в `MainLayout`, `DashboardTabBar` / `DashboardPagePicker` в теле `Home.razor`
    с gate `Count > 1`, gate `Entries.Count > 1` в `DashboardCatalogPicker`. Host-модуль без
    shell-доски со слотом `content` — ошибка компиляции с читаемым сообщением и ссылкой на
    образец; тихих fallback'ов нет.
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
    enforcement: test
  - id: host-shell.open-content-kinds
    rule: >-
      Набор контент-kind'ов оболочки открыт: новый вид кладётся в грид тем же механизмом (слот плюс
      дескриптор в реестре рендеров), без правки ядра.
    enforcement: manual
  - id: host-shell.nav-is-a-plugin
    rule: >-
      Данные навигации — полосы `NavBand` в `SlotPlane`; рендер слота `nav` — плагин (`nav_tree`)
      без знаний о `DashboardPageController` и внутренних типах страницы.
    enforcement: manual
  - id: host-shell.missing-content-slot-is-error
    rule: >-
      Host-модуль без shell-доски со слотом `content` — ошибка компиляции с читаемым сообщением;
      тихих fallback'ов нет.
    enforcement: manual
  - id: host-shell.single-navigation-place
    rule: >-
      Полосы навигации рисует рендер слота `nav` — единственное место навигации; эвристики
      `Count > 1` не возвращаются.
    enforcement: static-analysis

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
  - target: presentation/card/chrome-and-filter-widget-families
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
        - host-shell.sidebar-is-a-plain-board-column
        - host-shell.missing-content-slot-is-error
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Viewer/IViewerShellChrome.cs
        member: ViewerShellSlotIds
      role: enforces
      invariants: [host-shell.open-content-kinds]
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
      invariants: [host-shell.open-content-kinds]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ShellBoardSlotResolverTests.cs
        member: Chrome_slots_fit_content_and_spacers_share_free_space_by_weight
      role: enforces
      invariants: [host-shell.sidebar-is-a-plain-board-column]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ShellBoardSlotResolverTests.cs
        member: Content_slot_is_implicit_full_width_tail_when_not_declared
      role: subject
      invariants: [host-shell.missing-content-slot-is-error]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/HostSourceGuardTests.cs
        member: Host_sources_respect_architecture_guard_config
      role: enforces
      invariants: [host-shell.single-navigation-place]
---

## Понятия оболочки

| Понятие | Значение для оболочки |
|---------|----------------------|
| Scope | `HostShell` (рядом с `HostTabBoard`, `HostPageToolbar`) |
| Доска | Существующий host-layout со `scope host` — теперь **вся** оболочка, а не только topbar |
| Слот | Ячейка board: словарь слотов (`catalog`, `nav`, `external_links`, `help`, `settings`, `spec_dev`) + новые контент-kind'ы |
| Placement | Те же веса (`presentation/layout/board-weights-and-filter-place`) и nest-доски (`presentation/layout/board-nest`) — **грамматика не меняется** |
| Рендер | Dispatch по `(scope, content kind)` через реестр рендеров — плагины и built-ins (`plugins/viz/vertical-viz-plugins` / `presentation/filter/widget-plugins` паттерн) |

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

## Прямая миграция (ломающая; авторы спек — только мы)

| Удаляется | Взамен |
|-----------|--------|
| `HostTopbarLayoutResolver` и плоский путь topbar-слотов | Резолвер грамматики оболочки |
| Зашитые `<header class="topbar">` + `<TopbarNav>` в `MainLayout` | Грид оболочки из доски + реестр рендеров |
| `DashboardTabBar` / `DashboardPagePicker` в теле `Home.razor` (gate `Count > 1`) | Полосы рисует рендер слота `nav` — единственное место навигации |
| Gate `Entries.Count > 1` в `DashboardCatalogPicker` | Дерево `nav_tree` рисует то, что объявлено; прятать — решение автора доски |
| `samples/demo` host-части (`demo.ds`, `layouts/host-topbar.ds`) | Доска из примера выше (`layouts/host-shell.ds`) |

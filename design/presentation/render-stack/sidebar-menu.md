---
type: ADR
schema_version: 2
title: "Меню — это боковая навигация отчёта: SidebarComponent, без новой роли"
description: >-
  Роль меню рендер-стека уже есть — SidebarComponent (StackSidebarContext): три уровня «запись → секции →
  страницы». Control Center пользуется тем же компонентом; My view переименовывает виды в страницы.
status: draft
language: ru-RU
tags: [dashspec, adr, render-stack, presentation]

dod:
  domain: presentation
  object: render-stack
  decision: sidebar-menu

boundaries:
  why: >-
    В отчётах левое меню уже работает: `Home.razor` при `UsesSidebarNavigation=true` рендерит
    `DashboardSidebar` → `DynamicComponent Type="StackControls.SidebarComponent"` → `RadzenSidebar`
    (`RadzenPanelMenu`): группы каталога → записи → секции активной записи → страницы активной секции
    (`RadzenSidebar.razor`: `EntryNode`, `SectionsFor`, `PagesFor`). То есть три уровня у роли
    `StackSidebarContext` (`Entries`/`Groups`, секции, `Pages`) уже есть, и это ровно
    `report → section → page`. Черновик `menu-role-without-business` вводил под это новую роль
    `MenuComponent` с графом `MenuGraph` и упразднял `SidebarComponent`/`SectionBarComponent` — новый
    контракт поверх уже работающего, без нужды. Control Center при этом рисовал левое меню сам:
    `<nav class="admin-list">` в `Admin.razor`, CSS `.admin-*` — в
    `plugins/stack/DashSpec.Stack.Radzen/wwwroot/css/parts/layout.css`. My view показывал виды
    отдельными секциями (`section bar`, `section line`…), то есть не отчётной механикой
    (`section → page`).
  when: >-
    Применяется к левому меню Control Center (`/admin`: разделы реестра `ControlCenterSections`) и к
    навигации встроенного отчёта «My view» (его виды — страницы). Не применяется к полосе секций в
    отчётах без sidebar и в `DashSpecEmbeddedReport` (`SectionBarComponent`, `DashboardSectionBar`,
    `DashboardPagePicker`) — она остаётся как есть.
  where:
    include:
      - plugins/DashSpec.Plugin.Admin/Components/Pages/Admin.razor
      - plugins/DashSpec.Plugin.Admin/AdminPlugin.cs
      - plugins/stack/DashSpec.Stack.Radzen/wwwroot/css/parts/layout.css
      - plugins/stack/DashSpec.Stack.Radzen/Components/RadzenSidebar.razor
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardSidebar.razor
      - plugins/DashSpec.Plugin.Input/stdlib/input/my_view.ds
      - plugins/DashSpec.Plugin.Input/stdlib/input/my_view_texts.ds
      - tests/DashSpec.Host.E2E/NavigationSidebarProbeTests.cs
    exclude: []

decision:
  what: >-
    Отдельной роли «меню» не заводится: `SidebarComponent` (контракт `StackSidebarContext`:
    `Entries`/`Groups`, секции активной записи, `Pages` — страницы активной секции)
    и есть меню — одна роль на отчёты и Control Center, рисует стек (`RadzenSidebar`). Control
    Center собирает тот же `StackSidebarContext`: запись — сам Control Center, секции — разделы
    `Contributors.ControlCenterSections` (в порядке реестра), `Pages` — страницы выбранного
    раздела (у «My view»), выбор — переход на `/admin/{раздел}` (и `/admin/{раздел}/{страница}`),
    активность — по адресу (пункт активен, если его адрес совпал с текущим). «My view»
    переводится с секций-вкладок на отчётную механику: одна секция и страницы (`page bar`,
    `page line`, …, `page interface`) — тогда его виды показываются тем же sidebar'ом третьим
    уровнем, как страницы отчёта. `MenuComponent`/`MenuGraph`/`StackMenuContext` из черновика
    `menu-role-without-business` не вводятся; `SidebarComponent` и `SectionBarComponent` остаются.
  trade_off: >-
    Стек остаётся знающим типы каталога/секций/страниц (`StackSidebarContext`), и политика
    `ViewerMenuPolicy` (SectionsMode, CollapseDuplicateSection) в `RadzenSidebar` не переезжает —
    это принятая цена, чтобы меню было одним уже работающим компонентом. Control Center получает
    отчётную навигацию: разделы = секции, страницы My view = страницы; отдельный список меню
    (`<nav class="admin-list">`) удаляется вместе с его CSS.

alternatives:
  - id: generic-menu-role
    option: Ввести новую роль MenuComponent с графом пунктов (MenuGraph на Graph<>) — черновик
      menu-role-without-business.
    why: >-
      Новый контракт поверх уже работающей отчётной навигации: SidebarComponent уже рисует три
      уровня (запись → секции → страницы), а MenuGraph пришлось бы наполнять и валидировать в
      каждом вызывающем ради того же результата.
  - id: keep-control-center-own-menu
    option: Оставить самописное `<nav class="admin-list">` в Admin.razor.
    why: >-
      Второй хром навигации в продуктовом плагине, CSS которого лежит в файле стека; вид меню не
      привязан к роли стека.
  - id: my-view-sections-not-pages
    option: Оставить My view секциями (как сейчас), а меню Control Center — из разделов.
    why: >-
      Тогда у My view навигация не отчётная (`section → page`), и третий уровень sidebar'а
      (страницы) не задействовать; выбранная форма не совпадает с механикой отчётов.

invariants:
  - id: sidebar-menu.single-role
    rule: >-
      Роль меню одна — `SidebarComponent` (StackSidebarContext); отдельной роли меню
      (MenuComponent, MenuGraph, «меню настроек») нет.
    enforcement: manual
  - id: sidebar-menu.control-center-uses-report-nav
    rule: >-
      Левое меню /admin рисует `DynamicComponent Type="StackControls.SidebarComponent"`; Admin.razor
      не содержит разметки пунктов (`admin-list*`) и своих CSS-классов меню; `StackSidebarContext`
      собирается из `ControlCenterSections` (секции — разделы в порядке реестра).
    enforcement: test
  - id: sidebar-menu.my-view-is-pages
    rule: >-
      Виды «My view» — страницы (`page … end page`) одной секции, а не отдельные секции; выбор
      вида — `page` отчётной механики.
    enforcement: test
  - id: sidebar-menu.active-by-address
    rule: >-
      Активность пункта меню не хранится в пункте: пункт активен, когда его адрес совпал с текущим
      адресом (/admin/{раздел}, /admin/{раздел}/{страница}).
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
implementation_after: []
related:
  - target: presentation/render-stack/stack-choice-and-theme-token
    kind: extends
  - target: host/control-center/plugin-owned-sections
    kind: complements
  - target: presentation/layout/host-shell-slot-plane
    kind: complements

code_correspondence:
  anchors: []
---

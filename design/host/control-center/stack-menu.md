---
type: ADR
schema_version: 2
title: "Меню Control Center — тот же SidebarComponent, что и в отчётах"
description: >-
  Левое меню /admin собирает StackSidebarContext из ControlCenterSections (разделы — секции,
  страницы My view — страницы) и рисует ролью SidebarComponent стека; самописное меню и его CSS
  уходят из Admin.razor и layout.css стека.
status: draft
language: ru-RU
tags: [dashspec, adr, control-center, render-stack]

dod:
  domain: host
  object: control-center
  decision: stack-menu

boundaries:
  why: >-
    Control Center (/admin) рисует левое меню сам: `<nav class="admin-list">` с `<ul><li><a>` и
    классами `is-active`/`admin-list-title`/`admin-list-desc` в Admin.razor
    (plugins/DashSpec.Plugin.Admin/Components/Pages/Admin.razor), а стили `.admin-shell`,
    `.admin-list*`, `.admin-data*`, `.admin .field/.btn/.input` — в файле стека Radzen
    (plugins/stack/DashSpec.Stack.Radzen/wwwroot/css/parts/layout.css, блок «Control Center»).
    В отчётах левое меню уже рисует стек: `DashboardSidebar` → `DynamicComponent
    Type="StackControls.SidebarComponent"` → `RadzenSidebar` (RadzenPanelMenu) с тремя уровнями
    `StackSidebarContext` (`Entries`/`Groups`, секции активной записи, `Pages` — страницы активной
    секции). Значит `Sidebar` и есть меню: отдельная роль меню не нужна
    (presentation/render-stack/sidebar-menu), Control Center — такой же её потребитель, как
    навигация отчётов.
  when: >-
    Применяется к странице /admin и /admin/{SectionId}: навигация по разделам Control Center
    (список ControlCenterSections из IDashSpecContributorRegistry), включая страницы встроенного
    модуля раздела (My view). Не применяется к содержимому раздела (компонент секции или
    встроенный модуль) и к выбору хрома навигации в отчётах (`sections_nav` — зрительская
    настройка, см. presentation/render-stack/sidebar-menu): меню Control Center остаётся
    боковым, а встроенный в него отчёт получает `HostProvidesNavigation=true` и своих полос не
    рисует.
  where:
    include:
      - plugins/DashSpec.Plugin.Admin/Components/Pages/Admin.razor
      - plugins/DashSpec.Plugin.Admin/DashSpec.Plugin.Admin.csproj
      - plugins/DashSpec.Plugin.Admin/AdminPlugin.cs
      - plugins/DashSpec.Plugin.Admin/Components/AdminHead.razor
      - plugins/DashSpec.Plugin.Admin/wwwroot/**
      - plugins/stack/DashSpec.Stack.Radzen/wwwroot/css/parts/layout.css
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashSpecEmbeddedReport.razor
      - src/DashSpec.Host/Components/ControlCenter/HostAdminSection.razor
      - tests/DashSpec.Host.E2E/NavigationSidebarProbeTests.cs
    exclude: []

decision:
  what: >-
    Меню разделов Control Center рисует роль стека `SidebarComponent` (контракт
    `StackSidebarContext`) — тот же компонент, что и в отчётах. Admin.razor собирает
    `StackSidebarContext` из `Contributors.ControlCenterSections`: одна запись — сам Control
    Center, секции — разделы (Id, Title, Description) в порядке реестра, `Pages` — страницы
    выбранного раздела (у My view — его `page`), активность — по адресу; выбор раздела/страницы —
    переход на `/admin/{раздел}` (и `/admin/{раздел}/{страница}`). Страница не содержит `<nav>` и
    классов пунктов; колонки «список | данные» (`admin-shell`) и стили содержимого страницы
    (`.admin`, `.admin-header`, `.admin-data`, `.admin .field/.btn/.input/.row/...`) — стили
    страницы: переезжают из layout.css стека в собственные ассеты плагина Admin (wwwroot +
    head-компонент по образцу InputHead), блок «Control Center» из layout.css стека удаляется.
    Страница, маршруты /admin и /admin/{SectionId}, реестр секций, порядок пунктов по порядку
    регистрации и правило «первая секция — маршрут по умолчанию» остаются за
    DashSpec.Plugin.Admin (host/control-center/plugin-owned-sections). Встроенный отчёт получает
    `HostProvidesNavigation=true` (Admin.razor для модуля раздела, HostAdminSection.razor для
    самодиагностики) и не рисует своих полос секций/страниц: навигацию несёт меню Control Center
    независимо от зрительской настройки `sections_nav`.
  trade_off: >-
    Control Center получает отчётную навигацию: разделы — секции, страницы My view — страницы;
    стек рисует меню тем же `RadzenSidebar`. Плагин Admin строит `StackSidebarContext` вручную; вид
    пункта, отступов, подсветки и вложенности определяет стек — смена стека меняет вид меню. Из
    layout.css стека выносится блок, которым управляет страница; зато второй стек больше не
    наследует чужие .admin-* классы, а у меню один владелец.

alternatives:
  - id: keep-handwritten-menu
    option: Оставить самописное меню в Admin.razor и стили в layout.css стека.
    why: >-
      Хром поверхности рисует продуктовый плагин, а вид пункта задан CSS стека; второй стек
      обязан переопределять .admin-list-*, и один экран держит двух владельцев выражения.
  - id: radzen-directly-in-admin
    option: Подключить RadzenPanelMenu прямо в Admin.razor (своя разметка на Radzen-компонентах).
    why: >-
      Продуктовый плагин знает визуальный язык (Radzen) и не переключается на стек по
      host-модулю; при смене стека Control Center остаётся Radzen-островом.
  - id: separate-menu-role
    option: Завести отдельную роль меню (MenuComponent + MenuGraph) для Control Center.
    why: >-
      В отчётах уже работает SidebarComponent с тремя уровнями (запись → секции → страницы) —
      см. presentation/render-stack/sidebar-menu; новая роль поверх работающей не нужна.

invariants:
  - id: control-center.menu-rendered-by-stack-role
    rule: >-
      Левое меню /admin рисует SidebarComponent активного стека (`StackSidebarContext`); Admin.razor
      не содержит разметки пунктов (admin-list-title, admin-list-desc, is-active), а только строит
      контекст из ControlCenterSections.
    enforcement: test
  - id: control-center.no-admin-classes-in-stack-css
    rule: >-
      Классы Control Center (.admin, .admin-shell, .admin-list*, .admin-data*, .admin .field и
      т. п.) не определены в wwwroot/css/parts/layout.css стека; страница подключает свои стили
      собственным head-компонентом плагина Admin.
    enforcement: test
  - id: control-center.nav-item-action-is-navigation
    rule: >-
      Выбор раздела — переход на /admin/{SectionId}, страницы My view — /admin/{SectionId}/{PageId};
      неизвестный SectionId, как и раньше, откатывается на первую секцию; /admin открывает первую
      секцию.
    enforcement: test
  - id: control-center.nav-order-is-registry-order
    rule: >-
      Порядок разделов в меню совпадает с порядком регистрации секций в
      IDashSpecContributorRegistry; своего списка секций у страницы нет.
    enforcement: test
  - id: control-center.embedded-report-carries-host-navigation
    rule: >-
      Отчёт, встроенный в Control Center (модуль раздела или самодиагностика), получает
      `HostProvidesNavigation=true` и не рисует собственных полос секций/страниц; меню Control Center
      остаётся боковым при любом значении зрительской настройки `sections_nav`.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
implementation_after:
  - presentation/render-stack/sidebar-menu
related:
  - target: presentation/render-stack/sidebar-menu
    kind: extends
  - target: host/control-center/plugin-owned-sections
    kind: extends
  - target: host/control-center/witdb-settings
    kind: complements

code_correspondence:
  anchors: []
---

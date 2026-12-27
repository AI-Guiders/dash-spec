---
type: ADR
schema_version: 2
title: "Меню Control Center рисует роль меню активного рендер-стека"
description: >-
  Левое меню /admin строится как граф пунктов из ControlCenterSections и рисуется MenuComponent
  активного стека; стили Control Center уезжают из layout.css стека в ассеты плагина Admin.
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
    (plugins/stack/DashSpec.Stack.Radzen/wwwroot/css/parts/layout.css, блок «Control Center
    (host/control-center/witdb-settings) — List | Data like Forge/GH settings»). Вид пункта —
    визуальное выражение, но хозяина у него нет: разметка и классы активности зашиты в
    продуктовый плагин, CSS — в чужом файле стека. По
    presentation/render-stack/stack-choice-and-theme-token (render-stack.one-owner-per-surface) на
    поверхности один хозяин хрома; роль меню стека MenuComponent
    (presentation/render-stack/menu-role-without-business) даёт стековую реализацию меню на
    графе пунктов. Control Center — такой же её потребитель, как навигация отчётов.
  when: >-
    Применяется к странице /admin и /admin/{SectionId}: навигация по разделам Control Center
    (список ControlCenterSections из IDashSpecContributorRegistry). Не применяется к содержимому
    раздела (компонент секции или встроенный модуль) и к навигации по секциям отчёта внутри
    встроенного модуля — она остаётся за его страницей и стеком.
  where:
    include:
      - plugins/DashSpec.Plugin.Admin/Components/Pages/Admin.razor
      - plugins/DashSpec.Plugin.Admin/DashSpec.Plugin.Admin.csproj
      - plugins/DashSpec.Plugin.Admin/AdminPlugin.cs
      - plugins/DashSpec.Plugin.Admin/Components/AdminHead.razor
      - plugins/DashSpec.Plugin.Admin/wwwroot/**
      - plugins/stack/DashSpec.Stack.Radzen/wwwroot/css/parts/layout.css
      - tests/DashSpec.Host.E2E/NavigationSidebarProbeTests.cs
    exclude: []

decision:
  what: >-
    Меню разделов Control Center рисует роль меню активного стека (MenuComponent,
    StackMenuContext — presentation/render-stack/menu-role-without-business). Admin.razor строит
    MenuGraph из Contributors.ControlCenterSections в порядке реестра: пункт на секцию —
    Label = Title, Description = Description, адрес = /admin/{id} (тот же SectionUrl);
    связей нет (корни — все секции). Подсветка — совпадение адреса пункта с текущим путём;
    своего флага активности у пункта нет.
    Страница не содержит `<nav>`-разметки пунктов и классов пунктов; колонки «список | данные»
    (`.admin-shell`) и стили содержимого страницы (`.admin`, `.admin-header`, `.admin-data`,
    `.admin .field/.btn/.input/.row/...`) — стили страницы: переезжают из layout.css стека в
    собственные ассеты плагина Admin (wwwroot + head-компонент по образцу InputHead), блок
    «Control Center» из layout.css стека удаляется. Страница, маршруты /admin и /admin/{SectionId}, реестр секций, порядок
    пунктов по порядку регистрации и правило «первая секция — маршрут по умолчанию» остаются за
    DashSpec.Plugin.Admin (host/control-center/plugin-owned-sections).
  trade_off: >-
    Плагин Admin строит граф вручную; вид
    пункта, отступов, активности и вложенности теперь определяет стек, а не Control Center —
    смена стека меняет вид меню. Из layout.css стека выносится блок, которым управляет страница;
    зато второй стек больше не наследует чужие .admin-* классы, а у меню один владелец.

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
  - id: nested-menu-from-start
    option: Сразу сделать меню Control Center деревом с вложенными секциями встроенных модулей.
    why: >-
      Состав детей (секции отчёта my_view) и маршрут вложенного пункта — отдельное решение
      (host/control-center/module-section-navigation); этот ADR меняет только исполнителя меню, а
      форма MenuGraph (рёбра родитель → ребёнок) вложенность уже выражает.

invariants:
  - id: control-center.menu-rendered-by-stack-role
    rule: >-
      Левое меню /admin рисует MenuComponent активного стека; Admin.razor не содержит <nav> и
      классов пунктов (admin-list-title, admin-list-desc, is-active), а только строит MenuGraph из
      ControlCenterSections.
    enforcement: test
  - id: control-center.no-admin-classes-in-stack-css
    rule: >-
      Классы Control Center (.admin, .admin-shell, .admin-list*, .admin-data*, .admin .field и
      т. п.) не определены в wwwroot/css/parts/layout.css стека; страница подключает свои стили
      собственным head-компонентом плагина Admin.
    enforcement: test
  - id: control-center.nav-item-action-is-navigation
    rule: >-
      Action пункта меню — переход на /admin/{SectionId}; неизвестный SectionId, как и раньше,
      откатывается на первую секцию; /admin открывает первую секцию.
    enforcement: test
  - id: control-center.nav-order-is-registry-order
    rule: >-
      Порядок пунктов меню совпадает с порядком регистрации секций в IDashSpecContributorRegistry;
      своего списка секций у страницы нет.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
implementation_after:
  - presentation/render-stack/menu-role-without-business
related:
  - target: presentation/render-stack/menu-role-without-business
    kind: extends
  - target: host/control-center/plugin-owned-sections
    kind: extends
  - target: host/control-center/witdb-settings
    kind: complements

code_correspondence:
  anchors: []
---

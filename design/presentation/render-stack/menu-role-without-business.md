---
type: ADR
schema_version: 2
title: "Меню — граф пунктов без бизнес-нагрузки: хост строит, стек рисует"
description: >-
  Роль меню рендер-стека принимает граф пунктов на общем примитиве Graph<Id, Node, Edge>; пункт —
  Label и Action, назначенный плагином-владельцем, — без доменных типов и без решений о составе меню.
status: draft
language: ru-RU
tags: [dashspec, adr, render-stack, presentation]

dod:
  domain: presentation
  object: render-stack
  decision: menu-role-without-business

boundaries:
  why: >-
    Роль левой навигации стека — не меню, а навигация отчётов: StackSidebarContext принимает
    CatalogEntryDefinition, CatalogGroupDefinition, SectionDefinition, ReportPageDefinition, три
    колбэка OnSelectEntry/OnSelectTab/OnSelectPage и политику ViewerMenuSectionsMode и
    CollapseDuplicateSection (src/DashSpec.Viz/StackChromeContexts.cs). Поэтому стек впитывает
    бизнес: RadzenSidebar.razor импортирует DashSpec.Modeling.Parse.Catalog и
    DashSpec.Modeling.Parse.Document, а SectionsFor решает в стеке, какие секции показать —
    против presentation/render-stack/stack-choice-and-theme-token («дерево несёт семантику, стек —
    выражение»). Из-за этого Control Center не может пользоваться ролью без подмены: его меню —
    самописная `<nav class="admin-list">` в Admin.razor, а CSS `.admin-*` лежит в
    plugins/stack/DashSpec.Stack.Radzen/wwwroot/css/parts/layout.css — визуальный язык стека без
    его роли. При этом меню — навигация по пунктам: ему всё равно, отчёты в нём или настройки, а
    пункт — это ярлык и действие. Язык уже стоит на графе как общем примитиве: WiringGraph
    (src/DashSpec.Modeling.Core/WiringGraph.fs) и FlowGraph (DataFlowGraph.fs) — оба
    Graph<Id, Node, Edge> из AIGuiders.Platform.Modeling.Graphs с обходом и валидацией
    (GraphTraversal, GraphValidation).
  when: >-
    Применяется к роли меню рендер-стека, которой пользуется любая навигация поверхности:
    навигация отчётов (каталог → секции → страницы — боковое меню и полоса секций) и разделы
    Control Center. Полоса секций отчёта — та же роль меню, только горизонтальное отображение, а
    не отдельная роль. Не применяется к контролам формы и фильтрам — это другие роли стека.
  where:
    include:
      - src/DashSpec.Modeling.Core/MenuGraph.fs
      - src/DashSpec.Abstractions/Viz/IRenderStack.cs
      - src/DashSpec.Viz/StackChromeContexts.cs
      - plugins/stack/DashSpec.Stack.Radzen/Components/RadzenSidebar.razor
      - plugins/stack/DashSpec.Stack.Radzen/Components/RadzenTabBar.razor
      - plugins/stack/DashSpec.Stack.Radzen/RadzenRenderStack.cs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardSidebar.razor
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardTabBar.razor
      - src/DashSpec.Surface.Blazor/Components/Pages/Home.razor.cs
      - tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
    exclude: []

decision:
  what: >-
    Меню — граф пунктов на том же примитиве, что WiringGraph и FlowGraph:
    Graph<MenuNodeId, MenuNode, MenuEdge>. Пункт — MenuNode { Label, Action, Disabled?,
    Description? }: Action — что сделать при выборе, назначенное владельцем пункта (переход на
    /admin/myView, переход к секции отчёта); стек не знает, куда пункт ведёт и что владелец делает
    с выбором, он лишь вызывает Action. Состояния активности меню не хранит: пункт подсвечен,
    когда его адрес совпал с текущим адресом страницы (страница показывает на себя). Id узла —
    технический ключ графа. Ребро From → To — «пункт и его подпункт». Корни — узлы без входящих
    рёбер; порядок пунктов одного уровня — порядок рёбер из родителя; дерево — частный случай
    графа (циклы запрещены GraphValidation.forbidCycles, висячие концы —
    requireClosedEndpoints). Роль стека одна: MenuComponent со StackMenuContext { Graph, Label? }.
    Стек обходит граф (GraphTraversal.outNeighbors/bfsLayers), рисует пункты и на выборе вызывает
    Action узла; форму отображения (боковое меню, горизонтальная полоса секций) выбирает стек по
    месту вызова — это всё тот же граф пунктов. Состав, вложенность, порядок и обработку выбора
    задаёт плагин-владелец (вертикаль), знающий свой домен: его пункт несёт его Action, он же
    обрабатывает выбор; стеку он отдаёт проекцию-граф. Политика отчётов
    (ViewerMenuPolicy: SectionsMode, CollapseDuplicateSection) живёт у вызывающего
    (DashboardSidebar/DashboardPageController), не в стеке. StackSidebarContext/StackTabBarContext и
    SidebarComponent/TabBarComponent уходят — остаётся одна роль MenuComponent; стек не ссылается
    на DashSpec.Modeling.Parse.* и DashSpec.Execution.Runtime.
  trade_off: >-
    Меняется публичный контракт стека (SidebarComponent и TabBarComponent → MenuComponent), логика SectionsFor и
    CollapseDuplicateSection переезжает из RadzenSidebar в Surface, у плагина-владельца
    появляется шаг проекции «доменная модель → MenuGraph». Зато одна роль обслуживает любое меню,
    контракт опирается на уже принятый в языке граф с готовыми обходом и валидацией, и стек
    перестаёт знать типы каталога и отчёта.

alternatives:
  - id: tree-nodes-with-children-list
    option: Свой тип пункта с вложенным списком Children (StackMenuNode) вместо графа.
    why: >-
      Заводит третий примитив представления рядом с Graph<Id, Node, Edge>, на котором уже стоят
      WiringGraph и FlowGraph; обход, проверка циклов и висячих концов, дифф — уже есть у Graphs
      (GraphTraversal, GraphValidation, GraphPatch), свой TreeNode пришлось бы учить тому же.
  - id: tabbar-as-separate-role
    option: Оставить полосу секций отчёта отдельной ролью (TabBarComponent) рядом с ролью меню.
    why: >-
      Полоса — то же меню (те же пункты секций, Action выбора секции), только горизонтальная;
      отдельная роль — второй хром на ту же навигацию в каждом стеке.
  - id: settings-nav-role-next-to-sidebar
    option: Оставить StackSidebarContext для отчётов и добавить отдельную роль «меню настроек».
    why: >-
      Меню не различает отчёты и настройки; две роли — два хрома у стека, и каждое следующее меню
      потребовало бы третьей роли и третьей реализации в каждом стеке.
  - id: keep-domain-context-in-stack
    option: "Оставить StackSidebarContext как есть: доменные типы в контракте, политика в стеке."
    why: >-
      Стек решает, что показать, а не как выразить; RadzenSidebar держит импорты
      DashSpec.Modeling.Parse.Catalog/Document; Control Center вынужден строить своё меню — это
      не одна роль меню, а два хрома на двух поверхностях.

invariants:
  - id: menu-role.knows-no-business-types
    rule: >-
      Контракт меню (StackMenuContext, MenuGraph, MenuNode, MenuEdge) не содержит доменных типов;
      сборка стека не ссылается на DashSpec.Modeling.Parse.* и DashSpec.Execution.Runtime.
    enforcement: test
  - id: menu-role.node-carries-action
    rule: >-
      Пункт меню — Label и Action, назначенный плагином-владельцем; выбор пункта обрабатывает он
      же, стек на выборе только вызывает Action узла и не знает, что он делает (переход по
      ссылке, переход к отчёту или секции), и не принимает решений о составе, вложенности и
      порядке пунктов.
    enforcement: manual
  - id: menu-role.no-stored-active
    rule: >-
      Меню не хранит состояние активности: ни в MenuNode, ни в контексте нет поля Active; пункт
      подсвечен, когда его адрес совпадает с текущим адресом страницы.
    enforcement: manual
  - id: menu-role.single-role-for-all-menus
    rule: >-
      Одна роль MenuComponent обслуживает любое меню поверхности и любое его отображение
      (боковое меню, полоса секций, меню Control Center); отдельных ролей Sidebar, TabBar или
      «меню настроек» нет.
    enforcement: manual
  - id: menu-role.valid-graph
    rule: >-
      MenuGraph валиден: циклов нет (forbidCycles), рёбра не висят (requireClosedEndpoints);
      нарушение — ошибка построителя меню, а не тихое отбрасывание пунктов.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
implementation_after: []
related:
  - target: presentation/render-stack/stack-choice-and-theme-token
    kind: extends
  - target: host/control-center/plugin-owned-sections
    kind: complements
  - target: data/dataflow/unified-graph-flow-and-routing
    kind: complements

code_correspondence:
  anchors: []
---

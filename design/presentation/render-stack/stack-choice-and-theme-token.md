---
type: ADR
schema_version: 2
title: "Рендер-стек — выбор визуального фреймворка и тема как токен"
description: >-
  Рендер-стек — явный уровень над семействами диаграмм: дерево несёт намерение, стек решает всё
  визуальное (диаграммы, виджеты, хром, тему), а тема — семантический токен, который каждый стек
  понимает по-своему.
status: accepted
implementation: >-
  Из оригинала: реализовано — DashSpec.Stack.Radzen и DashSpec.Plugin.Viz.Radzen полностью изолируют
  Radzen; Surface.Blazor и Composition не имеют ссылок на Radzen (проверено в LayerDependencyTests).
  Проверено при переезде: изоляцию закрепляет тест `Surface_Blazor_and_Composition_must_not_reference_Radzen`;
  компоненты RadzenSidebar, RadzenTabBar, RadzenCardButton, RadzenCardViewSwitch лежат в
  `plugins/stack/DashSpec.Stack.Radzen/Components`, компоненты RadzenFilterWidgets не найдено
  (виджеты фильтров — RadzenSelectorValues, RadzenDateInput и другие в той же папке). Код разошёлся с
  текстом решения: стека DashSpec.Stack.SelfMade и компоненты SelfMadeStackHead в дереве нет (в
  `plugins/stack` только Radzen); маршрутизацию семей стек больше не делает — семейства и делегирования
  объявляет рендерер хоста (тест `The_stack_does_not_route_renderers`); темы объявляет сам стек
  (`IRenderStack.Themes`), отдельного реестра theme-плагинов не найдено.
language: ru-RU
tags: [dashspec, adr, render-stack]

dod:
  domain: presentation
  object: render-stack
  decision: stack-choice-and-theme-token

boundaries:
  why: >-
    Ветка замены самописных viz-компонентов на Radzen вычистила владение CSS, но живой экран
    (2026-10-22, вкладка «Обзор») показал, что владение визуальным языком разорвано: бренд-хром хоста
    (белый), тема отчёта (тёмно-синяя с белым акцентом) и Radzen (серые карточки, красные кнопки).
    Тема красит всё, что попало в её компоненты, потому что хром поверхности собран из
    Radzen-компонентов, а тема Radzen глобальна и грузится последней. Три визуальных языка на одном
    экране — симптом: хром ничей, CSS собирает хост, тема общая. Постановка: рендер — последний
    самодостаточный этап; хост даёт дерево, рендер целиком решает, как и что рендерить.
  when: >-
    Применяется к визуальному выражению поверхности: диаграммы, виджеты и контролы, хром, темы,
    подключение CSS и выбор стека. Критерий для спорных случаев: «это про намерение или про
    выражение?» — второе принадлежит стеку. Оставлено открытым: форма theme-плагина (что несёт и где
    живёт базовый набор тем) и грамматика объявления темы в спеке; куда едет theme-токен — поле
    документа или атрибут плоскости.
  where:
    include:
      - src/DashSpec.Abstractions/Viz/IRenderStack.cs
      - src/DashSpec.Abstractions/Viz/RenderStackChoice.cs
      - src/DashSpec.Host/Configuration/DashSpecHostApplicationBuilderExtensions.cs
      - src/DashSpec.Host/Configuration/HostBootstrapTomlGuard.cs
      - plugins/stack/DashSpec.Stack.Radzen/**
      - plugins/viz/DashSpec.Plugin.Viz.Radzen/**
      - tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
      - tests/DashSpec.Architecture.Tests/RendererResolutionTests.cs
    exclude:
      - src/DashSpec.Surface.Blazor/**

decision:
  what: >-
    Рендер-стек решает одну простую задачу — каким визуальным образом выразить намерение автора.
    Дерево или плоскость несёт намерение (что: семейства, слоты, виджеты, токен темы), стек —
    визуальное выражение (как: компоненты, CSS, хром, тема своими средствами). Дерево несёт
    семейство, рендер отображает семейство на реализацию стека. Стек решает всё визуальное, не только
    диаграммы: как рендерить виджеты (фильтр-контролы, календари, chips, переключатели) и прочие
    контролы поверхности. Маршрутизация семей — внутри стека: автор не указывает рендер диаграммы,
    стек решает, чем выражать каждую семью, и может делегировать семейство или kind другому
    рендеру-гостю; per-diagram `render` в спеке умирает как авторская опция, редкие исключения живут
    в маппинге стека. Спеки, дерево и хост не меняются при добавлении стека: новый стек — новый
    рендер-плагин. Тема — семантический токен, не палитра: автор задаёт тему словом (`light`,
    `dark`, …), каждый стек имеет своё понимание этих слов; единство смысла, не единство пикселей;
    соседство стеков на одной странице допустимо. Текущий тёмно-синий — первая тема словаря и дефолт
    builtin-стека, не стандарт для чужих стеков. Темы — плагины: словарь тем — реестр, пополняемый
    theme-плагинами; тема без реализации в выбранном стеке — дефолт стека и громкое предупреждение, а
    не молчаливая ерунда; токены темы как «общая тема» в CSS-хабе Surface умирают. Хозяин
    поверхности — стек, которому принадлежит хром (вкладки, кнопки, карточки-рамки): его тема красит
    хром; правило одного хозяина на поверхность; гость рендерит только внутри слота, без глобальных
    стилей; бренд-хром хоста — вне механизма тем. Точка сборки CSS уезжает из хоста: App.razor
    перестаёт перечислять CSS плагинов и тему Radzen, рендер-стек сам подключает свои ассеты, хост
    снова тонкий — дерево и монтирование; хром поверхности принадлежит стеку, Surface.Blazor худеет
    до монтирования, выбора стека и общих контрактов слотов. Выбор стека — настройки продукта в блоке
    `host` с однотокенными ключами (`render`, `color_scheme`): host.ds — единственный host-модуль,
    дефолт — embedded host.ds в сборке хоста, внешний host.ds — переопределение развёртывания, а не
    «другого продукта»; слои — все ds, один тип; активация плагинов — только на уровне продукта, отчёт не
    решает, какие DLL грузить; томл умирает, `[host]` / `[presentation]` / `[plugins]` / `[viz]`
    уезжают в блок `host`; секреты — никогда в ds. Стеки и плагины монтируют свои ассеты компонентами
    в позиции вызова, без HeadOutlet; хост линкует только собственные скрипты.
  trade_off: ""

alternatives:
  - id: fit-radzen-to-our-palette
    option: Подогнать Radzen под нашу палитру (кастомизация темы Radzen под тёмно-синий как цель).
    why: >-
      Нет «нашего» стандарта палитры; есть словарь тем, каждый стек понимает его по-своему.
  - id: shared-palette-contract
    option: Общая палитра-контракт между стеками (единые цветовые токены как контракт).
    why: >-
      Единство пикселей не цель; при желании близости — работа внутри стеков, не в контракте.
  - id: host-as-css-assembly-point
    option: Хост как точка сборки CSS (текущее App.razor).
    why: Сворачивается — точка сборки уезжает из хоста.

invariants:
  - id: render-stack.stack-owns-visual
    rule: >-
      Стек решает всё визуальное — диаграммы, виджеты, контролы, хром, тему; дерево и плоскость несут
      только семантику.
    enforcement: manual
  - id: render-stack.routing-inside-stack
    rule: >-
      Автор не выбирает рендер диаграммы: чем выражать семейство, решает стек, с правом делегировать
      семейство или kind рендеру-гостю.
    enforcement: manual
  - id: render-stack.new-stack-is-a-plugin
    rule: >-
      Новый стек — только новый рендер-плагин: ноль изменений в хосте, спеках и дереве.
    enforcement: manual
  - id: render-stack.theme-is-token
    rule: >-
      Тема — семантический токен; каждый стек применяет его своими средствами; единство смысла, не
      пикселей; общей палитры-контракта между стеками нет.
    enforcement: manual
  - id: render-stack.theme-registry-missing-impl-warns
    rule: >-
      Словарь тем — реестр, пополняемый theme-плагинами; тема без реализации в выбранном стеке —
      дефолт стека и громкое предупреждение.
    enforcement: manual
  - id: render-stack.one-owner-per-surface
    rule: >-
      На поверхности один стек-хозяин: ему принадлежит хром, и его тема красит хром; гость рендерит
      только внутри слота, без глобальных стилей.
    enforcement: manual
  - id: render-stack.surface-has-no-stack-reference
    rule: >-
      Surface.Blazor не владеет визуальным языком стека: не содержит ни хрома стека, ни его
      CSS-ссылок — только монтирование, выбор стека и общие контракты слотов.
    enforcement: test
  - id: render-stack.assets-mounted-by-stack
    rule: >-
      Точку сборки CSS хост не держит: стеки и плагины монтируют ассеты компонентами в позиции
      вызова, без HeadOutlet; хост линкует только собственные скрипты.
    enforcement: manual
  - id: render-stack.host-block-selects-stack
    rule: >-
      Стек выбирается на поверхность записью `render` в блоке `host` (host-модуль → спека); слои —
      все ds; активация плагинов — только на уровне продукта; секреты — никогда в ds.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/layout/assembled-slot-plane
    kind: complements
  - target: plugins/plugin-kernel/families-and-microkernel-host
    kind: complements
  - target: plugins/viz/vertical-viz-plugins
    kind: complements
  - target: presentation/filter/widget-plugins
    kind: extends
  - target: data/types/plugins
    kind: complements
  - target: host/host/shell-composed-view
    kind: complements
  - target: presentation/layout/host-shell-slot-plane
    kind: complements
  - target: host/host/presentation-layering
    kind: complements
  - target: host/host/ui-copy-ssot
    kind: complements
  - target: language/card/bind-only-filters
    kind: complements
  - target: presentation/filter/widget-role-contract
    kind: complements
  - target: host/host-shell/dashhost-module
    kind: complements
  - target: presentation/localization/report-culture-defaults
    kind: complements
  - target: presentation/render-stack/renderer-resolution
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Viz/IRenderStack.cs
        member: IRenderStackControlsSpecification
      role: enforces
      invariants: [render-stack.stack-owns-visual]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Viz/IRenderStack.cs
        member: IRenderStack.DefaultThemeToken
      role: enforces
      invariants: [render-stack.theme-is-token]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Viz/IRenderStack.cs
        member: IRenderStackSettings
      role: subject
      invariants: [render-stack.host-block-selects-stack]
    - anchor:
        family: code
        file: plugins/stack/DashSpec.Stack.Radzen/RadzenRenderStack.cs
        member: RadzenRenderStack
      role: subject
      invariants:
        - render-stack.routing-inside-stack
        - render-stack.one-owner-per-surface
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Viz/RenderStackChoice.cs
        member: RenderStackChoice.Pick
      role: enforces
      invariants: [render-stack.new-stack-is-a-plugin]
    - anchor:
        family: code
        file: src/DashSpec.Host/Configuration/HostBootstrapTomlGuard.cs
        member: HostBootstrapTomlGuard
      role: enforces
      invariants: [render-stack.host-block-selects-stack]
    - anchor:
        family: code
        file: plugins/stack/DashSpec.Stack.Radzen/RadzenStackHead.razor
        member: RadzenStackHead
      role: enforces
      invariants: [render-stack.assets-mounted-by-stack]
    - anchor:
        family: code
        file: plugins/stack/DashSpec.Stack.Radzen/RadzenStackScripts.razor
        member: RadzenStackScripts
      role: enforces
      invariants: [render-stack.assets-mounted-by-stack]
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.Radzen/RadzenVizHead.razor
        member: RadzenVizHead
      role: enforces
      invariants: [render-stack.assets-mounted-by-stack]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
        member: LayerDependencyTests.Surface_Blazor_and_Composition_must_not_reference_Radzen
      role: enforces
      invariants: [render-stack.surface-has-no-stack-reference]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/RendererResolutionTests.cs
        member: RendererResolutionTests.The_host_stack_is_found_by_name
      role: enforces
      invariants: [render-stack.host-block-selects-stack]
---

## Стек над семействами

```text
Host ──(SlotPlane / дерево, presentation/layout/assembled-slot-plane)──▶ Render → (ChooseRender)
      ├─▶ DashSpec-builtin (self-made: matrix-canvas, charts.js, свои parts)
      ├─▶ Radzen (тема + хром + семейства диаграмм)
      └─▶ SomethingElse (ECharts, чистый JS, …)  ──▶ ClientBrowser
```

## Блок `host`

```text
module host dashspec_host

host
  language = "ru-RU"
  color_scheme = dark
  render = selfmade
  provider_default = "sqlserver"
end host
```

`plugins load` остаётся в томл-бандле переходно: DLL-активация — уровень продукта, переезд списка —
отдельный заход вместе со сносом томла.

Парсер ds — в ядре хоста, не в плагинах: ядро парсит host.ds → читает блок `host` → догружает
названные сборки; toml-механизма для этого не нужно. Имя `.dashhost`
(host/host-shell/dashhost-module) — исторический дубль, умирает; то решение — к ревизии.

Слои — все ds, один тип (Combinations `FieldOverlay`, ordered fold):

```text
1. embedded host.ds — дефолт продукта DashSpec (блок host: shell, stack, theme, language, plugins)
2. host.ds развёртывания (опц.) — оверлей конкретной установки
3. спека отчёта — render stack / theme / defaults.culture
4. внутри стека — маппинг семья/kind → рендер (гость: matrix → matrix-canvas; kind heatmap — родной
   квадратный heatmap Radzen-плагина); per-diagram render в спеке умирает — автор рендер не выбирает
```

`[presentation]` уже приговорён (`HostBootstrapTomlGuard` → «presentation block in .dashhost»),
культура отчёта уже в ds (presentation/localization/report-culture-defaults, `defaults.culture`).
Временно остаётся один toml-ключ — путь к host.ds — до конвенции «host.ds рядом с хостом».

## Открытые вопросы

1. Форма theme-плагина: что несёт (имя и описание или реализации по стекам) и где живёт базовый
   набор (в стеках или builtin-плагин тем); грамматика объявления темы в спеке.
2. Куда едет theme-токен: поле документа или спеки либо атрибут плоскости
   (presentation/layout/assembled-slot-plane) — решить при первом прохождении.

Закрытые пункты: маппинг семей на стеки решён как per-surface — стек выбирается `presentation.render`
(host-модуль → спека), маршрутизация семей внутри стека с делегатами гостям, автор рендер не
выбирает; монтирование ассетов решено — компонентами в позиции вызова; граница «filter-плагин против
стека» для виджетов закрыта решением presentation/filter/widget-role-contract (контракт ролей: skin
уходит стеку, реализации замещаемы; привязки по стекам отложены).

## Приёмка

- На одном экране — один визуальный язык стека-хозяина (хром, карточки, диаграммы); гости изолированы
  внутри слотов.
- Смена theme-токена меняет вид через маппинг стека; тема вне словаря — дефолт и предупреждение.
- Добавление нового стека (ECharts) — только новый рендер-плагин; ноль изменений в хосте, спеках,
  дереве.

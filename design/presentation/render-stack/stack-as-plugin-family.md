---
type: ADR
schema_version: 2
title: "Стек — семейство плагинов: spine-плагин визуального языка, рендереры — отдельные"
description: >-
  Стек входит в plugin kernel обычным плагином (spine семейства, tier core): он приносит IRenderStack,
  свои ассеты и свою секцию Control Center; виз-рендереры — самостоятельные плагины, не часть стека;
  активный стек выбирается после композиции плагинов.
status: draft
implementation: >-
  Внедрено: `RadzenStackPlugin` (`plugins/stack/DashSpec.Stack.Radzen/RadzenStackPlugin.cs`), `Id = radzen`,
  `Tier = Core`; `ConfigureServices` регистрирует `IRenderStack` и подтягивает сборку рендерера
  `DashSpec.Plugin.Viz.Radzen` (её видит автодискавер `SurfaceCompositionServices`), `AddRadzenRenderStack`
  удалён; `DashSpecPluginLoader` регистрирует стек как builtin до автодискавера; выбор стека в
  `DashSpecHostApplicationBuilderExtensions` перенесён после `DashSpecPluginLoader.RegisterPlugins`. Тесты:
  `RendererResolutionTests.The_stack_is_a_core_plugin_that_registers_its_render_stack`,
  `The_host_builder_picks_the_stack_only_after_plugin_registration`. Секция стека в Control Center и тема —
  presentation/render-stack/effective-theme (не внедрено).
language: ru-RU
tags: [dashspec, adr, render-stack, plugin-kernel]

dod:
  domain: presentation
  object: render-stack
  decision: stack-as-plugin-family

boundaries:
  why: >-
    В plugin kernel (plugins/plugin-kernel/families-and-microkernel-host) семейство — общий spine-плагин
    + hook-контракты + отдельные плагины-части, всё грузится манифестом/bundle и регистрируется через
    `IDashSpecContributorRegistry`. Стек из этого механизма выпал: `RadzenRenderStack` — не
    `IDashSpecPlugin`, `IRenderStack` добавляется в DI host-билдером
    (`services.AddSingleton<IRenderStack, RadzenRenderStack>()` в
    `RadzenStackServiceCollectionExtensions.cs:13`, вызов — `DashSpecHostApplicationBuilderExtensions.cs:81`),
    и там же, строками 83–93, выбирается активный стек — **до** `RegisterPlugins` (строка 192), то есть до
    того, как плагины известны. Его рендерер `viz_radzen` — обычный плагин, найденный автодискавером по
    префиксу сборки (`SurfaceCompositionServices.cs:38–56`). Тема и настройки стека живут у хоста
    (`App.razor`, `HostAdminSection`, `RenderStackSettings.Themes/DefaultThemeToken/ColorScheme`), а не у
    стека — это чинит presentation/render-stack/effective-theme. При этом рендереры уже умеют быть чужими:
    kind `heatmap` (семейство Matrix, `DiagramBuiltinPlugin.cs:31`) рисует `viz_echarts`
    (`EChartsVizDashSpecPlugin.cs:50–55`) при radzen-стеке — стек ими не владеет и не маршрутизирует
    (presentation/render-stack/renderer-resolution).
  when: >-
    Применяется к активному стеку хоста (запись `render = <имя>` в host-модуле,
    presentation/render-stack/stack-choice-and-theme-token), его регистрации, выбору, ассетам и его
    собственным вкладам (секция Control Center). Не применяется к виз-рендерерам: они остаются
    самостоятельными плагинами семейства viz (`IVizPlugin.Families`, `AddVizRenderer`,
    `VizPluginRegistry`), независимо от того, чей стек активен.
  where:
    include:
      - plugins/stack/DashSpec.Stack.Radzen/RadzenRenderStack.cs
      - plugins/stack/DashSpec.Stack.Radzen/RadzenStackPlugin.cs
      - src/DashSpec.Host/Configuration/DashSpecHostApplicationBuilderExtensions.cs
      - src/DashSpec.Composition/Plugins/DashSpecPluginComposition.cs
      - src/DashSpec.Abstractions/Viz/IRenderStack.cs
      - src/DashSpec.Surface.Blazor/Composition/SurfaceCompositionServices.cs
      - src/DashSpec.Host/Plugins/DashSpecPluginLoader.cs
      - tests/DashSpec.Architecture.Tests/RendererResolutionTests.cs
    exclude: []

decision:
  what: >-
    1. Стек — обычный `IDashSpecPlugin` (spine семейства визуального языка), `Id` = имя стека (`radzen`),
    `Tier = Core`; в активном наборе всегда, как прочие core-плагины. `ConfigureServices` регистрирует
    `IRenderStack` (нынешний `AddRadzenRenderStack` переезжает сюда); `RegisterContributors` — свой вклад в
    реестры (зрительская секция Control Center для темы — presentation/render-stack/effective-theme;
    прочие hook-дескрипторы, если появятся). Ассеты — `HeadComponent`/`ScriptsComponent` в `IRenderStack`,
    монтирует их `App.razor`, как сейчас.
    2. Рендереры в семейство стека **не входят**: `viz_radzen`, `viz_echarts` и прочие — самостоятельные
    плагины семейства viz, связанные со стеком только реестром семейств (renderer-resolution). Стек их не
    импортирует и не маршрутизирует; гость при чужом стеке — норма (heatmap/matrix через viz_echarts при
    radzen). Правило families-and-microkernel-host сохраняется: spine не импортирует расширения, без
    рендерера — degraded.
    3. Выбор стека — **после** композиции плагинов: `DashSpecPluginComposition.Compose` → среди
    зарегистрированных плагинов берётся `IRenderStack` того, чей `Id` = `render` в host-модуле; неизвестный
    `render` — ошибка (`RenderStackChoice.Pick`), как сейчас. `AddRadzenRenderStack()` и выбор стека до
    плагинов из host-билдера уходят; `RenderStackSettings` заполняется из выбранного стека после
    композиции (тема — домен стека, см. effective-theme).
    4. Смена стека — другой spine-плагин (MudBlazor со своим комплектом) + его набор в bundle;
    Host/Surface не меняются (render-stack.new-stack-is-a-plugin).
  trade_off: >-
    Плюс один `IDashSpecPlugin` у стека и перестановка порядка (выбор стека после плагинов); в обмен —
    ни одного особого случая в Host: стек и его вклады живут через общий plugin kernel (tier, bundle,
    реестры), а его тема и настройки — в его секции Control Center, не в `HostAdminSection`.

alternatives:
  - id: keep-stack-out-of-kernel
    option: Оставить `AddRadzenRenderStack()` в host-билдере и выбор стека до плагинов.
    why: >-
      Стек и его часть `viz_radzen` живут в двух разных механизмах; новый стек требует правки
      Host-билдера, а не нового плагина.
  - id: stack-monolith-with-renderers
    option: Включить рендереры в плагин стека (один DLL).
    why: >-
      Ломает renderer-resolution (семейства объявляет рендерер) и делает невозможным гостя
      (`viz_echarts` для heatmap) без правки стека.
  - id: stack-registered-in-surface
    option: Зарегистрировать стек там же, где виз-плагины, — автодискавером в Surface.Blazor.
    why: >-
      Surface узнаёт стек (против render-stack.surface-has-no-stack-reference), а выбор стека всё равно
      на Host.

invariants:
  - id: stack-role.is-a-plugin
    rule: >-
      Стек — `IDashSpecPlugin`, `Id` = имя стека, `Tier = Core`; `IRenderStack` появляется из плагина, а
      не из DI-билдера хоста; в `DashSpecHostApplicationBuilderExtensions` нет регистрации стека.
    enforcement: test
  - id: stack-role.chosen-after-plugin-composition
    rule: >-
      Активный стек выбирается по записи `render` среди плагинов после композиции; неизвестное имя —
      ошибка (`RenderStackChoice.Pick`).
    enforcement: test
  - id: stack-role.renderers-are-separate-plugins
    rule: >-
      Виз-рендереры не входят в семейство стека: они самостоятельные плагины (`IVizPlugin.Families`,
      `VizPluginRegistry`), стек их не импортирует и не маршрутизирует; чужой рендерер при активном
      стеке — норма.
    enforcement: manual
  - id: stack-role.owns-own-inventory
    rule: >-
      Словарь тем, дефолт, резолвер темы и зрительский выбор — у стека; хост не держит
      `Themes`/`DefaultThemeToken`/`ColorScheme` (presentation/render-stack/effective-theme).
    enforcement: manual
  - id: stack-role.new-stack-is-a-plugin
    rule: >-
      Новый визуальный язык — новый spine-плагин с его набором; Host и Surface не меняются.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
implementation_after: []
related:
  - target: plugins/plugin-kernel/families-and-microkernel-host
    kind: extends
  - target: presentation/render-stack/stack-choice-and-theme-token
    kind: extends
  - target: presentation/render-stack/renderer-resolution
    kind: complements

code_correspondence:
  anchors: []
---

---
type: ADR
schema_version: 2
title: "Тема — домен стека: зрительский выбор и резолвер у стека, хост про стек не знает"
description: >-
  Словарь тем, дефолт и резолвер темы принадлежат стеку; хост передаёт в head стека только слово
  зрителя (cookie) и не знает ни словаря, ни дефолта, ни host default; выбор темы — зрительская
  секция стека в Control Center.
status: draft
implementation: >-
  Внедрено. `EffectiveTheme`/`ThemeSource`/`ThemeResolver` и `IRenderStack.ResolveTheme` —
  `src/DashSpec.Abstractions/Viz/IRenderStack.cs`; из `IRenderStackSettings`/`RenderStackSettings`
  убраны `Themes`, `DefaultThemeToken`, `ColorScheme`. Тема — viewer-свойство стека:
  `RadzenStackPlugin.RegisterContributors` → `AddViewerProperty(Choice("theme", токены словаря),
  AppliesTo app)` (`ViewerAppTargets`), `ViewerLayerSink` отдаёт строку `app/theme`, `my_view.ds`
  получил вкладку «Тема» (`card theme_settings`, `target = [app]`), контрол — `ChoiceInputComponent`
  стека, подписи — `presentation.ru/en.ds` (`app.theme*`), `my_view_texts.ds` (`section.theme`).
  `App.razor` читает слово из viewer-layer cookie `dsvp.<hex(app)>` (fallback — прежняя
  `dashspec_color_scheme`), словаря не знает; `JsViewerCookieWriter` после записи app-cookie
  перезагружает страницу (`dashspecViewerPrefs.reload`); `dashspec-theme.js` лишился темы (и
  починен: плотность плиток читает свою cookie). Текущее значение в форме — не поле-дефолт и не
  плейсхолдер: `DashSpecEmbeddedReport.PublishAppSettings` публикует в `ViewerPropertyAvailability`
  результат послойного резолвера стека `IRenderStack.ResolveTheme(слово зрителя)` — форма показывает
  саму тему (`Морская (тёмная)` — одна из тем словаря, пока зритель не выбирал);
  `ViewerPreferences.Seed` переносит прежнюю cookie `dashspec_color_scheme` в слой `app/theme`.
  `ThemePicker` и секция стека `Theme` удалены.
  `color_scheme` убран из host-модуля (`PropertySchemas.fs`, `UnitProjector.fs`,
  `GrammarGraphTransitions.fs`, `samples/*`), `host_settings` (`HostSettingsSections`,
  `HostSettingsService`, `HostSettingsOverlayService`, `HostBootstrapService`, `HostAdminSection`),
  `DashSpecTomlRoot`, `IViewerPresentationOptions` (и `MainLayout` scheme-классы),
  `HostOpsResolution.ResolveColorScheme`, stdlib-текстов `surface.*.ds`. Тесты: `EffectiveThemeTests`
  (резолвер, viewer-свойство стека, строка `app` в приёмнике, отсутствие словаря у хоста,
  `App.razor`, отсутствие `ThemePicker`), `InputPluginTests` (вкладка «Интерфейс»),
  `HostModuleParserTests.Parse_host_rejects_color_scheme_as_a_host_setting`.
  Плотность плиток переведена тем же путём: `tile_density` — app-target viewer-свойство
  (`ViewerPresentationBuiltinPlugin`, choice `compact | large`), форма показывает его на той же
  вкладке «Интерфейс»; `TileDensityPicker` из шапки удалён; `dashspec-theme.js` читает значение из
  viewer-layer cookie (`dsvp.<hex(app)>`; fallback — прежняя `dashspec_tile_density`) и ставит
  корневой атрибут `data-tile-density`; `ViewerPreferences.Seed` переносит обе легаси-cookie
  (`dashspec_color_scheme`, `dashspec_tile_density`).
language: ru-RU
tags: [dashspec, adr, render-stack, theme]

dod:
  domain: presentation
  object: render-stack
  decision: effective-theme

boundaries:
  why: >-
    Тема сейчас — достояние хоста. `App.razor:46–59` собирает `ViewerTheme` из cookie
    `dashspec_color_scheme` и `Bootstrap.ColorScheme`; `IRenderStackSettings`/`RenderStackSettings`
    держат `Themes`, `DefaultThemeToken`, `ColorScheme`; настройка хоста `color_scheme` живёт в
    host-модуле (`samples/ai-landscape/ai-host.ds:12`, `PropertySchemas.fs:196/215`,
    `UnitProjector.fs:1417`, `GrammarGraphTransitions.fs:38`), в `host_settings` (WitDB), в
    Control Center (`HostAdminSection` → Presentation → Color scheme) и в `HostBootstrapService`;
    warning о токене вне словаря стека — в host-билдере
    (`DashSpecHostApplicationBuilderExtensions.cs:95–118`); `RadzenStackHead.razor:26–29` тихо
    откатывает неизвестный токен на `RadzenColorSchemes.All[0]`. Это «host default», которого по
    сути нет: по presentation/render-stack/stack-choice-and-theme-token тема — семантический токен
    и словарь у стека, а по presentation/render-stack/stack-as-plugin-family стек — spine-плагин
    со своей секцией Control Center (как `input` → `my-view`). Выбор темы исторически живёт в
    шапке (`ThemePicker`, слот settings) — он создавался до появления зрительского слоя
    (presentation/viewer/local-overrides); зрительские настройки теперь — секция Control Center.
  when: >-
    Применяется к токену темы поверхности (`color_scheme`) и к выбору темы зрителем. Не
    применяется к presentation-свойствам карточек (это EffectivePresentation).
  where:
    include:
      - src/DashSpec.Abstractions/Viz/IRenderStack.cs
      - src/DashSpec.Abstractions/Viewer/ViewerAppTargets.cs
      - src/DashSpec.Execution.Runtime/ViewerLayerSink.cs
      - src/DashSpec.Execution.Runtime/ViewerPreferences.cs
      - src/DashSpec.Composition/Plugins/Builtins/ViewerPresentationBuiltinPlugin.cs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashSpecEmbeddedReport.razor
      - src/DashSpec.Surface.Blazor/Components/Layout/HostShellSlot.razor
      - src/DashSpec.Surface.Blazor/Components/Layout/TileDensityPicker.razor
      - src/DashSpec.Surface.Blazor/Services/Presentation/JsViewerCookieWriter.cs
      - plugins/stack/DashSpec.Stack.Radzen/RadzenColorSchemes.cs
      - plugins/stack/DashSpec.Stack.Radzen/RadzenStackPlugin.cs
      - plugins/stack/DashSpec.Stack.Radzen/RadzenStackHead.razor
      - plugins/DashSpec.Plugin.Input/stdlib/input/my_view.ds
      - plugins/DashSpec.Plugin.Input/stdlib/input/my_view_texts.ds
      - src/DashSpec.Modeling.Core/stdlib/texts/presentation.ru.ds
      - src/DashSpec.Modeling.Core/stdlib/texts/presentation.en.ds
      - src/DashSpec.Host/wwwroot/js/dashspec-viewer-prefs.js
      - src/DashSpec.Host/Components/App.razor
      - src/DashSpec.Surface.Blazor/Components/Layout/ThemePicker.razor
      - src/DashSpec.Host/Components/ControlCenter/HostAdminSection.razor
      - src/DashSpec.Host/Services/Settings/HostSettingsSections.cs
      - src/DashSpec.Host/Services/Settings/HostSettingsService.cs
      - src/DashSpec.Host/Services/Settings/HostSettingsOverlayService.cs
      - src/DashSpec.Host/Services/HostBootstrapService.cs
      - src/DashSpec.Host/Configuration/DashSpecHostApplicationBuilderExtensions.cs
      - src/DashSpec.Host/Configuration/ViewerHostPortAdapters.cs
      - src/DashSpec.Host/Configuration/DashSpecTomlRoot.cs
      - src/DashSpec.Modeling.Parse/PropertySchemas.fs
      - src/DashSpec.Modeling.Parse/Document/UnitProjector.fs
      - src/DashSpec.Modeling.Parse/Syntax/GrammarGraphTransitions.fs
      - src/DashSpec.Host/wwwroot/js/dashspec-theme.js
      - samples/ai-landscape/ai-host.ds
      - samples/demo/demo.ds
    exclude: []

decision:
  what: >-
    Тема — домен стека. Стек (spine-плагин семейства) владеет словарём, дефолтом, резолвером и
    зрительским выбором: EffectiveTheme { Value, Source } (Source — ViewerCookie | StackDefault)
    считает резолвер стека по двум слоям: слово зрителя (cookie `dashspec_color_scheme`) → дефолт
    стека. Слово вне словаря стека в результат не попадает — применяется слой ниже (дефолт стека).
    «Host default» нет: `color_scheme` убирается из host-модуля (схемы, грамматика, примеры), из
    `host_settings`, из Presentation-секции Control Center, из `IRenderStackSettings`/
    `RenderStackSettings` (`Themes`, `DefaultThemeToken`, `ColorScheme` уходят — там остаются имя
    стека и ассеты). Хост про стек не знает: `App.razor` не читает словарь, не валидирует cookie и
    не выбирает тему — он передаёт в `HeadComponent` стека слово зрителя (значение cookie), стек
    сам его трактует и рисует свои CSS. Выбор темы — viewer-свойство, которое объявляет плагин
    стека (`AddViewerProperty`: `Choice("theme", …)` с токенами своего словаря, цель — `app`,
    `ViewerAppTargets`): приёмник `viewer_layer` отдаёт строку `app/theme`, встроенный `module input`
    «My view» показывает её вкладкой «Интерфейс» формой, контрол рисует `ChoiceInputComponent`
    стека (`RadzenDropDown`), выбор пишет viewer-layer cookie (`dsvp.<hex(app)>`, `v1|theme=…`) и
    перечитывает head (reload); `App.razor` читает слово из этой строки viewer-слоя (fallback —
    прежняя cookie `dashspec_color_scheme`). Тем же путём идёт плотность плиток (`tile_density`,
    объявляет `ViewerPresentationBuiltinPlugin`, цель `app`): та же вкладка «Интерфейс», та же
    cookie-строка; корневой атрибут `data-tile-density` ставит клиент по viewer-layer cookie.
    Отдельной секции Control Center у стека, `ThemePicker` и `TileDensityPicker` в шапке нет.
  trade_off: >-
    Меняется язык (`color_scheme` уходит из host-блока — миграция схем и примеров) и настройки
    хоста (`color_scheme` исчезает из Control Center); тема зрителя живёт только в его cookie, до
    выбора — дефолт стека. Взамен один владелец (стек), нет двух «host default» и нет
    хост-компонента, знающего словарь тем.

alternatives:
  - id: keep-host-default
    option: Оставить `color_scheme` хоста и cookie зрителя, как сейчас.
    why: >-
      Два дефолта (стек и хост), хост знает словарь и дефолт стека; живая смена в Control Center
      обходит проверку словаря.
  - id: keep-theme-picker-in-topbar
    option: Оставить `ThemePicker` в шапке, слово отдавать стеку.
    why: >-
      Хост-компонент перечисляет словарь стека (`RenderStackSettings.Themes`) — против «хост про
      стек не знает»; зрительские настройки уже живут в секции Control Center (My view).
  - id: theme-resolved-in-host
    option: Оставить резолвер в хосте, стек только рисует CSS.
    why: >-
      Резолверу нужен словарь и дефолт стека — их хост знать не должен; стек сам трактует своё
      слово.
  - id: effective-theme-snapshot-per-request
    option: «Снимок эффективных настроек экрана» на каждый запрос.
    why: >-
      Больше, чем нужно: тема — один домен, его слоёв два.

invariants:
  - id: theme.stack-owns-dictionary-and-default
    rule: >-
      Словарь тем, дефолт и резолвер — у стека; хост не держит `Themes`, `DefaultThemeToken`,
      `ColorScheme` и `color_scheme` в host-модуле и в `host_settings`.
    enforcement: test
  - id: theme.two-layers
    rule: >-
      Порядок слоёв: слово зрителя (cookie, если оно из словаря стека) → дефолт стека; результат
      несёт источник (ViewerCookie | StackDefault).
    enforcement: test
  - id: theme.host-passes-raw-word
    rule: >-
      `App.razor` передаёт в head стека сырое слово зрителя (cookie) и не валидирует его по
      словарю; откат делает стек (слово вне словаря → дефолт стека).
    enforcement: test
  - id: theme.viewer-property-in-my-view
    rule: >-
      Поверхностные зрительские настройки — viewer-свойства с целью `app` (`AddViewerProperty`):
      `theme` (объявляет плагин стека) и `tile_density` (объявляет `ViewerPresentationBuiltinPlugin`);
      их форма — вкладка «Интерфейс» встроенного модуля «My view», контрол — роль стека
      (`ChoiceInputComponent`); отдельной секции Control Center, `ThemePicker` и `TileDensityPicker`
      в шапке нет.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
implementation_after:
  - presentation/render-stack/stack-as-plugin-family
related:
  - target: presentation/render-stack/stack-choice-and-theme-token
    kind: extends
  - target: presentation/render-stack/stack-as-plugin-family
    kind: extends
  - target: presentation/viewer/local-overrides
    kind: complements

code_correspondence:
  anchors: []
---

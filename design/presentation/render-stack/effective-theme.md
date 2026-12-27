---
type: ADR
schema_version: 2
title: "Эффективная тема — один резолвер: слой, источник, откат"
description: >-
  Эффективная тема (токен color_scheme) считается одним резолвером из слоёв «cookie зрителя →
  host default → дефолт стека»; результат — EffectiveTheme(Value, Source), и никто больше не
  собирает и не откатывает тему сам.
status: draft
language: ru-RU
tags: [dashspec, adr, render-stack, theme]

dod:
  domain: presentation
  object: render-stack
  decision: effective-theme

boundaries:
  why: >-
    Эффективная тема сейчас собирается в трёх местах и из двух разных «host default».
    `App.razor:46–59` берёт cookie `dashspec_color_scheme` (если токен есть в
    `RenderStackSettings.Themes`), иначе `Bootstrap.ColorScheme` — сырой
    `bootstrap.Presentation.ColorScheme` через адаптер `IViewerPresentationOptions`
    (`ViewerHostPortAdapters.cs:54`). `DashSpecHostApplicationBuilderExtensions.cs:95–118`
    кладёт в `RenderStackSettings.ColorScheme` тот же bootstrap-токен (или `DefaultThemeToken`, если
    пусто) и один раз при старте пишет warning о токене вне словаря стека. `RadzenStackHead.razor:26–29`
    тихо откатывает неизвестный токен на `RadzenColorSchemes.All[0]`. При этом host default живёт в
    `bootstrap.Presentation.ColorScheme` и меняется на лету из Control Center
    (`HostSettingsService.ApplyPresentationLive`, 150–156), а `RenderStackSettings.ColorScheme` —
    снимок на старте, который для темы никто не читает. Чтобы ответить «какая тема эффективна и
    почему», приходится читать три файла; живая смена host default не проходит проверку словаря
    стека (она есть только на старте и только как warning), а откат делает стек молча.
  when: >-
    Применяется к токену темы поверхности (color_scheme) — как его видят head (какие CSS темы
    подключает стек), ThemePicker и сам стек. Не применяется к оформлению карточек
    (presentation-свойства — это presentation/render-stack/stack-choice-and-theme-token и
    EffectivePresentation).
  where:
    include:
      - src/DashSpec.Abstractions/Viz/IRenderStack.cs
      - src/DashSpec.Host/Configuration/DashSpecHostApplicationBuilderExtensions.cs
      - src/DashSpec.Host/Configuration/ViewerHostPortAdapters.cs
      - src/DashSpec.Host/Services/Settings/HostSettingsService.cs
      - src/DashSpec.Host/Components/App.razor
      - src/DashSpec.Surface.Blazor/Components/Layout/ThemePicker.razor
      - src/DashSpec.Host/wwwroot/js/dashspec-theme.js
      - plugins/stack/DashSpec.Stack.Radzen/RadzenStackHead.razor
      - plugins/stack/DashSpec.Stack.Radzen/RadzenColorSchemes.cs
    exclude: []

decision:
  what: >-
    Тема считается одним резолвером: EffectiveTheme { Value, Source }, Source — ViewerCookie |
    HostDefault | StackDefault. Входы — словарь и дефолт активного стека (Themes,
    DefaultThemeToken), host default (color_scheme настроек хоста: Toml + WitDB overlay, живой),
    токен cookie зрителя. Порядок фиксирован: cookie (если токен есть в словаре стека) → host
    default (если в словаре) → DefaultThemeToken стека. Токен вне словаря стека в результат не
    попадает: host default вне словаря — откат на StackDefault и предупреждение (и на старте, и
    при живой смене); cookie вне словаря — игнорируется. Наружу отдаётся EffectiveTheme: head
    стека получает Value (стек рисует CSS по токену и не откатывает молча), ThemePicker
    показывает словарь стека, резолвер — единственное место, знающее слои и их приоритет.
    Владение слоями не меняется: cookie пишет зритель (dashspec-theme.js), host default —
    настройки хоста. `RenderStackSettings.ColorScheme` перестаёт быть вторым «host default»
    (поле убирается из контракта; словарь и дефолт стека остаются).
  trade_off: >-
    Появляется тип и резолвер (EffectiveTheme, ThemeResolver) и источник в результате; App.razor
    и стек теряют собственную логику отката, ThemePicker остаётся на словаре стека. Поведение
    пользователя не меняется — те же приоритеты и fallback; меняется то, что их знает одно место.

alternatives:
  - id: keep-three-places
    option: Оставить сборку темы в App.razor, bootstrap и RadzenStackHead как есть.
    why: >-
      Уже сейчас два «host default» (живой bootstrap и снимок RenderStackSettings), один из них
      мёртв; живая смена в Control Center обходит проверку словаря, а откат живёт в стеке.
  - id: theme-resolved-by-stack
    option: Пусть стек сам собирает тему из cookie, настроек и своего словаря.
    why: >-
      Стек не видит ни cookie, ни настроек хоста — он получает токен и отвечает за выражение;
      сборка слоёв — не его роль (render-stack.one-owner-per-surface).
  - id: cookie-only-source
    option: Единственным источником темы сделать cookie зрителя.
    why: >-
      Host default нужен: у зрителя без cookie должна применяться тема хоста; cookie лишь
      перекрывает её.
  - id: effective-theme-object-per-request
    option: Не резолвер, а «снимок эффективных настроек экрана» на каждый запрос.
    why: >-
      Больше, чем нужно: тема — один домен; снимок пришлось бы инвалидировать при живой смене
      host settings и при куки-переключении.

invariants:
  - id: theme.single-resolver
    rule: >-
      Эффективная тема считается в одном резолвере; App.razor, ThemePicker и стек не читают
      cookie, словарь тем и Bootstrap для выбора токена.
    enforcement: test
  - id: theme.order-and-source
    rule: >-
      Порядок слоёв фиксирован: cookie зрителя → host default → дефолт стека; результат несёт
      источник (ViewerCookie | HostDefault | StackDefault).
    enforcement: test
  - id: theme.unknown-token-falls-back-loud
    rule: >-
      Токен вне словаря стека не доходит до head: host default вне словаря — откат на дефолт
      стека и предупреждение (старт и живая смена); cookie вне словаря игнорируется
      (применяется слой ниже).
    enforcement: test
  - id: theme.layers-keep-owners
    rule: >-
      Слой cookie пишет зритель (dashspec-theme.js), host default — настройки хоста (Toml +
      WitDB); резолвер только складывает слои.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
implementation_after: []
related:
  - target: presentation/render-stack/stack-choice-and-theme-token
    kind: extends
  - target: presentation/viewer/local-overrides
    kind: complements

code_correspondence:
  anchors: []
---

---
type: ADR
schema_version: 2
title: "Маршруты плагина — множество маршрутизируемых сборок как единственный источник истины"
description: >-
  Множество маршрутизируемых сборок ядра — единственный источник истины для обоих роутеров;
  плагин владеет своей страницей по контракту, а барьер-тест не даёт странице снова поселиться в
  ядре.
status: accepted
implementation: >-
  Внедрено и закрыто барьер-тестом `SurfacePageOwnershipTests` (шесть тестов, см.
  code_correspondence). Долг из текста закрыт решением `host/control-center/plugin-owned-sections`:
  страница `/admin` принадлежит плагину (`plugins/DashSpec.Plugin.Admin/Components/Pages/Admin.razor`,
  маршруты `/admin` и `/admin/{SectionId}`), в ядре её нет. Явный список ядерных страниц в тесте —
  три страницы `DashSpec.Surface.Blazor`: `Home.razor` (`/`), `Help.razor` (`/help`),
  `Spec.razor` (`/dev/spec`); страниц плагинов две — `/admin` и `/studio`
  (`plugins/DashSpec.Plugin.Studio/Components/StudioPage.razor`). Клиентский роутер —
  `src/DashSpec.Host/Components/Routes.razor`. В множество `ComponentAssemblies` сборка попадает
  при `RegisterPlugin` и при регистрации компонента: viz-компонент, viz-панель инструментов
  (`RegisterVizCardToolbar`, `presentation/viz-axis/axis-presentation`), виджет фильтра, chrome
  карточки, компонент плагина, head, scripts и компонент раздела Control Center
  (`AddControlCenterSection`, `host/control-center/plugin-owned-sections`). Каталоги
  `src/DashSpec.Portal`, `src/DashSpec.Admin`, `plugins/portal`, `plugins/admin` и файл
  `DashSpecDocMarkupCompiler.cs` в git отсутствуют (каталоги есть только в рабочем дереве и
  игнорируются); эти имена перечислены в `src/DashSpec.Analyzers/DashSpecLayerPaths.cs`
  (`IsTextBoundaryInvariantEnforcedFile`, анализаторы `DSPEC040–042`), живой файл там один —
  `src/DashSpec.Execution.Compilation/DashSpecDocGenerator.cs`.
language: ru-RU
tags: [dashspec, adr, composition]

dod:
  domain: plugins
  object: composition
  decision: plugin-owned-routes

boundaries:
  why: >-
    DashSpec — микроядро, расширяемое вертикальными плагинами
    (`plugins/plugin-kernel/families-and-microkernel-host`, `host/surface-blazor/as-plugins-bff`).
    Язык `.ds` устроен так, чтобы агент писал смысл, а не детали
    (`language/syntax/single-unit-file-type`, `language/document/one-language`). Ожидаемая реакция
    агента на задачу «сделать портал документации» — вертикальный плагин, а не правка ядра. Факт:
    этого пути в репозитории не было видно. (1) Два роутера держали два независимых списка:
    серверная сторона знала про сборки плагинов (`MapDashSpecBlazorViewer(additionalAssemblies)`),
    клиентская — нет: `Routes.razor` передавал `AdditionalAssemblies="new[] { typeof(SurfaceAssemblyMarker).Assembly }"`
    — ровно одну сборку. Хост при этом перечислял шесть коллекций реестра руками: новый вид
    регистрации компонента требовал правки хоста — иначе он молча не попадал в роутер. (2) Контракт
    «плагин владеет страницей» не был нигде заявлен: `DashSpec.Plugin.Studio` содержит
    `StudioPage.razor` (`@page "/studio"`) плюс вспомогательные компоненты, но плагин регистрировал
    только `HostStudioLink` — ссылку, а страница попадала в роутер побочным эффектом (её сборка
    приезжала вместе со сборкой компонента-ссылки). Итог: репозиторий демонстрировал ровно то
    поведение, которое считалось нарушением — живые примеры «страница живёт в
    `Surface.Blazor/Components/Pages/`» (три штуки) против одного неявного «страница живёт в
    плагине»; агент, читающий репозиторий, выбирал единственный явный образец — и он был в ядре.
    Так выглядела попытка сделать портал документации: `src/DashSpec.Portal` и `src/DashSpec.Admin`
    — два новых проекта в ядре микроядерной системы, плюс UI в `Surface.Blazor` (`Admin.razor`,
    `Help.razor`, `DashboardSidebar.razor`), плюс правка `LayerDependencyTests`: удаление
    действующего правила `Stack_controls_live_in_their_owning_stack_assembly…` ради фича-теста и
    замена явного списка сборок на `AppDomain.CurrentDomain.GetAssemblies().Where(...)`.
  when: >-
    Применяется к роутингу страниц: серверному и клиентскому роутерам и владельцам `@page`-компонентов.
    Решение не чинит пользовательскую поломку `/studio` — её не было: страница была маршрутизируема, а
    сервер решает, какие маршруты enhanced navigation допускает (переход по ссылке «Studio» и до, и
    после правки идёт клиентской навигацией). Оно фиксирует контракт и барьер: до него плагин,
    владеющий страницей и не регистрирующий ни одного компонента, был бы нероутируем (его сборка не
    попадала в множество), а добавление нового вида регистрации в ядре могло молча разъехаться с
    хостом.
  where:
    include:
      - src/DashSpec.Composition/Plugins/DashSpecContributorRegistry.cs
      - src/DashSpec.Host/Components/Routes.razor
      - src/DashSpec.Host/Configuration/DashSpecHostWebApplicationExtensions.cs
      - tests/DashSpec.Architecture.Tests/SurfacePageOwnershipTests.cs
      - plugins/DashSpec.Plugin.Studio/Components/StudioPage.razor
    exclude: []

decision:
  what: >-
    Четыре пункта. (1) Множество маршрутизируемых сборок — свойство ядра:
    `DashSpecContributorRegistry.ComponentAssemblies` — единственный источник истины. Сборка попадает
    в множество при регистрации плагина (`RegisterPlugin`) — всегда, даже если плагин ничего не
    зарегистрировал, — и при регистрации компонента (viz, viz card toolbar, filter, card chrome,
    plugin component, head, scripts, Control Center section) — сборка компонента. (2) Оба роутера
    читают одно множество: сервер —
    `DashSpecHostWebApplicationExtensions` (`SurfaceAssemblyMarker` ∪ `ComponentAssemblies`; ручное
    перечисление шести коллекций удалено); клиент — `src/DashSpec.Host/Components/Routes.razor`
    инжектит реестр и строит
    тот же список, литерал в разметке запрещён барьер-тестом. Расхождение сторон невозможно по
    построению. (3) «Плагин владеет страницей» — контракт плагина, а не отдельный тип: отдельного API
    «зарегистрируй маршрут» нет и не нужно — загруженный плагин владеет своей сборкой, а `@page`
    внутри неё — полноценный маршрут; владелец страницы не обязан вносить компонент в слот хоста.
    (4) Барьер `tests/DashSpec.Architecture.Tests/SurfacePageOwnershipTests`: каждая `@page`-страница
    принадлежит плагину (`plugins/**`) либо объявлена в явном списке ядерных страниц, и список может
    только уменьшаться (удалил страницу — тест требует убрать её из списка); список зафиксирован в
    тесте — новая страница в ядре видна в диффе как архитектурное решение, а не как побочный эффект
    задачи; существует хотя бы одна страница, принадлежащая плагину, — пример не должен исчезнуть;
    клиентский роутер читает множество ядра, а не литерал; хост не перечисляет коллекции реестра
    руками. Пример становится явным: `DashSpec.Plugin.Studio` с `/studio` — вертикальный плагин,
    владеющий страницей; хост и поверхность не называют его типов.
  trade_off: ""

alternatives: []

invariants:
  - id: plugin-routes.component-assemblies-single-source
    rule: >-
      `DashSpecContributorRegistry.ComponentAssemblies` — единственный источник истины о
      маршрутизируемых сборках; сборка загруженного плагина входит в множество всегда, даже без
      зарегистрированных компонентов.
    enforcement: test
  - id: plugin-routes.both-routers-read-kernel-set
    rule: >-
      Серверный и клиентский роутеры читают одно множество ядра; клиент не читает литерал в разметке.
    enforcement: test
  - id: plugin-routes.host-does-not-enumerate-collections
    rule: >-
      Хост не перечисляет коллекции реестра руками.
    enforcement: test
  - id: plugin-routes.page-owned-by-plugin-or-core-list
    rule: >-
      Каждая `@page`-страница принадлежит плагину (`plugins/**`) либо объявлена в явном списке
      ядерных страниц.
    enforcement: test
  - id: plugin-routes.core-page-list-only-shrinks
    rule: >-
      Список ядерных страниц может только уменьшаться: удалил страницу — тест требует убрать её из
      списка.
    enforcement: test
  - id: plugin-routes.plugin-page-example-kept
    rule: >-
      Существует хотя бы одна страница, принадлежащая плагину, — пример не должен исчезнуть.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: host/surface-blazor/as-plugins-bff
    kind: complements
  - target: host/host/shell-composed-view
    kind: complements
  - target: host/host/ui-copy-ssot
    kind: complements
  - target: host/surface-blazor/separation-and-contract-testing
    kind: complements
  - target: plugins/composition/dsc-cli-composition-root
    kind: complements
  - target: plugins/plugin-kernel/families-and-microkernel-host
    kind: complements
  - target: language/syntax/single-unit-file-type
    kind: complements
  - target: language/document/one-language
    kind: complements
  - target: host/control-center/plugin-owned-sections
    kind: complements
  - target: presentation/viz-axis/axis-presentation
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/DashSpecContributorRegistry.cs
        member: DashSpecContributorRegistry.ComponentAssemblies
      role: enforces
      invariants: [plugin-routes.component-assemblies-single-source]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/DashSpecContributorRegistry.cs
        member: DashSpecContributorRegistry.RegisterPlugin
      role: enforces
      invariants: [plugin-routes.component-assemblies-single-source]
    - anchor:
        family: code
        file: src/DashSpec.Host/Configuration/DashSpecHostWebApplicationExtensions.cs
        member: DashSpecHostWebApplicationExtensions
      role: enforces
      invariants:
        - plugin-routes.both-routers-read-kernel-set
        - plugin-routes.host-does-not-enumerate-collections
    - anchor:
        family: code
        file: src/DashSpec.Host/Components/Routes.razor
        member: Routes
      role: enforces
      invariants: [plugin-routes.both-routers-read-kernel-set]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/SurfacePageOwnershipTests.cs
        member: A_loaded_plugins_assembly_is_routable_even_without_component_contributions
      role: enforces
      invariants: [plugin-routes.component-assemblies-single-source]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/SurfacePageOwnershipTests.cs
        member: Client_router_reads_the_kernel_assembly_set_instead_of_a_literal
      role: enforces
      invariants: [plugin-routes.both-routers-read-kernel-set]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/SurfacePageOwnershipTests.cs
        member: Host_does_not_hand_enumerate_kernel_component_collections
      role: enforces
      invariants: [plugin-routes.host-does-not-enumerate-collections]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/SurfacePageOwnershipTests.cs
        member: Every_routable_page_belongs_to_a_plugin_or_to_the_declared_core_list
      role: enforces
      invariants: [plugin-routes.page-owned-by-plugin-or-core-list]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/SurfacePageOwnershipTests.cs
        member: Core_page_list_has_no_stale_entries
      role: enforces
      invariants: [plugin-routes.core-page-list-only-shrinks]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/SurfacePageOwnershipTests.cs
        member: At_least_one_plugin_owns_a_page
      role: enforces
      invariants: [plugin-routes.plugin-page-example-kept]
---

## Не путать с настольным Studio

«Studio (desktop)» из `docs/ARCHITECTURE_RU.md` §4.6 — отдельное WPF-приложение, оно на паузе.
Плагин `DashSpec.Plugin.Studio` — IDE, впиленный в веб-вьюер; он и есть пример вертикального
плагина с собственной страницей.

## Известный долг по тексту решения

- `src/DashSpec.Host/Components/Pages/Admin.razor` (`/admin`, `/admin/{SectionId}`) — страница в
  хосте. Хост должен быть тонким корнем композиции (`host/host/shell-composed-view`); админка —
  продуктовая поверхность, ей место в плагине. Пока не перенесена, она числится в явном списке
  ядерных страниц теста, то есть долг виден, а не спрятан.
- `DSPEC040–042` (текстовая граница) указывают на пути, которых в репозитории нет
  (`src/DashSpec.Portal`, `src/DashSpec.Admin`, `plugins/portal`, `plugins/admin`,
  `DashSpecDocMarkupCompiler.cs`): они приехали из запаркованной ветки портала и защищают ровно
  один живой файл. Починка границы — отдельное решение, здесь не вносится.

Сейчас: первый пункт закрыт — страница перенесена в плагин
(`plugins/DashSpec.Plugin.Admin/Components/Pages/Admin.razor`,
`host/control-center/plugin-owned-sections`), в списке `CorePages` остались `Home.razor`,
`Help.razor` и `Spec.razor`. Второй пункт открыт: перечисленные пути по-прежнему отсутствуют в
git и по-прежнему перечислены в `src/DashSpec.Analyzers/DashSpecLayerPaths.cs`
(`IsTextBoundaryInvariantEnforcedFile`); защищают они один живой файл —
`src/DashSpec.Execution.Compilation/DashSpecDocGenerator.cs`.

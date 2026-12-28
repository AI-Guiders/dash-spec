---
type: ADR
schema_version: 2
title: "Host as shell — composed view, no UI defaults"
description: >-
  Отчёт рендерится по собранному представлению: composer один раз применяет политику и умолчания,
  а Host Shell только проецирует результат и ничего не додумывает по эвристикам.
status: accepted
implementation: >-
  Контракт composer нормативен, рефакторинг Host инкрементальный. Внедрено: guard на эвристики
  count > 1 — `HostShellLayerAnalyzer` и правила `ARCH-0074-SECTIONS-COUNT`,
  `ARCH-0074-PAGES-COUNT`, `ARCH-0074-ACTIVE-PAGES-COUNT` в architecture/host-source-guards.json
  (проверяет `HostSourceGuardTests`); в allowlist живо одно совпадение — Home.razor
  (`Document.Tabs.Count > 1`), записи для DashboardPageController.cs уже ни с чем не совпадают.
  Начальный маршрут записывается при сборке плоскости — `SlotPlane.InitialRoute`
  (`SlotPlaneBuilder.PlanInitialRoute`, presentation/layout/assembled-slot-plane, фаза P1);
  контроллер его читает (`InitializeDashboardStateAsync`), но запасные варианты «первая вкладка /
  первая страница» в Host остались: `ResetActivePageForSection` (вкладки, кроме начальной),
  `ApplyLocationQueryAsync`, `InitializeDashboardStateAsync`. Эвристики на месте: видимость полос —
  `DisplayResolution.ShouldShowSectionBar` / `ShouldShowPagePicker` (src/DashSpec.Execution.Runtime;
  вне поля действия guard), список toolbar-фильтров — `ToolbarFilterVisibility.ResolveVisibleFilters`
  (src/DashSpec.Execution.Runtime), вызывается из `DashboardPageController.VisibleToolbarFilterNames`.
  Не внедрено: типы `ComposedDashboardView` и `NavigationBand` / `NavigationBandView` с `ShowMode`
  (в коде их нет; `ComposedDashboardView` упомянут только в docs/ARCHITECTURE_RU.md); composer
  как отдельный слой; портал нескольких report. План замены эвристик —
  presentation/layout/assembled-slot-plane.
language: ru-RU
tags: [dashspec, adr, host]

dod:
  domain: host
  object: host
  decision: shell-composed-view

boundaries:
  why: >-
    Задумка продукта с language/document/authoring-layers: спека в git — единственный источник
    истины, Host — рендер DSL и данных. Решение host/host-shell/dashhost-module вынесло planet
    chrome (catalog, title, links) в `.dashhost`; тело отчёта всё равно должно быть полностью
    задано контентом, а не догадками Blazor. Фактическое поведение Host и соседних сервисов
    частично реактивное (таблица — в теле документа). Это не новая философия, а возврат к
    исходному контракту: Host отображает то, что передали; политика и умолчания — до Host.
  when: >-
    Применяется к построению представления отчёта, которое рендерит Host: навигационное дерево,
    начальный маршрут, toolbar slots и фильтры, layout planes. Не входит: Host не выполняет
    бизнес-merge SQL и не выбирает connector — без изменений; composer не меняет значения
    фильтров пользователя — только структуру UI.
  where:
    include:
      - architecture/host-source-guards.json
      - src/DashSpec.Analyzers/HostShellLayerAnalyzer.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
      - src/DashSpec.Surface.Blazor/Components/Pages/Home.razor
      - src/DashSpec.Execution.Runtime/ToolbarFilterVisibility.cs
      - src/DashSpec.Execution.Runtime/SlotPlaneBuilder.cs
      - tests/DashSpec.Architecture.Tests/HostSourceGuardTests.cs
    exclude: []

decision:
  what: >-
    Три слоя: авторский DSL → Composer → Host Shell. Composer — единственное место, где допустимы
    merge модулей, подстановка `initial section` / `initial page`, разрешение `standalone`,
    построение полного списка nav-узлов и toolbar slots; он выдаёт неизменяемый
    `ComposedDashboardView`. Host Shell — только проекция этого представления плюс session state
    (значения фильтров, loading); запрещено менять дерево навигации, скрывать уровни или
    дополнять фильтры по эвристикам. Если автор не хочет показывать полосу переключения — у band
    `ShowMode = hidden` или band отсутствует, а не `Count <= 1` в Razor. Единственная page под
    section может быть скрыта только явно в spec или явно выставлена composer'ом по policy с
    записью в артефакт; Host не содержит `if (count > 1)`. Начальный маршрут берётся из `initial
    section` / `initial page` каталога либо из явной policy composer'а, которая сериализуется в
    composed metadata для аудита; брать первую page из списка внутри Host запрещено. Список
    виджетов toolbar — слоты из composed chrome для active screen/page; Host не сокращает его
    эвристикой, и фильтр, объявленный на toolbar scope, рисуется. Портал нескольких report —
    отдельный `NavigationBand` уровня `portal`.
  trade_off: >-
    Краткосрочно возможен рост verbosity (`navigation show = hidden`); это намеренно — явность
    вместо магии.

alternatives: []

invariants:
  - id: shell-view.host-does-not-infer-ui
    rule: >-
      Host Shell не меняет дерево навигации, не скрывает уровни и не дополняет фильтры по
      эвристикам; видимость полосы переключения задаётся `ShowMode` band в composed tree, а не
      числом children в Razor.
    enforcement: static-analysis
  - id: shell-view.initial-route-is-explicit
    rule: >-
      Начальный маршрут задаётся composer'ом и записывается в `InitialRoute`; «взять первую page
      из списка» внутри Host запрещено.
    enforcement: manual
  - id: shell-view.toolbar-from-composed-chrome
    rule: >-
      Список виджетов toolbar — слоты из composed chrome для active screen/page; фильтр,
      объявленный на toolbar scope, рисуется.
    enforcement: manual
  - id: shell-view.defaults-explicit-in-artifact
    rule: >-
      На время миграции composer может сначала эмулировать текущее поведение, но все бывшие
      умолчания должны быть явными строками в composed output (включая `show=hidden`).
    enforcement: manual
  - id: shell-view.portal-is-own-band
    rule: >-
      Портал (несколько report) — отдельный `NavigationBand` уровня `portal`, не смешивается с
      `section` / `page` одного report.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/document/authoring-layers
    kind: extends
  - target: host/host-shell/dashhost-module
    kind: extends
  - target: presentation/layout/unified-slot-plane
    kind: complements
  - target: language/report/author-navigation-surface
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Analyzers/HostShellLayerAnalyzer.cs
        member: HostShellLayerAnalyzer
      role: enforces
      invariants: [shell-view.host-does-not-infer-ui]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/HostSourceGuardTests.cs
        member: HostSourceGuardTests
      role: enforces
      invariants: [shell-view.host-does-not-infer-ui]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Pages/Home.razor
        member: Home
      role: exception
      invariants: [shell-view.host-does-not-infer-ui]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
        member: DashboardPageController.ResetActivePageForSection
      role: exception
      invariants: [shell-view.initial-route-is-explicit]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/SlotPlaneBuilder.cs
        member: SlotPlaneBuilder.PlanInitialRoute
      role: enforces
      invariants: [shell-view.initial-route-is-explicit]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ToolbarFilterVisibility.cs
        member: ToolbarFilterVisibility.ResolveVisibleFilters
      role: exception
      invariants: [shell-view.toolbar-from-composed-chrome]
---

## Реактивное поведение Host и соседних сервисов

Примеры ниже — в синтаксисе на момент решения; действующая форма — см.
`language/syntax/single-unit-file-type`.

| Поведение | Пример | Противоречие shell-модели |
|-----------|--------|---------------------------|
| Скрыть nav, если один child | `Tabs.Count > 1`, `Pages.Count > 1` | UI решает за автора |
| Выбрать активный экран | `ResetActivePageForSection()` → first page | Нет явного `initial` |
| Синтетическая вкладка | `@tab` module → один `SectionDefinition` | Author tree ≠ runtime tree |
| Видимость toolbar-фильтров | пересечение с картами на странице | Toolbar не как в спеке |
| Embed vs entry | `standalone` игнорируется при merge | Два мира в одном файле без composer |

## Три слоя

```text
  Author DSL (.dashspec, layouts, diagrams)
           │
           ▼
  Composer (merge imports, embed, catalog entry, defaults policy)
           │
           ▼  ComposedDashboardView (immutable)
  Host Shell (Blazor: nav chrome, slots, widgets, viz — no inference)
```

Composer может жить в `DashSpec.Execution.*` / loader pipeline; Host зависит от **абстракции
view**, не от сырого `DashboardDocument` с неявными правилами.

## `ComposedDashboardView` (нормативный минимум)

Логическая структура (имена типов — implementation detail):

Сейчас в коде типа `ComposedDashboardView` нет; записанный начальный маршрут и срезы досок и
тулбаров несёт `SlotPlane` (`InitialRoute`, presentation/layout/assembled-slot-plane), полос
навигации с `ShowMode` пока нет.

```text
ComposedDashboardView
  ReportTitle
  InitialRoute          # section id + page id — обязательны после compose
  NavigationBands[]     # ordered; each band is explicit
    BandKind              # report | section | page | portal (soak)
    ShowMode              # bar | hidden | … — from spec/composer only
    Items[]               # id, label, order — all children listed
  ActiveRoute             # from URL / session; composer sets InitialRoute only at load
  Chrome
    Toolbars[]            # per scope (report | section | page): slots + filters + apply
    FiltersChrome         # sticky, bar, apply mode — from spec
  LayoutPlanes[]          # per active page: slot grid (presentation/layout/unified-slot-plane)
  Cards[]                 # instances on active page
```

Правила:

1. Если автор хочет **не показывать** полосу переключения — в composed tree для этого band
   **`ShowMode = hidden`** (или band отсутствует), а не `Count <= 1` в Razor.
2. Если **одна** page под section — nav band для page может быть `hidden` **явно** в spec или
   **явно** выставлен composer'ом по policy **с записью в артефакт** (debug/spec expand), но Host
   не содержит `if (count > 1)`.
3. **Portal** (несколько report в soak) — отдельный `NavigationBand` уровня `portal`, не смешивать
   с `section` / `page` одного report
   ([language/report/author-navigation-surface](../../language/report/author-navigation-surface.md)).

## Initial route

Источники (в порядке приоритета для composer):

1. `report.navigation.initial` / `entry` block в `.dashcatalog` (`initial section`, `initial page`).
2. Явная policy в composer config (dev only) — **должна сериализоваться** в composed metadata для
   аудита.
3. **Запрещено** в Host: «взять первую page из списка» без записи в `InitialRoute`.

Catalog example:

```text
entry stakeholder
  dashspec "demo-stakeholder.dashspec"
  initial section = peak_util
  initial page = main
end entry
```

## Toolbar и фильтры

- Список виджетов на toolbar = **слоты из composed chrome** для active screen/page.
- Host **не** вызывает `ToolbarFilterVisibility`-подобную эвристику для **сокращения** списка;
  если фильтр объявлен на toolbar scope — он рисуется (disabled state — отдельный явный флаг в
  view при необходимости).
- Привязка к SQL — по `bind` на card; анализатор ловит «bind без declare» на этапе compile
  ([language/report/author-navigation-surface](../../language/report/author-navigation-surface.md)).

## Ответственность `.dashhost`

Решение [host/host-shell/dashhost-module](../host-shell/dashhost-module.md): planet shell (catalog
picker, product title, links). `.dashhost` **не** добавляет навигацию внутри report. Смена catalog
entry → новый compose + новый `InitialRoute`.

## Миграция с текущего Host

| Сейчас | Цель |
|--------|------|
| `DashboardPageController` + сырой `DashboardDocument` | Controller читает `ComposedDashboardView` |
| `DashboardSectionBar` / `DashboardPagePicker` if count>1 | Один `NavigationBandView` component: renders band from view |
| `SectionLayoutCompactor` + active page inference | Composer выдаёт layout plane для `(section, page)` |
| `MergeReferencedSectionModules` в parse | Composer pipeline |
| Synthetic tab for `@tab` | Composer emits real `section`/`page` tree or portal band |

Инкрементально: composer может **сначала** эмулировать текущее поведение, но **все** бывшие
умолчания должны быть **явными строками** в composed output (включая `show=hidden`), чтобы затем
убрать дубли из Host.

## Фазы внедрения

| Phase | Deliverable |
|-------|-------------|
| **P0** | Решения о навигационной поверхности автора и о composed view; fixture `ComposedDashboardView` JSON schema (dev) |
| **P1** | Composer wrapper: document → view; Host reads view for nav only |
| **P2** | Перенос filter toolbar list + initial route; удалить count>1 gates |
| **P3** | demo specs + catalog `initial`; deprecate Host heuristics |

---
type: ADR
schema_version: 2
title: "Собранная слотовая плоскость — SSOT визуальной композиции"
description: >-
  Визуальная композиция отчёта собирается один раз на ревизию документа в артефакт `SlotPlane`, а
  рендер только читает его срезы; сессия — оверлей поверх неизменяемой плоскости.
status: accepted
implementation: >-
  Внедрены P0 и основная часть P1. Плоскость собирает `SlotPlaneBuilder.Build`
  (src/DashSpec.Execution.Runtime/SlotPlaneBuilder.cs): `Boards` и `Toolbars` — срез на маршрут
  (`BoardRoute`: вкладка + страница), `CardInteriors` и `CardFilterChrome` — по id карточки,
  `InitialRoute`. Записи `Slot`, `SlotContainer`, `BoardRoute`, `VisualRoute`, `ViewportClass`,
  `PlacementVariants`, `PlacementProvenance`, `LayoutSlotScope` лежат в F#
  `src/DashSpec.Modeling.Parse/Layout/SlotPlane.fs`; `LayoutSlotDescriptor` и
  `LayoutSlotContentKind` остались в C# `Execution.Runtime` — это выход планировщиков
  (`LayoutSlotEngine`), из которого сборка делает слоты. `Slot.Placement` — варианты по классу
  вьюпорта (`Wide` / `Mid` / `Narrow`), составной слот (карточка, группа, nest) несёт `Inner`.
  Сборку вызывает `PrecompiledReportBundle` (src/DashSpec.Execution.Compilation/Compiler) при
  компиляции отчёта; `DashboardSessionService` хранит плоскость в `SlotPlane` и вызывает
  `SlotPlaneBuilder.PlanInterior` для интерьера, переставленного зрителем. Плоскость читают
  `DashboardPageController` (`HostSectionBoardSlots`, `RecomputeSectionPlacements`,
  `RecomputeToolbarPlacements`, `InteriorSlotsFor`, `FilterChromeSlotsFor`, начальная вкладка и
  страница из `InitialRoute`) и `DashboardFiltersSection` (`ToolbarSlots`). Дефолт сетки —
  `LayoutProjector.defaultGrid` через `GridDefaultBridge`. Оболочка в плоскость не входит: её слоты
  собирает `ShellBoardSlotResolver` (presentation/layout/host-shell-slot-plane). Не внедрено:
  список toolbar-фильтров по-прежнему режется пересечением с картами
  (`ToolbarFilterVisibility.ResolveVisibleFilters`, вызов в
  `DashboardPageController.VisibleToolbarFilterNames`), флага `Bound` и disabled-отрисовки нет; в
  `Home.razor` остался gate `Tabs.Count > 1`, в `DashboardCatalogPicker.razor` — `Entries.Count > 1`;
  подпись вкладки считает `DisplayResolution.ResolveSectionLabel`; в каталоге без `default` остаётся
  fallback «первая запись» (`CatalogParser.parseEnvelope`). Тесты —
  `tests/DashSpec.Core.Tests/SlotPlaneBuilderTests.cs`,
  `tests/DashSpec.Core.Tests/ShellBoardSlotResolverTests.cs`,
  `tests/DashSpec.Core.Tests/DashboardParseTests.cs` (`Parse_layout_and_place`).
language: ru-RU
tags: [dashspec, adr, layout]

dod:
  domain: presentation
  object: layout
  decision: assembled-slot-plane

boundaries:
  why: >-
    Каноническая модель слотов уже существует и развёрнута
    (presentation/layout/unified-slot-plane, миграции M1–M5 выполнены): грид слотов, слот держит
    типизированный компонент — дескриптор (токен, размещение, scope, содержание), планировщики с
    одной рекурсивной математикой, рендер диспетчится по `(Scope, ContentKind)`, а ментальная модель
    автора — две вложенные сетки (host → card). Чего нет — собранной разом плоскости: планировщики
    лежат в C# `Execution.Runtime`, но вызываются из Surface по-рендерно (тулбар планируется прямо в
    Razor-компоненте при отрисовке, доска вкладки — на каждый запрос, интерьеры — при отрисовке
    карточки), плюс fallback-ряд тулбара и эвристики хоста («первая вкладка / страница», скрытие nav
    по числу вкладок, label-эвристики, видимость тулбар-фильтров пересечением с картами). Каждый
    вызов пересчитывает свой срез геометрии под свой контекст, целое нигде не собирается.
    Постановка (2026-10-21): отделить структуру от рендера — сборка слотов предварительная, хосту
    остаётся только отрисовать.
  when: >-
    Применяется к визуальной композиции загруженного отчёта: все срезы (доски вкладок, тулбары
    страниц, интерьеры карточек, chrome фильтров, оболочка) собираются один раз на ревизию
    документа, а рендер читает готовое. Сессия (fold, занятость, активная вкладка / страница,
    выбор) — оверлей хоста поверх иммутабельной плоскости, не мутация. Не покрывает: новую
    грамматику для оболочки (существующие гриды, слоты и спаны) и Studio (отложено).
  where:
    include:
      - src/DashSpec.Execution.Runtime/SlotPlaneBuilder.cs
      - src/DashSpec.Execution.Runtime/LayoutSlotEngine.cs
      - src/DashSpec.Execution.Runtime/ShellBoardSlotResolver.cs
      - src/DashSpec.Execution.Runtime/LayoutBoardRowPlacer.cs
      - src/DashSpec.Modeling.Parse/Layout/SlotPlane.fs
      - src/DashSpec.Modeling.Parse/Layout/GridDefaultBridge.fs
      - src/DashSpec.Modeling.Parse/Layout/LayoutTypes.fs
      - src/DashSpec.Surface.Blazor/Services/Presentation/LayoutSlotRendererRegistry.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
      - src/DashSpec.Execution.Runtime/ToolbarFilterVisibility.cs
      - src/DashSpec.Host/Configuration/HostShellBootstrap.cs
      - src/DashSpec.Modeling.Parse/Catalog/CatalogParser.fs
      - tests/DashSpec.Core.Tests/SlotPlaneBuilderTests.cs
      - tests/DashSpec.Core.Tests/ShellBoardSlotResolverTests.cs
      - tests/DashSpec.Core.Tests/DashboardParseTests.cs
    exclude: []

decision:
  what: >-
    Артефакт — `SlotPlane`: собранная плоскость, ни одного нового узла. Чистые модельные записи
    слота переезжают в F#-модельный слой рядом с `PlacementDefinition` (механический переезд, не
    порт: планировщики остаются в C# и производят F#-записи). Жилец слота — буквально узел графа
    документа (data/dataflow/unified-graph-flow-and-routing), положенный как есть: ни копий
    объектов, ни строк-идентичности; placement — метка на слоте; умолчания — `Provenance` на слоте
    (объявлено | записано). Доска — на маршрут (вкладка, страница): плоскость предвычисляет
    эффективную доску на каждый маршрут, хост делает один lookup по активному маршруту. Сборка —
    соответствие «скомпилированная штука ↔ её визуальная запись», одна точка, один раз на ревизию:
    `SlotPlaneBuilder` (рядом с `LayoutSlotEngine`, который вызывает) в bootstrap загрузки отчёта,
    артефакт едет рядом с документом и wiring-графом. Плоскость маршруто-независима: смена вкладки —
    выбор среза, не пересборка. Диспетчеризация рендера — по `(Scope, Node.Kind)`. Оболочка — тоже
    грид, но из host-модуля, не из плоскости дашборда; дефолт оболочки — встроенный ресурс `host.ds`,
    не синтез в коде. Модель клетки — star-sizing как в WPF Grid, запись одна для всех борд, дефолт
    читает потребитель. Сетка рисуется пустышками `[]`; `columns = N` и `gap = N` мертвы и громки.
    Слот `content`, не объявленный в борде, неявно занимает следующую строку; неизвестный слот в
    борде — громкая ошибка. Catalog entry получает `page <pageId>` рядом с `section <sectionId>` (в
    модели — `InitialPageId` и `InitialSectionId`; слово вкладки в записи каталога — `section`).
    Плоскость собирается вариантами по классу вьюпорта (`wide | mid | narrow`), браузер переключает
    вариант медиа-запросом.
  trade_off: >-
    Миграция ломающая для кода хоста: потребители переключаются по одному месту вызова, и до
    каждого шага гейты и fallback-пересчёты остаются в хосте. Готовность среза проверяется глазами
    (conformance-цели), а не только тестами.

alternatives:
  - id: invented-parallel-visual-tree
    option: Выдуманное параллельное дерево (`VisualNode` / `VGrid` / `VRow` / `VSlot` / `VCard` / `VisualChild`…).
    why: >-
      Каноническая модель уже есть и развёрнута — слотовая плоскость
      (presentation/layout/unified-slot-plane): дескрипторы, планировщики, реестры, «две вложенные
      сетки». Изобретать поверх неё второе дерево — параллельная истина; нужно было прочитать канон
      до проектирования. Остальное того дня — подвиды той же ошибки: scope-строки, листья
      `of string`, узлы-«строки доски», порты математики, новые проекты.
  - id: c-sharp-artifact-bound-to-slot-type-seat
    option: C#-артефакт, привязанный к месту посадки слот-типов.
    why: >-
      Модель — на F# у сиблингов: чистые записи (`LayoutSlotDescriptor` / `Scope` / `ContentKind`)
      переезжают в `Modeling.Parse/Layout` рядом с `PlacementDefinition`; переезд механический, не
      порт — `LayoutSlotEngine` остаётся в C# `Execution.Runtime` и производит F#-записи; артефакт
      `SlotPlane` — с ними в модельном слое.
  - id: visual-model-and-compositor
    option: "`VisualModel` + `VisualCompositor`."
    why: >-
      Композитор с «нарезкой по маршруту» — сессия, не слой; артефакт маршруто-независим.
  - id: tab-module-merge-in-runtime
    option: Перенос merge таб-модулей в рантайм.
    why: >-
      Merge — конвейер компиляции (language/document/document-compile-pipeline).
  - id: hide-toolbar-filters-by-intersection
    option: Скрывать тулбар-фильтры эвристикой пересечения.
    why: >-
      Нарушает разделение хоста и композиции (host/host/shell-composed-view); честный путь — слоты +
      `Bound` + disabled-состояние.
  - id: new-project-for-p0
    option: Новый проект для P0.
    why: >-
      Артефакт — `Execution.Runtime`, рядом с `LayoutSlotEngine`.

invariants:
  - id: slot-plane.assembled-once-per-revision
    rule: >-
      Плоскость собирается один раз на загрузку / ревизию документа в одной точке (`SlotPlaneBuilder`);
      рендер читает уже собранную модель и не вызывает планировщики.
    enforcement: test
  - id: slot-plane.route-independent
    rule: >-
      Плоскость маршруто-независима: все вкладки, страницы, интерьеры и хромы сразу; смена вкладки —
      выбор среза, не пересборка.
    enforcement: test
  - id: slot-plane.tenant-is-document-graph-node
    rule: >-
      Жилец слота — буквально узел графа документа; никаких копий объектов и строк-идентичности.
    enforcement: manual
  - id: slot-plane.defaults-are-recorded
    rule: >-
      Подставленное умолчание записывается (`Provenance: RecordedDefault` на слоте), а не держится
      множеством строк.
    enforcement: test
  - id: slot-plane.broken-reference-fails-assembly
    rule: >-
      Соответствие не сложилось (ссылка на несуществующую штуку) — ошибка сборки, не намёк.
    enforcement: manual
  - id: slot-plane.session-is-overlay
    rule: >-
      Fold, занятость, активная вкладка / страница и выбор — состояние сессии хоста, наложенное
      поверх иммутабельной плоскости; плоскость не мутирует от взаимодействия.
    enforcement: manual
  - id: slot-plane.render-dispatch-by-scope-and-kind
    rule: >-
      Диспетчеризация рендера — по `(Scope, Node.Kind)`.
    enforcement: manual
  - id: slot-plane.shell-is-a-grid-from-host-module
    rule: >-
      Оболочка — ещё один грид: раскладка живёт в ds host-модуля; дефолт — встроенный `host.ds`, не
      синтез в коде; неизвестный слот в борде — громкая ошибка; резолвер один.
    enforcement: manual
  - id: slot-plane.cell-model-star-sizing
    rule: >-
      Клетка борды — три состояния (`имя` — Auto, `имя:вес` — доля свободного места, `[]` — резинка,
      с весом `[]:вес`); запись одна для всех борд; спан — числом, не повторением имени.
    enforcement: manual
  - id: slot-plane.grid-drawn-with-empty-cells
    rule: >-
      Сетка рисуется пустышками `[]`; `columns = N` и `gap = N` — громкая ошибка; дефолт сетки живёт
      в ds, не в коде.
    enforcement: test
  - id: slot-plane.viewport-class-variants
    rule: >-
      Плоскость собирается вариантами по классу вьюпорта (`wide | mid | narrow`); браузер переключает
      вариант медиа-запросом, без рантайм-вычислений.
    enforcement: test
  - id: slot-plane.toolbar-filters-not-hidden-by-intersection
    rule: >-
      Тулбар-фильтры не скрываются эвристикой пересечения с картами: рисуются спек-объявленные слоты
      плюс флаг `Bound`; рендер рисует disabled, не прячет.
    enforcement: manual
  - id: slot-plane.catalog-page-entry
    rule: >-
      Catalog entry получает `page <pageId>`; сборка валидирует громко; fallback «первая запись»
      заменяется записанным умолчанием.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/layout/unified-slot-plane
    kind: extends
  - target: host/host/shell-composed-view
    kind: complements
  - target: presentation/layout/host-shell-slot-plane
    kind: complements
  - target: language/document/document-compile-pipeline
    kind: complements
  - target: language/document/dashboard-shell-wiring-pipeline
    kind: complements
  - target: data/dataflow/unified-graph-flow-and-routing
    kind: complements
  - target: presentation/filter/click-wiring-ssot
    kind: complements
  - target: presentation/card-click/eventsource-handler
    kind: complements
  - target: language/syntax/single-unit-file-type
    kind: complements
  - target: language/document/one-language
    kind: complements
  - target: presentation/layout/module-scope
    kind: complements
  - target: host/host-shell/dashhost-module
    kind: complements
  - target: presentation/layout/board-weights-and-filter-place
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/SlotPlaneBuilder.cs
        member: SlotPlaneBuilder.Build
      role: enforces
      invariants:
        - slot-plane.assembled-once-per-revision
        - slot-plane.route-independent
        - slot-plane.defaults-are-recorded
        - slot-plane.broken-reference-fails-assembly
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/SlotPlane.fs
        member: SlotPlane
      role: enforces
      invariants:
        - slot-plane.route-independent
        - slot-plane.defaults-are-recorded
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/SlotPlane.fs
        member: Slot
      role: enforces
      invariants:
        - slot-plane.tenant-is-document-graph-node
        - slot-plane.viewport-class-variants
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ShellBoardSlotResolver.cs
        member: ShellBoardSlotResolver.Resolve
      role: enforces
      invariants: [slot-plane.shell-is-a-grid-from-host-module]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/LayoutBoardRowPlacer.cs
        member: LayoutBoardRowPlacer.PlaceRow
      role: enforces
      invariants: [slot-plane.cell-model-star-sizing]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/GridDefaultBridge.fs
        member: GridDefaultBridge
      role: enforces
      invariants: [slot-plane.grid-drawn-with-empty-cells]
    - anchor:
        family: code
        file: src/DashSpec.Host/Configuration/HostShellBootstrap.cs
        member: HostShellBootstrap
      role: enforces
      invariants: [slot-plane.shell-is-a-grid-from-host-module]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/LayoutSlotRendererRegistry.cs
        member: LayoutSlotRendererRegistry.Supports
      role: enforces
      invariants: [slot-plane.render-dispatch-by-scope-and-kind]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Catalog/CatalogParser.fs
        member: CatalogParser
      role: enforces
      invariants: [slot-plane.catalog-page-entry]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/DashboardPageController.cs
        member: DashboardPageController.HostSectionBoardSlots
      role: subject
      invariants:
        - slot-plane.assembled-once-per-revision
        - slot-plane.session-is-overlay
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ToolbarFilterVisibility.cs
        member: ToolbarFilterVisibility.ResolveVisibleFilters
      role: exception
      invariants: [slot-plane.toolbar-filters-not-hidden-by-intersection]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ShellBoardSlotResolverTests.cs
        member: Unknown_slot_fails_loud_with_token_and_row
      role: enforces
      invariants: [slot-plane.shell-is-a-grid-from-host-module]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SlotPlaneBuilderTests.cs
        member: Demo_corpus_assembles_tabbed_routes_toolbar_and_interiors
      role: enforces
      invariants:
        - slot-plane.assembled-once-per-revision
        - slot-plane.route-independent
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SlotPlaneBuilderTests.cs
        member: Tabless_document_assembles_the_implicit_board_with_recorded_defaults
      role: enforces
      invariants: [slot-plane.defaults-are-recorded]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SlotPlaneBuilderTests.cs
        member: Layout_module_supports_nested_vstack_hstack_and_explicit_wide_mid_narrow_boards
      role: enforces
      invariants: [slot-plane.viewport-class-variants]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DashboardParseTests.cs
        member: Parse_layout_and_place
      role: enforces
      invariants: [slot-plane.grid-drawn-with-empty-cells]
---

## Доска на маршрут, жилец — узел графа

- Страницы владеют досками (page-board перекрывает tab-board) и фильтруют карточки
  (`ResolveContext`: карточки по `PageId`) — плоскость предвычисляет **эффективную доску на каждый
  маршрут** (все вкладки × их страницы + безстраничные вкладки), хост — один lookup по активному
  маршруту, без веток.
- Соответствие «скомпилированная штука ↔ её визуальная запись» сегодня живёт на рендере
  (`ResolveLayoutCardRef` в контроллере, по-рендерные вызовы планировщиков) и переезжает по моменту
  раньше, не переделываясь.
- Все существующие планировщики (`PlanHostSectionBoard*`, `PlanHostPageToolbar`, `PlanCardInterior`,
  компакторы / резолверы) остаются на своих местах — их вывод ложится в плоскость. Никакого порта:
  переписывание работающей математики без второго инстанса — churn
  (presentation/card-click/eventsource-handler).
- Вложенность — существующая: две сетки (host → card) + nest/group; слот карточки на доске вкладки и
  `CardInteriors[cardId]` — ключом `CardId`; placement — метка на слоте, как `Grid.Row`.
- Открытое ребро (честно): у графа документа нет узлов `Nest` / `Group` — это структурные
  контейнеры; их слот-рамки решаются при P0 по живому инстансу (либо структурные узлы входят в
  граф, либо рамка группы держит ссылку на свою декларацию) — не предрешается здесь.
- Сейчас узлы `Nest` и `Group` в графе есть (`DocumentWiringGraphBuilder`, `WiringNodeKind`); их
  внутренние доски собирает `SlotPlaneBuilder.PlanNestedBoards` в `Slot.Inner`.

## Оболочка — из host-модуля

Раскладка оболочки живёт в ds — scope-host борда host-модуля (`import layouts from <ns>`;
грамматика presentation/layout/module-scope и host/host-shell/dashhost-module уже была), — и хост
рендерит свой ds **сначала**: слоты хрома + слот `content`, размещение как записано. Слоты хрома не
входят в wiring-граф дашборда (нет проводки — нечего графить). Резолвер один —
`ShellBoardSlotResolver` (Runtime, соответствие); встроенный дефолт читает `HostShellBootstrap`
(ресурс хоста, не второй резолвер).

## Модель клетки — star-sizing как в WPF Grid

Строка борды — массив клеток, борда — матрица (люди записывают текстом именно массивы и матрицы).
Клетка — три состояния:

- `имя` — Auto (по контенту);
- `имя:вес` — N* (доля свободного места, как `ref:weight` в
  presentation/layout/board-weights-and-filter-place; вес — положительное целое, дефолт 1);
- `.` — пустая N* (резинка: свободное место — растяжка, `.:вес` — пропорция между резинками).

Сейчас резинка записывается `[]` (с весом — `[]:вес`): `LayoutBoardCellParser.parseCell` понимает
`[]` и `[]:вес`, точка-резинка не используется — см. раздел «Сетка рисуется пустышками».

**Запись одна для всех борд, дефолт читает потребитель**: карточные ряды —
`LayoutBoardRowPlacer.PlaceRow` (вес = доля ряда, одна клетка — вся ширина, последняя — остаток);
хром-ряды — `ShellBoardSlotResolver` (имя без веса = Auto, кнопка — своей ширины; `content` —
жадный, занимает клетку целиком; ряд из одних резинок — громко). Повторы имён для спанов
отвергнуты: спан по строке — числом (`content:3` — как `3*`), не повторением. Сайдбар — строкой
матрицы (строка тела тянется вниз: рендер — колонка flex, тело — `flex:1`), rowspan не нужен.

## Сетка рисуется пустышками `[]`

`layout grid` — рисунок из `[]`-клеток (токен-целое в лексере, `[` сразу `]`): сколько рядов
нарисовано — столько строк, сколько `[]` в ряду — столько колонок (самый широкий ряд выигрывает;
jagged-формы вальны). Пустышка — одна сущность везде: и в рисунке сетки, и пустая клетка в борде
(точка-резинка умерла, `[]` вместо неё). Дефолт сетки живёт в ds, не в коде: хост регистрирует
рисунок из встроенного `host.ds` (тот же файл, что несёт shell-борду) как умолчание для документов
без своей сетки (`GridDefaultBridge`, `LayoutProjector.defaultGrid`); нигде нет — громко. В
юнит-тестах тот же стенд регистрируется явно (ModuleInitializer где C#, `do ensure ()` где F# — F#
ModuleInitializer не умеет). Layout-модули несут опциональный одиночный `grid`-блок перед бордой
(`LayoutBoardDefinition.GridColumns`, 0 = не нарисован). Зазоры похоронены: `GapPx` мёртв — зазор —
визуальный слой (CSS `clamp`, «дышит»), не спека; `LayoutDefinition` несёт только `Columns`.

## Приёмка фундамента — визуальная

Плоскость считается готовой по срезу, когда тупая диспетчеризация этого среза даёт задуманный вид
(conformance-цели — экраны образца «взрослого BI», HTML-образец), включая масштаб и классы
вьюпорта. Фундамент не уезжает в абстракцию, потому что его проверяют глаза.

## Адаптивность — варианты по классу вьюпорта

Геометрия была статичной и слепой: фиксированные пиксели и фиксированное число колонок, ни одного
`@media` / breakpoint / `minmax` по вьюпорту во всей вёрстке; при зуме контент растёт, зазор стоит,
на неудачных вьюпортах колонки не заполняются. Решение по формуле «браузер один → всё
предварительно посчитать перед собственно размещением»: та же математика планировщиков прогоняется
раз на класс (`wide | mid | narrow` — стартовый набор по живым инстансам,
presentation/card-click/eventsource-handler): компакция, спаны и умолчания считаются под доступное
место каждого класса. В CSS-проекции допустимы fluid-токены (`clamp()`, `fr`) внутри класса.

## Переключение потребителей — по одному месту вызова

Код планировщиков не переезжает — переезжает вызов; видимое поведение сохранено на каждом шаге.

| Вызов / эвристика сегодня | Становится |
|-------------------|------------|
| `DashboardFiltersSection.razor` → `PlanHostPageToolbar` на отрисовке | Чтение среза `PageToolbars[pageId]` |
| `DashboardPageController` → `PlanHostSectionBoard*` на каждый запрос | Чтение среза `SectionBoards[sectionId]` |
| Per-render `PlanCardInterior` (Viz-расширение) / `ResolveInteriorPlacements` | Чтение среза `CardInteriors[cardId]` |
| «Первая вкладка» (`DashboardPageController`) | `InitialRoute.SectionId` — записанное умолчание |
| «Первая страница» (`ResetActivePageForSection`, дубль `SectionLayoutCompactor`) | `InitialRoute.PageId` — записанное умолчание |
| Скрытие nav при `Count > 1` (6 мест) | Рисуется объявленное; умолчание — записано |
| Label-эвристика `Tabs.Count > 1` (`DisplayResolution.ResolveSectionLabel`) | Label в артефакте, Host читает готовое |
| `ToolbarFilterVisibility` (пересечение с картами) | Спек-объявленные слоты + флаг `Bound`; рендер рисует disabled, не прячет (host/host/shell-composed-view) |
| Fallback-ряд тулбара / `RecomputeToolbarPlacements` | Умолчание, записанное при сборке |

Сейчас срезы называются `SlotPlane.Boards[route]`, `SlotPlane.Toolbars[route]` (ключ `BoardRoute` —
вкладка + страница) и `SlotPlane.CardInteriors[cardId]`; контроллер читает их в `HostSectionBoardSlots`,
`RecomputeSectionPlacements` и `RecomputeToolbarPlacements`.

## Migration (ломающая, авторы — только мы)

| Сегодня | Цель |
|---------|------|
| Планировщики зовутся на каждом рендере каждым потребителем | `SlotPlaneBuilder` собирает все срезы раз на ревизию; планировщики на своих местах, потребляются сборкой |
| `DashboardPageController`: first-tab / first-page / count-гейты / labels / fallback-ряд | Читает плоскость + сессию; гейты удаляются по одному |
| `Home.razor` SectionBar / PagePicker с `Count > 1` | Полосы — срезы плоскости (далее `nav_tree`-плагин, presentation/layout/host-shell-slot-plane) |
| `ToolbarFilterVisibility` в цепочке | Спек-слоты + `Bound`; тесты флага вместо видимости |
| Каталог: «первая запись» по умолчанию | Ошибка с записанным умолчанием |

## Implementation phases

| Phase | Deliverable |
|-------|-------------|
| **P0** | `SlotPlane` + `SlotPlaneBuilder` (потребляет `LayoutSlotEngine.Plan*` по всем scope / владельцам) + сборка в bootstrap + дамп (conformance-fixture) + headless-тесты без Blazor. Рендер пока не трогаем |
| **P1** | Потребители Surface переключаются по одному месту вызова: per-render резолвы → чтение срезов; fallback-ряды → `RecordedDefaults`; каждый шаг — видимое поведение сохранено |
| **P2** | Оболочка = ещё один грид: сайдбар = слот `nav` в первой колонке, host-доска в плоскости; `page <id>` в каталоге |
| **P4** | Адаптивные варианты: классы вьюпорта в плоскости, медиа-запросы в CSS-проекции, fluid-токены; conformance по масштабу |
| **P3 Studio** | Отложено — всё делается ради визуала, Studio потом |

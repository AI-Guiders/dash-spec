---
type: Index
title: "ADR index — dash-spec"
description: "Автоматический индекс ADR (179 решений); генерируется scripts/gen-adr-index.py — не редактировать руками."
tags: [adr, index, dashspec]
language: ru-RU
---

# ADR index

Производное состояние (OKF): список строится из frontmatter. Новые решения адресуются DOD;
неперенесённые документы временно сохраняют старые идентификаторы.
Запуск: `python scripts/gen-adr-index.py`; проверка: `python scripts/gen-adr-index.py --check`.

| Identity | Title | Status |
|----------|-------|--------|
| [compiler/compiler/precompiled-report-bundles](compiler/compiler/precompiled-report-bundles.md) | Предкомпилированные пакеты отчётов (Precompiled Report Bundles) и двухрежимная загрузка в IReportSpecBootstrap | draft |
| [compiler/compiler/report-compiler-port](compiler/compiler/report-compiler-port.md) | Порт компилятора языка: хост читает .ds только через IReportCompiler | accepted |
| [compiler/modeling-execution/language-affinity](compiler/modeling-execution/language-affinity.md) | Language affinity — Modeling (F#) vs Execution (C#) | accepted |
| [compiler/modeling-execution/split-fsharp](compiler/modeling-execution/split-fsharp.md) | Modeling vs Execution — product DSL split (F# parse) | accepted |
| [compiler/resolution/registry](compiler/resolution/registry.md) | Resolution registry — единая точка «кто побеждает» | accepted |
| [compiler/resolution/report-time-basis-and-work-calendar](compiler/resolution/report-time-basis-and-work-calendar.md) | Report time basis (calendar vs working) and work calendar v1 | accepted |
| [compiler/stdlib/presentation-presets](compiler/stdlib/presentation-presets.md) | Презентационные умолчания — декларативные пресеты stdlib | accepted |
| [data/connectors/as-plugins](data/connectors/as-plugins.md) | Коннекторы как плагины | accepted |
| [data/connectors/sqlite-landing-zone](data/connectors/sqlite-landing-zone.md) | SQLite landing zone — мульти-источник через локальную файл-БД | draft |
| [data/connectors/witdb-connector](data/connectors/witdb-connector.md) | Коннектор witdb: встроенная база как источник данных | accepted |
| [data/dataflow/cockpit-separation](data/dataflow/cockpit-separation.md) | Dashflow — federation DataFlow (separate from Cockpit) | accepted |
| [data/dataflow/data-plane](data/dataflow/data-plane.md) | Dashflow data plane: sources, transformers, card inputs | accepted |
| [data/dataflow/default-flow-wiring](data/dataflow/default-flow-wiring.md) | Default flow wiring — компилятор синтезирует линейные дуги карточек | accepted |
| [data/dataflow/flow-composition-subprocess](data/dataflow/flow-composition-subprocess.md) | Composable flows (BPMN-style subprocess) | accepted |
| [data/dataflow/qualified-flow-graph-kinds](data/dataflow/qualified-flow-graph-kinds.md) | Qualified flow graph kinds | accepted |
| [data/dataflow/report-page-data-flow](data/dataflow/report-page-data-flow.md) | Report/page data flow | accepted |
| [data/dataflow/report-scope-routing-and-events](data/dataflow/report-scope-routing-and-events.md) | Report-scope routing and events | accepted |
| [data/dataflow/unified-graph-flow-and-routing](data/dataflow/unified-graph-flow-and-routing.md) | Unified Graph — one wire syntax | accepted |
| [data/row-types/authored-surface-for-inferred-types](data/row-types/authored-surface-for-inferred-types.md) | Authored surface для выведенных типов — эмит через AST, статус не различается | accepted |
| [data/row-types/batch-analyzers](data/row-types/batch-analyzers.md) | Typed row batch (`rows R`): wire model and analyzer rules | accepted |
| [data/row-types/compiled-by-dsc](data/row-types/compiled-by-dsc.md) | Row types компилируются в CLR-типы (dsc build types, Roslyn) — доменный объект доезжает до рендера | accepted |
| [data/row-types/modular-typed-rows-in-wiring-graph](data/row-types/modular-typed-rows-in-wiring-graph.md) | Модульные сборки TypedRows и хранение соответствия типов строкам и сборкам прямо в WiringGraph | accepted |
| [data/sql-dialect/datasource-and-dialect](data/sql-dialect/datasource-and-dialect.md) | `sqldialect` и семантика SQL-источников | accepted |
| [data/transform/db-transforms-full-coverage](data/transform/db-transforms-full-coverage.md) | Composite sources — join/union как конструкторы источников, window как линейный db-шаг | accepted |
| [data/transform/fill-dates](data/transform/fill-dates.md) | Transform `fill_dates` — явная достройка пропущенных дат периода | accepted |
| [data/transform/fill-dates-database](data/transform/fill-dates-database.md) | Transform `fill_dates` на стороне БД — отложено | draft |
| [data/transform/group-by-branch](data/transform/group-by-branch.md) | Группировка — ветка графа в отдельный порт карточки (database-transform) | accepted |
| [data/transform/plugins](data/transform/plugins.md) | Dataflow transforms as plugins | accepted |
| [data/transform/port-type-inference](data/transform/port-type-inference.md) | Transform port type inference — компилятор выводит типы портов трансформеров из входных рёбер и алгебры шагов | accepted |
| [data/transform/runtime-grouping](data/transform/runtime-grouping.md) | Группировка и порядок — runtime-шаги потока; сводка — отдельный database-шаг | accepted |
| [data/types/dashflow-type-system](data/types/dashflow-type-system.md) | Dashflow type system — strict static, value-only | accepted |
| [data/types/optional-field-columns](data/types/optional-field-columns.md) | optional — только про пустое значение: тип строки называет колонки, которые источник возвращает | draft |
| [data/types/plugins](data/types/plugins.md) | Semantic types as plugins | accepted |
| [data/views/managed-views](data/views/managed-views.md) | DashSpec-managed views — публикация создаёт view в БД из флоу-графа (dsc build views) | accepted |
| [host/catalog/dashcatalog](host/catalog/dashcatalog.md) | `.dashcatalog` and report catalog | accepted |
| [host/control-center/plugin-owned-sections](host/control-center/plugin-owned-sections.md) | Control Center sections as plugin contributions | accepted |
| [host/control-center/stack-menu](host/control-center/stack-menu.md) | Меню Control Center рисует роль меню активного рендер-стека | draft |
| [host/control-center/witdb-settings](host/control-center/witdb-settings.md) | Host Control Center + WitDB settings SSOT | accepted |
| [host/dev-spec/resolve-and-dashboard-palette](host/dev-spec/resolve-and-dashboard-palette.md) | Dev spec resolve, dashboard palette | accepted |
| [host/git-catalog/plugin-owned-module](host/git-catalog/plugin-owned-module.md) | Git catalog lifecycle as a built-in plugin | accepted |
| [host/git-catalog/push-sync](host/git-catalog/push-sync.md) | Git catalog sync on push (webhook), poll as safety net | accepted |
| [host/git-catalog/source](host/git-catalog/source.md) | Git catalog source | accepted |
| [host/host-shell/dashhost-module](host/host-shell/dashhost-module.md) | `.dashhost` — оболочка Host с контентом продукта | accepted |
| [host/host-telemetry/channel-backed-telemetry-store](host/host-telemetry/channel-backed-telemetry-store.md) | Телеметрия и логи хоста: один фоновый писатель и отчёт самодиагностики | accepted |
| [host/host/card-refresh-scopes](host/host/card-refresh-scopes.md) | Host refresh scopes for click effects | accepted |
| [host/host/presentation-layering](host/host/presentation-layering.md) | Host presentation layering | accepted |
| [host/host/shell-composed-view](host/host/shell-composed-view.md) | Host as shell — composed view, no UI defaults | accepted |
| [host/host/solid-ports-viz-registry](host/host/solid-ports-viz-registry.md) | Host SOLID ports and viz plugin registry | accepted |
| [host/host/ui-copy-ssot](host/host/ui-copy-ssot.md) | Host UI copy — SSOT and build-time freeze | accepted |
| [host/release/boundary](host/release/boundary.md) | Релизная граница — в релиз попадает только платформа, сборка идёт из git-дерева тега | accepted |
| [host/surface-blazor/as-plugins-bff](host/surface-blazor/as-plugins-bff.md) | Surfaces as plugins — viewer-agnostic platform + BFF | accepted |
| [host/surface-blazor/embedded-report-component](host/surface-blazor/embedded-report-component.md) | Встраиваемый компонент отчёта с изолированной сессией | accepted |
| [host/surface-blazor/platform-surfaces-viewer-split](host/surface-blazor/platform-surfaces-viewer-split.md) | DashSpec Platform vs surfaces (Web Host = viewer) | accepted |
| [host/surface-blazor/separation-and-contract-testing](host/surface-blazor/separation-and-contract-testing.md) | Surface.Blazor — full separation and contract testing | accepted |
| [language/block-grammar/block-and-member-grammar](language/block-grammar/block-and-member-grammar.md) | Block and member grammar (parse spine) | accepted |
| [language/block-grammar/diagram-block-from-tree](language/block-grammar/diagram-block-from-tree.md) | Блок диаграммы читается по дереву разбора, а не по токенам | draft |
| [language/block-grammar/filters-pipe-table](language/block-grammar/filters-pipe-table.md) | Filters pipe-table — `filters { \| id \| bind \| … \| }` | accepted |
| [language/block-grammar/labeled-end-closers](language/block-grammar/labeled-end-closers.md) | Containers close with a labeled end | accepted |
| [language/block-grammar/table-column-formats-block](language/block-grammar/table-column-formats-block.md) | Table column formats — `formats` block | accepted |
| [language/block-grammar/table-columns-pipe-table](language/block-grammar/table-columns-pipe-table.md) | Table columns pipe-table — `id \| format \| label \| sorting` | accepted |
| [language/block-grammar/value-resolvers](language/block-grammar/value-resolvers.md) | Value Resolvers — выражения `from_*` для внешних источников данных | draft |
| [language/card/bind-only-filters](language/card/bind-only-filters.md) | `bind` — единственный список фильтров карточки | accepted |
| [language/card/display-vocabulary-no-as](language/card/display-vocabulary-no-as.md) | Display vocabulary — remove `as` | draft |
| [language/card/structured-card-and-report-composition](language/card/structured-card-and-report-composition.md) | Структурированный card и report как composition | accepted |
| [language/construct/hierarchy-three-tiers](language/construct/hierarchy-three-tiers.md) | Иерархия конструктов — три уровня (ObjectConstruct → CollectionConstruct → MatrixConstruct) с единственными точками входа | accepted |
| [language/construct/multi-form-constructs](language/construct/multi-form-constructs.md) | Multi-form constructs — `Construct.declare` | accepted |
| [language/construct/pluggable-compiler-microkernel-and-value-types](language/construct/pluggable-compiler-microkernel-and-value-types.md) | Плагинное микроядро компилятора, единая контейнерная грамматика (UnitGrammar / ConstructForm), доменные ValueTypes и самодостаточные правила | accepted |
| [language/data-source/sql-datasource-carriers](language/data-source/sql-datasource-carriers.md) | `datasource sql` — носители query и file (без legacy) | accepted |
| [language/data-source/structured-sources](language/data-source/structured-sources.md) | Structured tabular sources: file, inline column and static carriers | draft |
| [language/diagram/column-as](language/diagram/column-as.md) | 'Column binding — `column as "Label"`' | accepted |
| [language/diagram/data-families-by-plugins](language/diagram/data-families-by-plugins.md) | Data families are declared by plugins; the card pipeline does not switch on a closed list | accepted |
| [language/diagram/kind-catalog](language/diagram/kind-catalog.md) | Diagram kind — вертикальная плагинная способность и каталог-композиция (SSOT) | accepted |
| [language/diagram/kinds-registry](language/diagram/kinds-registry.md) | Diagram kinds — registry вместо enum | accepted |
| [language/document/authoring-layers](language/document/authoring-layers.md) | Document grammar — blocks, `.dashinclude`, `report` | accepted |
| [language/document/dashboard-shell-wiring-pipeline](language/document/dashboard-shell-wiring-pipeline.md) | Dashboard shell wiring pipeline (SSOT) | accepted |
| [language/document/document-compile-pipeline](language/document/document-compile-pipeline.md) | Document compile pipeline (phase registry) | accepted |
| [language/document/file-includes-and-stdlib](language/document/file-includes-and-stdlib.md) | File includes and stdlib (PlantUML-style) | superseded |
| [language/document/import-namespaces](language/document/import-namespaces.md) | Compiler modules — `namespace` and `import` | accepted |
| [language/document/module-kinds-by-plugins](language/document/module-kinds-by-plugins.md) | Module kinds are declared by plugins; no kind is special-cased by name | accepted |
| [language/document/modules-using-import](language/document/modules-using-import.md) | Document modules: `using` / `import` instead of preprocessor `!include` | superseded |
| [language/document/one-language](language/document/one-language.md) | One language | accepted |
| [language/document/runtime-directive](language/document/runtime-directive.md) | `@runtime` — manifest вне DSL | accepted |
| [language/document/tab-modules](language/document/tab-modules.md) | Модули вкладок: `@tab` и ссылка `tab … dashspec` из родительского дашборда | accepted |
| [language/extension-block/plugins](language/extension-block/plugins.md) | Extension blocks and plugins | accepted |
| [language/formatting/editorconfig-and-document-formatter](language/formatting/editorconfig-and-document-formatter.md) | EditorConfig floor + DashSpec document formatter (MLP) | accepted |
| [language/phrase/templates-and-scopes](language/phrase/templates-and-scopes.md) | Phrase templates and document scopes | accepted |
| [language/report/author-navigation-surface](language/report/author-navigation-surface.md) | Author navigation surface — `report` → `section` → `page` → `card` → `view` → `diagram` | accepted |
| [language/report/scale-pages-gates-and-suites](language/report/scale-pages-gates-and-suites.md) | Report scale — `page`, `gate`, `phase`, catalog `group` | accepted |
| [language/rich-text/creole-subset](language/rich-text/creole-subset.md) | Rich text — Creole-subset (не PlantUML engine) | accepted |
| [language/syntax/declarative-syntax-grammar-graph](language/syntax/declarative-syntax-grammar-graph.md) | Декларативный граф грамматики синтаксиса (DashSpecGrammarGraph): единый автомат вложенности контейнеров и цепочек токенов | accepted |
| [language/syntax/doc-comments-and-self-documenting-language](language/syntax/doc-comments-and-self-documenting-language.md) | Документирующие комментарии (/// Markdown Doc Comments), i18n через module texts и генератор самодокументируемой спецификации (dsc doc & /help) | accepted |
| [language/syntax/inductive-operator-composition](language/syntax/inductive-operator-composition.md) | Индуктивная композиция операторов (OperatorAtom и Operator.Composite / Circumfix) в лексере и синтаксическом дереве | accepted |
| [language/syntax/single-unit-file-type](language/syntax/single-unit-file-type.md) | Single compilation-unit file type (`.ds`) and `module <kind> <id>` envelope | accepted |
| [language/syntax/typed-clause-and-block-keywords](language/syntax/typed-clause-and-block-keywords.md) | Строго типизированные AST и доменные свойства таблиц | accepted |
| [language/syntax/unified-graph-pipeline-and-typed-ast](language/syntax/unified-graph-pipeline-and-typed-ast.md) | Единый графовый конвейер (parse → graph → IR) и типизированный AST членов | accepted |
| [language/toolbar/spec-ergonomics](language/toolbar/spec-ergonomics.md) | `on`, `toolbar`, `use card.*`, `bind dashboard` | accepted |
| [plugins/abstractions/sdk](plugins/abstractions/sdk.md) | DashSpec SDK (plugin author surface) | accepted |
| [plugins/command-catalog/emit-drift-gate](plugins/command-catalog/emit-drift-gate.md) | Command catalog emit drift gate | deprecated |
| [plugins/composition/dsc-cli-composition-root](plugins/composition/dsc-cli-composition-root.md) | dsc — CLI composition root; компилятор — библиотека за контрактом | accepted |
| [plugins/composition/plugin-owned-routes](plugins/composition/plugin-owned-routes.md) | Маршруты плагина — множество маршрутизируемых сборок как единственный источник истины | accepted |
| [plugins/designer/diagram-discoverability](plugins/designer/diagram-discoverability.md) | Diagram Designer — discoverability через VIEW + diagram (не question entity) | draft |
| [plugins/input/input-module](plugins/input/input-module.md) | `module input`: the report pipeline turned toward writing | accepted |
| [plugins/plugin-kernel/families-and-microkernel-host](plugins/plugin-kernel/families-and-microkernel-host.md) | Plugin families and microkernel host | accepted |
| [plugins/studio/host-plugin](plugins/studio/host-plugin.md) | >- | accepted |
| [plugins/viz/render-plugins](plugins/viz/render-plugins.md) | Diagram library presets and viz render plugins | superseded |
| [plugins/viz/vertical-viz-plugins](plugins/viz/vertical-viz-plugins.md) | Vertical viz render plugins | accepted |
| [presentation/api/dashboard-api-on-modeling](presentation/api/dashboard-api-on-modeling.md) | Dashboard API: типовые команды на Modeling + Execution | proposed |
| [presentation/card-click/bounded-interactions](presentation/card-click/bounded-interactions.md) | Bounded `on click` interactions | accepted |
| [presentation/card-click/eventsource-handler](presentation/card-click/eventsource-handler.md) | EventSource + Handler — the interaction subsystem | draft |
| [presentation/card-click/sourced-clicks](presentation/card-click/sourced-clicks.md) | Sourced clicks — `on <source> click` + the click table | accepted |
| [presentation/card-interior/flow](presentation/card-interior/flow.md) | Card wiring (links only) | accepted |
| [presentation/card-interior/layout-board](presentation/card-interior/layout-board.md) | Доска раскладки внутренностей карточки | accepted |
| [presentation/card-interior/legend-slot](presentation/card-interior/legend-slot.md) | Легенда — слот интерьера карточки; внутри она список, размещённый таблицей | accepted |
| [presentation/card-interior/multi-slot](presentation/card-interior/multi-slot.md) | Несколько слотов диаграмм в карточке (без legacy-стека хоста) | accepted |
| [presentation/card-interior/switch-slot-payloads](presentation/card-interior/switch-slot-payloads.md) | Switch slot — one diagram slot with several payloads | accepted |
| [presentation/card/bound-filters-chrome](presentation/card/bound-filters-chrome.md) | Card chrome bound_filters: hidden, toolbar_only or chips | accepted |
| [presentation/card/cell-drill-tabular-payload](presentation/card/cell-drill-tabular-payload.md) | Cell drill via table + tabular payload sources | accepted |
| [presentation/card/chart-chrome-merge](presentation/card/chart-chrome-merge.md) | Chart chrome merge (`chrome { use … }`) | accepted |
| [presentation/card/chrome-contributor-family](presentation/card/chrome-contributor-family.md) | Card chrome is a plugin contributor family | accepted |
| [presentation/card/fold-chrome](presentation/card/fold-chrome.md) | Card fold chrome (BI viewport) | accepted |
| [presentation/card/fullscreen-detail-payload](presentation/card/fullscreen-detail-payload.md) | Fullscreen detail payload (без Other) | accepted |
| [presentation/card/missing-column-hint](presentation/card/missing-column-hint.md) | Ошибка «нет такой колонки» называет фильтр, который попросил колонку | draft |
| [presentation/card/transform-diagramlibrary](presentation/card/transform-diagramlibrary.md) | `presentation`, `transform` и `@diagramlibrary` | accepted |
| [presentation/category-chart/bar-reference-markers](presentation/category-chart/bar-reference-markers.md) | Bar reference markers (purchased seats / entitlement) | accepted |
| [presentation/category-chart/color-column](presentation/category-chart/color-column.md) | Category chart color — column binding | accepted |
| [presentation/charts/declared-presentation-properties](presentation/charts/declared-presentation-properties.md) | Оформление диаграммы объявляется в spec, а не в host | accepted |
| [presentation/charts/recipes-coords-channels](presentation/charts/recipes-coords-channels.md) | Chart recipes — coords / channels / marks (narrow) | superseded |
| [presentation/charts/scale-and-color-properties](presentation/charts/scale-and-color-properties.md) | Diagram scale and color properties | accepted |
| [presentation/charts/series-colors](presentation/charts/series-colors.md) | Цвета серий диаграмм в спеке | accepted |
| [presentation/commands/ccl-locale-typed-value-input](presentation/commands/ccl-locale-typed-value-input.md) | CCL locale typed value input (DashSpec adapter) | accepted |
| [presentation/commands/date-filter-grain-constructors](presentation/commands/date-filter-grain-constructors.md) | Date filter grain constructors | accepted |
| [presentation/commands/date-filter-value-constructor](presentation/commands/date-filter-value-constructor.md) | Date filter value constructor (CCL) | accepted |
| [presentation/commands/filter-command-palette](presentation/commands/filter-command-palette.md) | Палитра команд фильтров (адаптер к CommandPlane) | accepted |
| [presentation/display/bindings](presentation/display/bindings.md) | Display bindings (`bind display`) | accepted |
| [presentation/filter/click-set-target-scope](presentation/filter/click-set-target-scope.md) | Click `set` follows the filter's declared scope | accepted |
| [presentation/filter/click-wiring-ssot](presentation/filter/click-wiring-ssot.md) | SSOT проводки фильтров клика | accepted |
| [presentation/filter/derive-from-source-grain](presentation/filter/derive-from-source-grain.md) | Filter derive: a filter follows a source filter for a grain | accepted |
| [presentation/filter/filters-as-flow-nodes](presentation/filter/filters-as-flow-nodes.md) | Фильтры — узлы графа потоков (transform с типизированным параметром) | draft |
| [presentation/filter/options-data-domain](presentation/filter/options-data-domain.md) | Опции field-фильтра — из скоупа экземпляра (домен данных владельца) | superseded |
| [presentation/filter/page-toolbar-line](presentation/filter/page-toolbar-line.md) | A page lists its toolbar filters in a page flow block | accepted |
| [presentation/filter/scopes-and-toolbar-grouping](presentation/filter/scopes-and-toolbar-grouping.md) | Фильтры — bind, show, видимость и раскладка | accepted |
| [presentation/filter/widget-contributor-family](presentation/filter/widget-contributor-family.md) | Filter widgets are a plugin contributor family | accepted |
| [presentation/filter/widget-plugins](presentation/filter/widget-plugins.md) | Vertical filter widget plugins | accepted |
| [presentation/filter/widget-role-contract](presentation/filter/widget-role-contract.md) | Контракт ролей фильтров — skin уходит стеку, реализации становятся замещаемыми | accepted |
| [presentation/gantt/timeline-renderer](presentation/gantt/timeline-renderer.md) | Gantt: один вид, один payload, рисует рендерер стека | accepted |
| [presentation/layout/assembled-slot-plane](presentation/layout/assembled-slot-plane.md) | Собранная слотовая плоскость — SSOT визуальной композиции | accepted |
| [presentation/layout/board-nest](presentation/layout/board-nest.md) | Layout board nest (cell as grid) | accepted |
| [presentation/layout/board-weights-and-filter-place](presentation/layout/board-weights-and-filter-place.md) | Layout board weights and filter `place` | accepted |
| [presentation/layout/card-groups](presentation/layout/card-groups.md) | Layout card groups (GroupBox) | accepted |
| [presentation/layout/card-ref-and-layout-board](presentation/layout/card-ref-and-layout-board.md) | Card `ref` and tab layout board | accepted |
| [presentation/layout/dashlayout-include](presentation/layout/dashlayout-include.md) | `.dashlayout` и `include layout` | accepted |
| [presentation/layout/explicit-grid-placement](presentation/layout/explicit-grid-placement.md) | Расположение карточки задаётся явной сеткой | accepted |
| [presentation/layout/form-field-slots](presentation/layout/form-field-slots.md) | Двухколоночная сетка настроек `shape = table` на слотах стека и доски секций My view | accepted |
| [presentation/layout/host-shell-slot-plane](presentation/layout/host-shell-slot-plane.md) | Оболочка хоста как слотовая плоскость — nav-плагин и открытые контент-слоты | accepted |
| [presentation/layout/module-scope](presentation/layout/module-scope.md) | mandatory `scope` in `.dashlayout` | accepted |
| [presentation/layout/row-template](presentation/layout/row-template.md) | Области раскладки `slot` и `row` — доска внутри слота и строка элемента списка | accepted |
| [presentation/layout/single-declaration-and-layout-ids](presentation/layout/single-declaration-and-layout-ids.md) | Single declaration and layout by canonical id | draft |
| [presentation/layout/slot-fill-and-fixed-frame](presentation/layout/slot-fill-and-fixed-frame.md) | Слот подробностей занимает высоту карточки, таблица берёт строки по высоте, диаграмма может стоять в фиксированной рамке | draft |
| [presentation/layout/slot-position-by-viewer](presentation/layout/slot-position-by-viewer.md) | Зритель выбирает, с какой стороны карточки стоит слот с ролью | accepted |
| [presentation/layout/toolbar-ref-and-layout-board](presentation/layout/toolbar-ref-and-layout-board.md) | Filter `ref` and toolbar layout board | accepted |
| [presentation/layout/unified-slot-plane](presentation/layout/unified-slot-plane.md) | Unified layout slot plane (host grid = card grid) | accepted |
| [presentation/localization/report-culture-defaults](presentation/localization/report-culture-defaults.md) | Report culture as locale SSOT | accepted |
| [presentation/matrix/axis-scroll-sticky](presentation/matrix/axis-scroll-sticky.md) | Matrix heatmap — sticky axis scroll | accepted |
| [presentation/placement/flow](presentation/placement/flow.md) | Поток размещения (поверхности фильтров) | accepted |
| [presentation/radzen/heatmap-feedback](presentation/radzen/heatmap-feedback.md) | Radzen-тепловая карта — паритет и размеры от контента | accepted |
| [presentation/radzen/table-grid-extras](presentation/radzen/table-grid-extras.md) | Radzen-рендер — паритет фич с self-made | accepted |
| [presentation/render-stack/effective-theme](presentation/render-stack/effective-theme.md) | Тема — домен стека: зрительский выбор и резолвер у стека, хост про стек не знает | draft |
| [presentation/render-stack/menu-role-without-business](presentation/render-stack/menu-role-without-business.md) | Меню — граф пунктов без бизнес-нагрузки: хост строит, стек рисует | draft |
| [presentation/render-stack/renderer-resolution](presentation/render-stack/renderer-resolution.md) | One family, one renderer; a kind nobody draws does not exist; SelfMade and Chart.js are removed | accepted |
| [presentation/render-stack/stack-as-plugin-family](presentation/render-stack/stack-as-plugin-family.md) | Стек — семейство плагинов: spine-плагин визуального языка, рендереры — отдельные | draft |
| [presentation/render-stack/stack-choice-and-theme-token](presentation/render-stack/stack-choice-and-theme-token.md) | Рендер-стек — выбор визуального фреймворка и тема как токен | accepted |
| [presentation/tooltip/inspect-tooltip-presentation-split](presentation/tooltip/inspect-tooltip-presentation-split.md) | Tooltip as entity (content only) | accepted |
| [presentation/viewer/local-overrides](presentation/viewer/local-overrides.md) | Локальные предпочтения зрителя перекрывают presentation отчёта | accepted |
| [presentation/viz-axis/axis-presentation](presentation/viz-axis/axis-presentation.md) | Viz axis presentation (diagram-agnostic) | accepted |
| [quality/analyzers/data-acquisition-boundary](quality/analyzers/data-acquisition-boundary.md) | Data Acquisition и Data Flow — границы и анализаторы DSPEC | accepted |
| [quality/anchors/vscode-anchor-navigation](quality/anchors/vscode-anchor-navigation.md) | Навигация по якорям ADR в VS Code — расширение над библиотекой якорей экосистемы | draft |
| [quality/architecture-tests/build-guards](quality/architecture-tests/build-guards.md) | Architecture build guards — analyzers + source rules | accepted |
| [quality/architecture-tests/surfaces-read-ir-must-not-parse](quality/architecture-tests/surfaces-read-ir-must-not-parse.md) | Surfaces read the F# IR; they must not parse | accepted |
| [quality/block-grammar/property-based-testing](quality/block-grammar/property-based-testing.md) | Property-based testing — парсеры и грамматики как исполняемые законы | draft |

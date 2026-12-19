---
type: Index
title: "ADR index — dash-spec"
description: "Автоматический индекс ADR (157 решений); генерируется scripts/gen-adr-index.py — не редактировать руками."
tags: [adr, index, dashspec]
language: ru-RU
---

# ADR index

Производное состояние (OKF): список строится из frontmatter. Новые решения адресуются DOD;
неперенесённые документы временно сохраняют старые идентификаторы.
Запуск: `python scripts/gen-adr-index.py`; проверка: `python scripts/gen-adr-index.py --check`.

| Identity | Title | Status |
|----------|-------|--------|
| [DASHSPEC-ADR-0001](DASHSPEC-ADR-0001-connectors-as-plugins.md) | Коннекторы как plugins | Accepted |
| [DASHSPEC-ADR-0002](DASHSPEC-ADR-0002-layout-and-presentation.md) | Layout и presentation в spec | Accepted |
| [DASHSPEC-ADR-0003](DASHSPEC-ADR-0003-diagram-kinds-registry.md) | Diagram kinds — registry вместо enum | Accepted |
| [DASHSPEC-ADR-0004](DASHSPEC-ADR-0004-diagram-column-as.md) | Column binding — `column as "Label"` | Accepted |
| [DASHSPEC-ADR-0005](DASHSPEC-ADR-0005-rich-text-creole-subset.md) | Rich text — Creole-subset (не PlantUML engine) | Accepted |
| [DASHSPEC-ADR-0006](DASHSPEC-ADR-0006-sql-datasource-and-sqldialect.md) | `@sqldialect` и семантика SQL-источников | Accepted |
| [DASHSPEC-ADR-0007](DASHSPEC-ADR-0007-presentation-transform-diagramlibrary.md) | `presentation`, `transform` и `@diagramlibrary` | Accepted |
| [DASHSPEC-ADR-0008](DASHSPEC-ADR-0008-viz-render-plugins.md) | Diagram library presets and viz render plugins | Accepted |
| [DASHSPEC-ADR-0009](DASHSPEC-ADR-0009-bind-only-filters.md) | `bind` — единственный список фильтров карточки | Accepted |
| [DASHSPEC-ADR-0010](DASHSPEC-ADR-0010-spec-ergonomics.md) | `on`, `toolbar`, `use card.*`, `bind dashboard` | Accepted |
| [DASHSPEC-ADR-0011](DASHSPEC-ADR-0011-tab-modules.md) | `@tab` modules and `tab … dashspec` | Accepted |
| [DASHSPEC-ADR-0012](DASHSPEC-ADR-0012-host-presentation-layering.md) | Host presentation layering | Accepted |
| [DASHSPEC-ADR-0013](DASHSPEC-ADR-0013-host-solid-ports-viz-registry.md) | Host SOLID ports and viz plugin registry | Accepted |
| [DASHSPEC-ADR-0014](DASHSPEC-ADR-0014-chart-series-colors.md) | Chart series colors in spec | Accepted |
| [DASHSPEC-ADR-0015](DASHSPEC-ADR-0015-dev-spec-resolve-dashboard-palette.md) | Dev spec resolve, dashboard palette | Accepted |
| [DASHSPEC-ADR-0016](DASHSPEC-ADR-0016-bar-reference-markers.md) | Bar reference markers (purchased seats / entitlement) | Accepted |
| [DASHSPEC-ADR-0017](DASHSPEC-ADR-0017-file-includes-and-stdlib.md) | File includes and stdlib (PlantUML-style) | Accepted |
| [DASHSPEC-ADR-0018](DASHSPEC-ADR-0018-sql-datasource-carriers.md) | `datasource sql` — query и file (без legacy) | Accepted |
| [DASHSPEC-ADR-0019](DASHSPEC-ADR-0019-runtime-directive.md) | `@runtime` — manifest вне DSL | Accepted |
| [DASHSPEC-ADR-0020](DASHSPEC-ADR-0020-card-ref-and-layout-board.md) | Card `ref` and tab layout board | Accepted |
| [DASHSPEC-ADR-0021](DASHSPEC-ADR-0021-dashlayout-include.md) | `.dashlayout` and `include layout` | Accepted |
| [DASHSPEC-ADR-0022](DASHSPEC-ADR-0022-toolbar-ref-and-layout-board.md) | Filter `ref` and toolbar layout board | Accepted |
| [DASHSPEC-ADR-0023](DASHSPEC-ADR-0023-dashcatalog.md) | `.dashcatalog` and report catalog | Accepted |
| [DASHSPEC-ADR-0024](DASHSPEC-ADR-0024-document-authoring-layers.md) | Document grammar — blocks, `.dashinclude`, `report` | Accepted |
| [DASHSPEC-ADR-0025](DASHSPEC-ADR-0025-card-interior-layout-board.md) | Card interior layout board | Accepted |
| [DASHSPEC-ADR-0026](DASHSPEC-ADR-0026-layout-module-scope.md) | mandatory `scope` in `.dashlayout` | Accepted |
| [DASHSPEC-ADR-0027](DASHSPEC-ADR-0027-single-declaration-and-layout-ids.md) | Single declaration and layout by canonical id | Proposed |
| [DASHSPEC-ADR-0028](DASHSPEC-ADR-0028-bounded-card-click-interactions.md) | Bounded `on click` interactions | Accepted (v1 implemented; amended by ADR-0031) |
| [DASHSPEC-ADR-0029](DASHSPEC-ADR-0029-inspect-tooltip-presentation-split.md) | Tooltip as entity (content only) | Accepted |
| [DASHSPEC-ADR-0030](DASHSPEC-ADR-0030-report-scale-pages-gates-and-suites.md) | Report scale — `page`, `gate`, `phase`, catalog `group` | Accepted (partial — P0–P2 implemented; P3 pending) |
| [DASHSPEC-ADR-0031](DASHSPEC-ADR-0031-display-vocabulary-no-as.md) | Display vocabulary — remove `as` | Proposed |
| [DASHSPEC-ADR-0032](DASHSPEC-ADR-0032-extension-blocks-and-plugins.md) | Extension blocks and plugins | Accepted |
| [DASHSPEC-ADR-0033](DASHSPEC-ADR-0033-plugin-families-and-microkernel-host.md) | Plugin families and microkernel host | Accepted |
| [DASHSPEC-ADR-0034](DASHSPEC-ADR-0034-phrase-templates-and-scopes.md) | Phrase templates and document scopes | Accepted |
| [DASHSPEC-ADR-0035](DASHSPEC-ADR-0035-chrome-and-filter-widget-families.md) | Card chrome and filter widget families | Accepted |
| [DASHSPEC-ADR-0036](DASHSPEC-ADR-0036-end-blocks-page-toolbar.md) | End blocks, page toolbar, filter derive, presentation scale | Accepted |
| [DASHSPEC-ADR-0037](DASHSPEC-ADR-0037-filter-scopes-and-toolbar-grouping.md) | Фильтры — bind, show, видимость и раскладка | Accepted |
| [DASHSPEC-ADR-0038](DASHSPEC-ADR-0038-structured-card-and-report-composition.md) | Структурированный card и report как composition | Proposed |
| [DASHSPEC-ADR-0039](DASHSPEC-ADR-0039-chart-chrome-merge.md) | Chart chrome merge (`chrome { use … }`) | Accepted |
| [DASHSPEC-ADR-0040](DASHSPEC-ADR-0040-chart-recipes-coords-channels.md) | Chart recipes — coords / channels / marks (narrow) | Accepted |
| [DASHSPEC-ADR-0043](DASHSPEC-ADR-0043-filter-command-palette.md) | Filter command palette (CommandPlane adapter) | Accepted |
| [DASHSPEC-ADR-0044](DASHSPEC-ADR-0044-date-filter-value-constructor.md) | Date filter value constructor (CCL) | Accepted |
| [DASHSPEC-ADR-0045](DASHSPEC-ADR-0045-date-filter-grain-constructors.md) | Date filter grain constructors | Accepted |
| [DASHSPEC-ADR-0046](DASHSPEC-ADR-0046-ccl-locale-typed-value-input.md) | CCL locale typed value input (DashSpec adapter) | Accepted |
| [DASHSPEC-ADR-0047](DASHSPEC-ADR-0047-platform-surfaces-viewer-split.md) | DashSpec Platform vs surfaces (Web Host = viewer) | Accepted |
| [DASHSPEC-ADR-0048](DASHSPEC-ADR-0048-model-migration-map.md) | Карта миграции модели (C -> только F#) | Working document |
| [DASHSPEC-ADR-0048](DASHSPEC-ADR-0048-modeling-execution-split-fsharp.md) | Modeling vs Execution — planet DSL split (F# parse) | Accepted |
| [DASHSPEC-ADR-0050](DASHSPEC-ADR-0050-category-chart-color-column.md) | Category chart color — column binding | Accepted |
| [DASHSPEC-ADR-0051](DASHSPEC-ADR-0051-fullscreen-detail-payload.md) | Fullscreen detail payload (без Other) | Accepted |
| [DASHSPEC-ADR-0051](DASHSPEC-ADR-0051-language-affinity-modeling-execution.md) | Language affinity — Modeling (F#) vs Execution (C#) | Accepted |
| [DASHSPEC-ADR-0052](DASHSPEC-ADR-0052-catalog-emit-drift-gate.md) | Catalog emit drift gate (W0) | Accepted |
| [DASHSPEC-ADR-0053](DASHSPEC-ADR-0053-editorconfig-and-document-formatter.md) | EditorConfig floor + DashSpec document formatter (MLP) | Accepted |
| [DASHSPEC-ADR-0054](DASHSPEC-ADR-0054-dashhost-module.md) | `.dashhost` — planet-content shell Host | Accepted |
| [DASHSPEC-ADR-0055](DASHSPEC-ADR-0055-gantt-timeline-renderer.md) | Gantt timeline renderer (`gantt-timeline`) | Accepted |
| [DASHSPEC-ADR-0056](DASHSPEC-ADR-0056-layout-card-groups.md) | Layout card groups (GroupBox) | Accepted |
| [DASHSPEC-ADR-0057](DASHSPEC-ADR-0057-resolution-registry.md) | Resolution registry — единая точка «кто побеждает» | Accepted |
| [DASHSPEC-ADR-0058](DASHSPEC-ADR-0058-display-bindings.md) | Display bindings (`bind display`) | Accepted |
| [DASHSPEC-ADR-0059](DASHSPEC-ADR-0059-vertical-viz-plugins.md) | Vertical viz render plugins | Accepted |
| [DASHSPEC-ADR-0061](DASHSPEC-ADR-0061-layout-board-weights-and-filter-place.md) | Layout board weights and filter `place` | Accepted |
| [DASHSPEC-ADR-0062](DASHSPEC-ADR-0062-viz-axis-presentation.md) | Viz axis presentation (diagram-agnostic) | Accepted |
| [DASHSPEC-ADR-0063](DASHSPEC-ADR-0063-layout-board-nest.md) | Layout board nest (cell as grid) | Accepted |
| [DASHSPEC-ADR-0064](DASHSPEC-ADR-0064-cell-drill-tabular-payload.md) | Cell drill via table + tabular payload sources | Accepted (pilot; structured carrier — Proposed) |
| [DASHSPEC-ADR-0065](DASHSPEC-ADR-0065-card-interior-multi-slot.md) | Card interior multi-slot (no legacy host stack) | Accepted |
| [DASHSPEC-ADR-0066](DASHSPEC-ADR-0066-card-refresh-scopes.md) | Host refresh scopes (implementation of ADR-0028) | Accepted |
| [DASHSPEC-ADR-0067](DASHSPEC-ADR-0067-card-and-slot-fold-chrome.md) | Card fold chrome (BI viewport) | Accepted (v1: card body fold) |
| [DASHSPEC-ADR-0068](DASHSPEC-ADR-0068-diagram-designer-discoverability.md) | Diagram Designer — discoverability через VIEW + diagram (не question entity) | Proposed |
| [DASHSPEC-ADR-0069](DASHSPEC-ADR-0069-report-time-basis-and-work-calendar.md) | Report time basis (calendar vs working) and work calendar v1 | Accepted |
| [DASHSPEC-ADR-0070](DASHSPEC-ADR-0070-table-column-formats-block.md) | Table column formats — `formats` block | Accepted |
| [DASHSPEC-ADR-0071](DASHSPEC-ADR-0071-block-and-member-grammar.md) | Block and member grammar (parse spine) | Accepted |
| [DASHSPEC-ADR-0072](DASHSPEC-ADR-0072-unified-layout-slot-plane.md) | Unified layout slot plane (host grid = card grid) | Accepted |
| [DASHSPEC-ADR-0073](DASHSPEC-ADR-0073-author-navigation-surface.md) | Author navigation surface — `report` → `section` → `page` → `card` → `view` → `diagram` | Accepted (grammar + composer: planned; Host: align incrementally) |
| [DASHSPEC-ADR-0074](DASHSPEC-ADR-0074-host-shell-composed-view.md) | Host as shell — composed view, no UI defaults | Accepted (composer contract: normative; Host refactor: incremental) |
| [DASHSPEC-ADR-0076](DASHSPEC-ADR-0076-architecture-build-guards.md) | Architecture build guards — analyzers + source rules | Accepted |
| [DASHSPEC-ADR-0077](DASHSPEC-ADR-0077-host-ui-copy-ssot.md) | Host UI copy — SSOT and build-time freeze | Accepted |
| [DASHSPEC-ADR-0078](DASHSPEC-ADR-0078-dashflow-data-plane.md) | Dashflow — data plane (sources, transformers, card inputs) | Accepted (concept + IR; parser / runtime phased) |
| [DASHSPEC-ADR-0079](DASHSPEC-ADR-0079-dashflow-type-system.md) | Dashflow type system — strict static, value-only | Accepted (normative for dashflow; phased implementation) |
| [DASHSPEC-ADR-0080](DASHSPEC-ADR-0080-dataflow-transform-plugins.md) | Dataflow transforms as plugins | Accepted (concept; loader phased) |
| [DASHSPEC-ADR-0081](DASHSPEC-ADR-0081-type-plugins.md) | Semantic types as plugins | Accepted (concept; loader phased) |
| [DASHSPEC-ADR-0082](DASHSPEC-ADR-0082-dashspec-sdk.md) | DashSpec SDK (plugin author surface) | Accepted (packaging phased) |
| [DASHSPEC-ADR-0083](DASHSPEC-ADR-0083-dataflow-engine-cockpit-transport.md) | Dashflow — federation **DataFlow** (separate from Cockpit) | Accepted (architecture; implementation phased) |
| [DASHSPEC-ADR-0085](DASHSPEC-ADR-0085-data-acquisition-architecture-analyzers.md) | Data Acquisition vs Data Flow — boundaries and DSPEC analyzers | Accepted |
| [DASHSPEC-ADR-0086](DASHSPEC-ADR-0086-surfaces-as-plugins-bff.md) | Surfaces as plugins — viewer-agnostic platform + BFF | Accepted |
| [DASHSPEC-ADR-0087](DASHSPEC-ADR-0087-typed-row-batch-analyzers.md) | Typed row batch (`rows R`) — wire model and DSPEC031–034 | Accepted |
| [DASHSPEC-ADR-0088](DASHSPEC-ADR-0088-flow-composition-subprocess.md) | Composable flows (BPMN-style subprocess) | Accepted (concept + IR contract; parser phased) |
| [DASHSPEC-ADR-0089](DASHSPEC-ADR-0089-document-modules-using-import.md) | Document modules — `using` / `import` instead of preprocessor `!include` | Accepted (Phase 1 in code; Phase 2 project membership specified) |
| [DASHSPEC-ADR-0090](DASHSPEC-ADR-0090-card-interior-flow.md) | Card wiring (links only) | Accepted |
| [DASHSPEC-ADR-0090](DASHSPEC-ADR-0090-report-culture-defaults.md) | Report culture as locale SSOT | Accepted |
| [DASHSPEC-ADR-0091](DASHSPEC-ADR-0091-unified-graph-flow-and-routing.md) | Unified Graph — one wire syntax | Accepted |
| [DASHSPEC-ADR-0092](DASHSPEC-ADR-0092-report-scope-routing-and-events.md) | Report-scope routing and events | Accepted |
| [DASHSPEC-ADR-0093](DASHSPEC-ADR-0093-qualified-flow-graph-kinds.md) | Qualified flow graph kinds | Accepted |
| [DASHSPEC-ADR-0094](DASHSPEC-ADR-0094-report-page-data-flow.md) | Report/page data flow | Accepted |
| [DASHSPEC-ADR-0095](DASHSPEC-ADR-0095-dashboard-shell-wiring-pipeline.md) | Dashboard shell wiring pipeline (SSOT) | Accepted |
| [DASHSPEC-ADR-0096](DASHSPEC-ADR-0096-placement-flow.md) | Placement flow (filter surfaces) | Accepted |
| [DASHSPEC-ADR-0097](DASHSPEC-ADR-0097-document-compile-pipeline.md) | Document compile pipeline (phase registry) | Accepted |
| [DASHSPEC-ADR-0098](DASHSPEC-ADR-0098-compiler-import-namespaces.md) | Compiler modules — `namespace` and `import` | Accepted |
| [DASHSPEC-ADR-0099](DASHSPEC-ADR-0099-surface-blazor-contract-testing.md) | Surface.Blazor — full separation and contract testing | Accepted |
| [DASHSPEC-ADR-0099-B3](DASHSPEC-ADR-0099-B3-viewer-migration-checklist.md) | viewer migration checklist (Host -> Surface.Blazor) | Accepted |
| [DASHSPEC-ADR-0100](DASHSPEC-ADR-0100-diagram-kind-catalog.md) | Diagram kind — вертикальная плагинная способность и каталог-композиция (SSOT) | Accepted |
| [DASHSPEC-ADR-0101](DASHSPEC-ADR-0101-single-unit-file-type.md) | Single compilation-unit file type (`.ds`) and `module <kind> <id>` envelope | Accepted |
| [DASHSPEC-ADR-0103](DASHSPEC-ADR-0103-surfaces-read-ir-must-not-parse.md) | Surfaces read the F# IR; they must not parse | Accepted |
| [DASHSPEC-ADR-0104](DASHSPEC-ADR-0104-table-columns-pipe-table.md) | Table columns pipe-table — `id \| format \| label \| sorting` | Accepted |
| [DASHSPEC-ADR-0105](DASHSPEC-ADR-0105-filters-pipe-table.md) | Filters pipe-table — `filters { \| id \| bind \| … \| }` | Accepted |
| [DASHSPEC-ADR-0106](DASHSPEC-ADR-0106-multi-form-constructs.md) | Multi-form constructs — `Construct.declare` | Accepted |
| [DASHSPEC-ADR-0107](DASHSPEC-ADR-0107-sourced-clicks.md) | Sourced clicks — `on <source> click` + the click table | Accepted |
| [DASHSPEC-ADR-0108](DASHSPEC-ADR-0108-eventsource-handler.md) | EventSource + Handler — the interaction subsystem | Accepted (direction) |
| [DASHSPEC-ADR-0110](DASHSPEC-ADR-0110-host-shell-slot-plane.md) | Оболочка хоста как слотовая плоскость — nav-плагин и открытые контент-слоты | Accepted |
| [DASHSPEC-ADR-0111](DASHSPEC-ADR-0111-assembled-slot-plane.md) | Собранная слотовая плоскость — SSOT визуальной композиции | Accepted |
| [DASHSPEC-ADR-0112](DASHSPEC-ADR-0112-render-stack-and-theme-token.md) | Рендер-стек — выбор визуального фреймворка и тема как токен | Accepted |
| [DASHSPEC-ADR-0113](DASHSPEC-ADR-0113-property-based-testing.md) | Property-based testing — парсеры и грамматики как исполняемые законы | Proposed |
| [DASHSPEC-ADR-0114](DASHSPEC-ADR-0114-switch-slot-payloads.md) | Switch slot — multi-payload diagram slot | Accepted |
| [DASHSPEC-ADR-0115](DASHSPEC-ADR-0115-radzen-table-grid-extras.md) | Radzen-рендер — паритет фич с self-made | Accepted |
| [DASHSPEC-ADR-0117](DASHSPEC-ADR-0117-dsc-cli-composition-root.md) | dsc — CLI composition root; компилятор — библиотека за контрактом | Accepted |
| [DASHSPEC-ADR-0118](DASHSPEC-ADR-0118-filter-widget-role-contract.md) | Контракт ролей фильтров — skin уходит стеку, реализации становятся замещаемыми | Accepted |
| [DASHSPEC-ADR-0122](DASHSPEC-ADR-0122-default-flow-wiring.md) | Default flow wiring — компилятор синтезирует линейные дуги карточек | Accepted |
| [DASHSPEC-ADR-0123](DASHSPEC-ADR-0123-runtime-grouping.md) | Группировка и порядок — runtime-трансформеры payload→payload; сводка остаётся database group_by | Proposed |
| [DASHSPEC-ADR-0124](DASHSPEC-ADR-0124-row-types-compiled-by-dsc.md) | Row types компилируются в CLR-типы (dsc build types, Roslyn) — доменный объект доезжает до рендера | Accepted |
| [DASHSPEC-ADR-0125](DASHSPEC-ADR-0125-dashspec-managed-views.md) | DashSpec-managed views — публикация создаёт view в БД из флоу-графа (dsc build views) | Accepted |
| [DASHSPEC-ADR-0126](DASHSPEC-ADR-0126-db-transforms-full-coverage.md) | Composite sources — join/union как конструкторы источников, window как линейный db-шаг | Accepted |
| [DASHSPEC-ADR-0127](DASHSPEC-ADR-0127-transform-port-type-inference.md) | Transform port type inference — компилятор выводит типы портов трансформеров из входных рёбер и алгебры шагов | Accepted |
| [DASHSPEC-ADR-0128](DASHSPEC-ADR-0128-authored-surface-for-inferred-types.md) | Authored surface для выведенных типов — эмит через AST, статус не различается | Accepted |
| [DASHSPEC-ADR-0129](DASHSPEC-ADR-0129-sqlite-landing-zone.md) | SQLite landing zone — мульти-источник через локальный файл-БД | Proposed |
| [DASHSPEC-ADR-0130](DASHSPEC-ADR-0130-unified-graph-pipeline-and-typed-ast.md) | Единый графовый конвейер (parse → graph → IR) и типизированный AST членов | Accepted |
| [DASHSPEC-ADR-0131](DASHSPEC-ADR-0131-pluggable-compiler-microkernel-and-value-types.md) | Плагинное микроядро компилятора, единая контейнерная грамматика (UnitGrammar / ConstructForm), доменные ValueTypes и самодостаточные правила | Accepted |
| [DASHSPEC-ADR-0132](DASHSPEC-ADR-0132-construct-hierarchy-three-tiers.md) | Иерархия конструктов — три уровня (ObjectConstruct → CollectionConstruct → MatrixConstruct) с единственными точками входа | Accepted |
| [DASHSPEC-ADR-0133](DASHSPEC-ADR-0133-dashspec-studio-host-plugin.md) | DashSpec Studio как вертикальный плагин хоста с изолированными авторскими черновиками (Draft Overlay) и Git-публикацией | Accepted |
| [DASHSPEC-ADR-0134](DASHSPEC-ADR-0134-declarative-syntax-grammar-graph.md) | Декларативный граф грамматики синтаксиса (DashSpecGrammarGraph) — единый автомат вложенности контейнеров и цепочек токенов | Accepted |
| [DASHSPEC-ADR-0135](DASHSPEC-ADR-0135-language-ds-compiler-plugin-and-stdlib-presets.md) | Плагин компилятора языка (language_ds / IReportCompiler), стандартные презентационные пресеты в stdlib и отказ от нетипизированных дефолтов | Accepted |
| [DASHSPEC-ADR-0136](DASHSPEC-ADR-0136-precompiled-report-bundles.md) | Предкомпилированные пакеты отчётов (Precompiled Report Bundles) и двухрежимная загрузка в IReportSpecBootstrap | Proposed |
| [DASHSPEC-ADR-0137](DASHSPEC-ADR-0137-embedded-report-host-and-witdb-self-monitoring.md) | Встраиваемая поверхность отчёта (Embedded Report Surface), коннектор WitDB и самодиагностика хоста (Self-Monitoring & Logs) | Proposed |
| [DASHSPEC-ADR-0138](DASHSPEC-ADR-0138-doc-comments-and-self-documenting-language.md) | Документирующие комментарии (/// Markdown Doc Comments), i18n через module texts и генератор самодокументируемой спецификации (dsc doc & /help) | Accepted |
| [DASHSPEC-ADR-0139](DASHSPEC-ADR-0139-inductive-operator-composition.md) | Индуктивная композиция операторов (OperatorAtom и Operator.Composite / Circumfix) в лексере и синтаксическом дереве | Accepted |
| [DASHSPEC-ADR-0141](DASHSPEC-ADR-0141-modular-typed-rows-in-wiring-graph.md) | Модульные сборки TypedRows и хранение соответствия типов строкам и сборкам прямо в WiringGraph | Accepted |
| [DASHSPEC-ADR-0142](DASHSPEC-ADR-0142-plugin-owned-routes.md) | Маршруты плагина — множество маршрутизируемых сборок как единственный источник истины | Accepted |
| [DASHSPEC-ADR-0143](DASHSPEC-ADR-0143-release-boundary.md) | Релизная граница — в релиз попадает только платформа, сборка идёт из git-дерева тега | Accepted |
| [DASHSPEC-ADR-value-resolvers](DASHSPEC-ADR-value-resolvers.md) | Value Resolvers — from_* expressions for external data sources | Proposed |
| [data/transform/fill-dates](data/transform/fill-dates.md) | Transform `fill_dates` — явная достройка пропущенных дат периода | accepted |
| [data/transform/fill-dates-database](data/transform/fill-dates-database.md) | Transform `fill_dates` на стороне БД — отложено | draft |
| [host/control-center/plugin-owned-sections](host/control-center/plugin-owned-sections.md) | Control Center sections as plugin contributions | accepted |
| [host/control-center/witdb-settings](host/control-center/witdb-settings.md) | Host Control Center + WitDB settings SSOT | accepted |
| [host/git-catalog/plugin-owned-module](host/git-catalog/plugin-owned-module.md) | Git catalog lifecycle as a built-in plugin | accepted |
| [host/git-catalog/push-sync](host/git-catalog/push-sync.md) | Git catalog sync on push (webhook), poll as safety net | accepted |
| [host/git-catalog/source](host/git-catalog/source.md) | Git catalog source | accepted |
| [language/block-grammar/diagram-block-from-tree](language/block-grammar/diagram-block-from-tree.md) | Блок диаграммы читается по дереву разбора, а не по токенам | draft |
| [language/diagram/data-families-by-plugins](language/diagram/data-families-by-plugins.md) | Data families are declared by plugins; the card pipeline does not switch on a closed list | proposed |
| [language/document/module-kinds-by-plugins](language/document/module-kinds-by-plugins.md) | Module kinds are declared by plugins; no kind is special-cased by name | accepted |
| [language/document/one-language](language/document/one-language.md) | One language | accepted |
| [plugins/input/input-module](plugins/input/input-module.md) | `module input`: the report pipeline turned toward writing | proposed |
| [presentation/filter/click-set-target-scope](presentation/filter/click-set-target-scope.md) | Click `set` follows the filter's declared scope | accepted |
| [presentation/filter/click-wiring-ssot](presentation/filter/click-wiring-ssot.md) | SSOT проводки фильтров клика | accepted |
| [presentation/filter/filters-as-flow-nodes](presentation/filter/filters-as-flow-nodes.md) | Фильтры — узлы графа потоков (transform с типизированным параметром) | draft |
| [presentation/filter/options-data-domain](presentation/filter/options-data-domain.md) | Опции field-фильтра — из скоупа экземпляра (домен данных владельца) | superseded |
| [presentation/filter/widget-plugins](presentation/filter/widget-plugins.md) | Vertical filter widget plugins | accepted |
| [presentation/layout/slot-position-by-viewer](presentation/layout/slot-position-by-viewer.md) | Зритель выбирает, с какой стороны карточки стоит слот с ролью | draft |
| [presentation/matrix/axis-scroll-sticky](presentation/matrix/axis-scroll-sticky.md) | Matrix heatmap — sticky axis scroll | accepted |
| [presentation/radzen/heatmap-feedback](presentation/radzen/heatmap-feedback.md) | Radzen-тепловая карта — паритет и размеры от контента | accepted |
| [presentation/render-stack/renderer-resolution](presentation/render-stack/renderer-resolution.md) | One family, one renderer; a kind nobody draws does not exist; SelfMade and Chart.js are removed | proposed |
| [presentation/viewer/local-overrides](presentation/viewer/local-overrides.md) | Локальные предпочтения зрителя перекрывают presentation отчёта | draft |

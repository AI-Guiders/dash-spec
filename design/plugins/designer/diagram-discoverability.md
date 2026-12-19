---
type: ADR
schema_version: 2
title: "Diagram Designer — discoverability через VIEW + diagram (не question entity)"
description: >-
  Интерактивное исследование данных (Diagram Designer) редактирует модель запроса, а сохраняет не
  «question», а VIEW + diagram module — те же артефакты, что у написанного вручную отчёта.
status: draft
implementation: >-
  Не внедрено: в дереве нет ни одного из названных типов (`ExploreQuery`, `ViewQueryModel`,
  `ExploreQueryCompiler`, `ExploreDesigner`, `ExplorePreviewService`, `ExplorePublishService`,
  `ISchemaMutator`), маршрута `/designer` и кода Designer; инварианты ничем не проверяются. Из
  названного в решении есть только то, на что оно опирается: `QueryCompiler`
  (`src/DashSpec.Execution.Compilation/QueryCompiler.cs`) и `SqlReadOnlyValidator`
  (`src/DashSpec.Modeling.Parse/DataSource/SqlReadOnlyValidator.fs`). Ближайшая реализованная
  вещь — управляемые view (`data/views/managed-views`): `dsc build views` эмитирует DDL view из
  flow-графа в `sql/views/` и по `--connection` применяет его через `IManagedViewPublisher`; это
  CLI-публикация без UI и без модели запроса, не Designer. Виды диаграмм, которые называет
  решение, зарегистрированы встроенным плагином `diagram_builtin`: `table`, `bar`, `line`,
  `heatmap` (`src/DashSpec.Composition/Plugins/Builtins/DiagramBuiltinPlugin.cs`). Файловые формы
  в тексте (`.dashspec`, `.dashdiagram`, `@sqldialect`) — на момент решения; действующий единый
  тип файла `.ds` (`language/syntax/single-unit-file-type`).
language: ru-RU
tags: [dashspec, adr, designer]

dod:
  domain: plugins
  object: designer
  decision: diagram-discoverability

boundaries:
  why: >-
    Классические BI (Metabase и аналоги) дают discoverability через GUI question builder: результат
    сохраняется как сущность продукта (question / saved query), часто с промежуточным языком и SQL,
    который автор не контролирует один в один. DashSpec зафиксировал другую правду: данные —
    `datasource view` (default) или ограниченный `datasource sql`
    (data/sql-dialect/datasource-and-dialect, language/data-source/sql-datasource-carriers); визуал —
    `diagram` kind + presentation (language/diagram/kinds-registry,
    presentation/card/transform-diagramlibrary); деплой — spec / diagram library в git, не JSON
    внутри BI-сервера. Пробел: нет интерактивного authoring для ad-hoc срезов — автор либо пишет
    SQL / view руками, либо уходит в стороннее BI «посмотреть и забыть». Цель — превзойти BI в
    discoverability, не копируя его модель: exploration и shipped report — одна цепочка артефактов.
  when: >-
    Применяется к ad-hoc исследованию данных: Diagram Designer — режим Host (route `/designer` или
    entry из catalog), не отдельный продукт; сохраняет VIEW (или эквивалент в репо) + diagram module.
    Не покрывает начальные фазы: произвольный SQL join text в Designer (только declared joins),
    pivot / crosstab как отдельный kind, замену ETL / backfill агрегатов, social features (share
    question, pulses), автоматический `CREATE VIEW` на prod без review по умолчанию.
  where:
    include:
      - src/DashSpec.Host/Endpoints/**
      - src/DashSpec.Surface.Blazor/Components/**
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - src/DashSpec.Modeling.Parse/DataSource/SqlReadOnlyValidator.fs
    exclude: []

decision:
  what: >-
    Discoverability = Designer → Query Model → SQL → артефакты. Diagram Designer (Host UI + backend
    API) редактирует не свободный текст SQL, а каноническую модель запроса (From, Join, Grain,
    Measures, Filters, Sort / limit). Компилятор модели — на том же dialect, что `@sqldialect` /
    manifest: Preview — только `SELECT …` (с `LIMIT` / `TOP` для UI), без DDL; Publish —
    `CREATE VIEW … AS <select>` (или `CREATE OR ALTER` под dialect + политику продукта). Designer не
    становится вторым query runtime: после publish карточка использует обычный `datasource view` и
    существующий `QueryCompiler`. Designer работает в режиме целевого diagram kind: подсвечивает
    обязательные привязки, preview рендерит тем же viz-плагином, что prod, при сохранении эмитится
    `.dashdiagram` (или фрагмент для diagram library) с `columns` / bindings, согласованными с
    projection view. Итог сохранения — не opaque question, а VIEW (или эквивалент в репо) + diagram
    module, совместимые с существующим Host: либо commit в репо (preferred), либо явный «DB-only»
    flag с audit (non-default). Для долгоживущих отчётов `datasource sql` не заменяет view: Designer
    — путь создать view, а не закрепить вечный inline SQL.
  trade_off: >-
    Скорость публикации обменена на воспроизводимость: на каждый жест выполняется только debounced
    preview-`SELECT` (не `CREATE VIEW` — latency, блокировки, мусор в каталоге БД), а view попадает
    в БД через review (SQL-файл в репо → миграция); опция «apply via connector» — только dev.

alternatives:
  - id: clone-intermediate-query-language-in-dsl
    option: Клон промежуточного языка запросов (как у question builder) в DSL.
    why: >-
      Дублирует SQL, ломает «SQL без изменений», плохой diff.
  - id: sql-editor-over-inline-sql
    option: Только редактор SQL (Monaco) и `datasource sql`.
    why: >-
      Нет структуры, нет пути в view, слабая discoverability для нетехнарей.
  - id: embed-metabase
    option: Встроить Metabase.
    why: >-
      Другая модель хранения, два SSOT, слабая кастомизация viz-плагинов.
  - id: designer-without-view
    option: Designer без view (вечный explore id).
    why: >-
      Не исполняется вне Host, DBA не видит, не переиспользуется.

invariants:
  - id: explore.designer-edits-model-not-sql
    rule: >-
      Designer редактирует каноническую модель запроса, а не свободный текст SQL; joins — только
      объявленные (declared joins).
    enforcement: manual
  - id: explore.designer-is-not-second-runtime
    rule: >-
      После publish карточка использует обычный `datasource view` и существующий `QueryCompiler`;
      Designer — не второй query runtime.
    enforcement: manual
  - id: explore.published-explore-is-view-and-diagram
    rule: >-
      Итог сохранения — VIEW (или эквивалент в репо) + diagram module; опубликованный explore не
      остаётся только в Designer DB — commit в репо либо явный «DB-only» flag с audit.
    enforcement: manual
  - id: explore.gesture-runs-select-only
    rule: >-
      На каждый жест выполняется только debounced preview-`SELECT`; `CREATE VIEW` — только при
      publish.
    enforcement: manual
  - id: explore.preview-renders-with-prod-viz-plugin
    rule: >-
      Preview рендерит тем же viz-плагином, что prod.
    enforcement: manual
  - id: explore.identifiers-from-allowlist
    rule: >-
      Модель → parameterized SQL; имена идентификаторов — из allowlist semantic catalog; Designer не
      соединяет сырые таблицы вне catalog.
    enforcement: manual
  - id: explore.spec-sql-validator-unchanged
    rule: >-
      `SqlReadOnlyValidator` для spec sql не отменяется; тело view в репо проходит те же политики,
      что ручные migrate.
    enforcement: manual
  - id: explore.prod-ddl-requires-review
    rule: >-
      Автоматический `CREATE VIEW` на prod без review по умолчанию не выполняется: publish — через
      migration pipeline, «apply via connector» — только dev.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/diagram/kinds-registry
    kind: complements
  - target: data/sql-dialect/datasource-and-dialect
    kind: complements
  - target: presentation/card/transform-diagramlibrary
    kind: complements
  - target: language/data-source/sql-datasource-carriers
    kind: complements
  - target: host/catalog/dashcatalog
    kind: complements
  - target: presentation/card-interior/multi-slot
    kind: complements
  - target: data/views/managed-views
    kind: complements
  - target: language/syntax/single-unit-file-type
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/QueryCompiler.cs
        member: QueryCompiler
      role: subject
      invariants: [explore.designer-is-not-second-runtime]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataSource/SqlReadOnlyValidator.fs
        member: SqlReadOnlyValidator
      role: subject
      invariants: [explore.spec-sql-validator-unchanged]
---

## Metabase-модель против DashSpec без Designer

| Metabase-модель | DashSpec без Designer |
|-----------------|----------------------|
| Быстрый первый график | Медленный старт без SQL-навыка |
| Question ≠ воспроизводимый DDL в БД | View в migrate — единственный SSOT |
| Промежуточный язык запросов / сгенерированный SQL | SQL без искажений, dialect-aware compile |
| Плохой diff/review | Git-native spec + SQL |

Нужен UX «перетащил колонку — увидел таблицу/график», при этом **итог сохранения** — не opaque
question, а **VIEW (или эквивалент в репо) + diagram module**, совместимые с существующим Host.

## Модель запроса

Diagram Designer редактирует **каноническую модель запроса** (`ExploreQuery` / `ViewQueryModel` —
имя в коде TBD):

| Слой модели | Примеры |
|-------------|---------|
| **From** | Базовые таблицы / опубликованные views (allowlist из semantic catalog) |
| **Join** | Declared joins (keys), без произвольного SQL join text в v1 |
| **Grain** | Группировка (dimensions), time grain на date-колонках |
| **Measures** | `count`, `count distinct`, `sum`, `avg`, `min`, `max` |
| **Filters** | Предикаты на колонках (в Designer — локальные; на card — `bind` как сегодня) |
| **Sort / limit** | Совместимо с `order_by` / table TOP (data/sql-dialect/datasource-and-dialect) |

Примеры ниже — в синтаксисе на момент решения; действующая форма — см.
`language/syntax/single-unit-file-type`.

**Компилятор модели** (тот же dialect, что `@sqldialect` / manifest):

1. **Preview** — `SELECT …` (с `LIMIT` / `TOP` для UI), без DDL.
2. **Publish** — `CREATE VIEW [schema].[name] AS <select>` (или `CREATE OR ALTER` под dialect +
   политику продукта).

## Связка с diagram kind

Designer работает в режиме **целевого diagram kind** (`table`, `bar`, `line`, `heatmap`, …):

- UI подсвечивает **обязательные привязки** (например heatmap: `x`, `y`, `value`).
- Preview рендерит через **тот же viz plugin**, что prod, на временном `CardRenderResult` / preview
  endpoint.
- При сохранении эмитится **`.dashdiagram`** (или фрагмент для diagram library) с `columns` /
  bindings, согласованными с projection view.

Так discoverability включает **«как это будет выглядеть в продукте»**, а не только grid строк.

## Артефакты сохранения (SSOT)

| Стадия | Артефакты | Где живут |
|--------|-----------|-----------|
| **Draft** | `ExploreQuery` JSON + preview view name в sandbox schema | Host store / product DB registry |
| **Publish to repo** | `sql/views/<name>.sql` (тело view), `diagrams/<name>.dashdiagram`, опционально stub `card` в `.dashspec` | Git (продукт, напр. demo) |
| **Publish to DB only** | `CREATE VIEW` в `rpt` / `product` schema | Migrate или controlled DDL job |

`datasource sql` на card для долгоживущих отчётов **не заменяет** view: escape hatch
(data/sql-dialect/datasource-and-dialect) остаётся для edge cases.

## Preview vs Publish (DDL)

| Действие | Поведение |
|----------|-----------|
| Drag column / change filter | Debounced **preview query** только `SELECT` |
| Save draft | Persist model + optional temp view в **explore schema** |
| Publish | DDL + запись артефактов + регистрация в semantic catalog |

На каждый жест **не** выполнять `CREATE VIEW` — latency, блокировки, мусор в каталоге БД.

## Semantic catalog (read path для Designer)

Designer читает **allowlist** сущностей (tables/views, columns, types, friendly labels) — продуктовый
catalog, не `INFORMATION_SCHEMA` без фильтра.

Минимум v1:

- Список базовых views (`demo.v_*`, `agg_*`) и ключевых fact tables.
- Колонки + роли (`dimension` / `measure` / `time`) — опционально в TOML/YAML рядом с demo schema
  docs.

Связь с roadmap «semantic catalog без имени view в каждой карточке» (demo ADR product boundaries):
Designer **пишет** новые entries при publish (`explore.peak_by_app` → `demo.v_explore_peak_by_app`).

## Безопасность и права

| Риск | Митигация |
|------|-----------|
| Произвольный DDL | Publish только через **DesignPublish** role; explore schema отдельно |
| SQL injection в Designer | Модель → parameterized SQL; имена идентификаторов из allowlist |
| Утечка данных | Row-level через базовые views; Designer не join'ит сырые таблицы вне catalog |
| DDL в prod connection | Рекомендация: **migration pipeline** (emit SQL file → review → `dotnet ef` / flyway / DBA), опция «apply via connector» только dev |

## Host surface (v1 vertical slice)

| Компонент | Ответственность |
|-----------|-----------------|
| `ExploreDesigner` (Razor/JS) | Canvas: fields, filters, kind picker, preview pane |
| `ExploreQueryCompiler` (Core) | Model → `SELECT` / `CREATE VIEW` per `SqlDialect` |
| `ExplorePreviewService` (Host) | Preview rows + skeleton `CardRenderResult` |
| `ExplorePublishService` (Host) | Write files (dev) / PR bundle / DDL job |
| Connectors | **Execute** preview; DDL — отдельный порт `ISchemaMutator` или вне Host |

Designer — **режим Host** (route `/designer` или entry из catalog), не отдельный продукт.

## Phased delivery

| Phase | Scope | Outcome |
|-------|-------|---------|
| **P0** | `ExploreQuery` model + compiler → `SELECT` + `table` preview | API + тесты, без UI |
| **P1** | Minimal UI: pick base view, columns, filter, preview table | Ad-hoc table discoverability |
| **P2** | Publish → `.sql` view + `.dashdiagram` + `datasource view` stub | Git-native explore |
| **P3** | Kinds `bar` / `line`, measure grain | Chart discoverability |
| **P4** | Semantic catalog CRUD on publish, draft lifecycle, GC explore schema | Ops-ready |

## Success criteria

1. Автор без ручного `CREATE VIEW` получает **ту же** карточку, что если бы написал view + diagram
   в репо.
2. Preview SQL **байт-в-байт** (modulo limits) совпадает с телом опубликованного view.
3. Опубликованный explore diff'ится в git (SQL + diagram), проходит review.
4. Metabase остаётся опциональным для «грязного» raw poke; **product discoverability** живёт в
   DashSpec.

## Open questions

1. Имя explore view: `v_explore_{uuid}` vs `{slug}` vs catalog id.
2. Обязательность commit при publish или допустимый «DB-only» режим для личных черновиков.
3. Версионирование view при изменении модели (new view vs `ALTER`).
4. Единая сериализация `ExploreQuery` в sidecar `.explore.json` рядом с diagram или только SQL как
   SSOT.

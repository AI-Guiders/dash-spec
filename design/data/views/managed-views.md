---
type: ADR
schema_version: 2
title: "DashSpec-managed views — публикация создаёт view в БД из флоу-графа (dsc build views)"
description: >-
  Flow с маркером `view` эмитится публикацией в БД как view или параметризованная функция с
  детерминированным именем по содержимому запроса; reader читает готовую view, а логика выборки
  живёт в спеке, а не в рукописных view.
status: accepted
implementation: >-
  Реализовано: эмиттер плоских view и iTVF для filter-параметров (`ManagedViews.emit` — F#-модуль
  src/DashSpec.Modeling.Parse/DataFlow/ManagedViews.fs; DDL диалекта добавляет
  `ManagedViewsEmitter.Emit`, src/DashSpec.Execution.Compilation/Views/ManagedViewsEmitter.cs),
  чтение готовой view карточкой (`DocumentFlowMaterializer.materializeManaged`), `dsc build views`
  с `--prune`, `--connection`, `--dialect`, `--layout`, `--project-uid` (режим печати — запуск без
  `--connection`, флага `--print` нет; DDL пишется в `sql/views/` проекта), таблица ссылок
  `dashspec_view_leases` у издателя SQL Server (`SqlServerViewPublisher.Apply`, `PruneOrphans`).
  Имя view — `dashspec_<flow>_<chain>_<sha12>`; тип `DashflowViewManifest` и файл
  `dashspec.views.json` в коде не найдены. Применение к БД (`--connection`) поддерживает только
  tsql; DDL в эмиттере есть для tsql и postgres. `project_uid` — ключ CLI (умолчание `dsc-cli`), в
  `.dsproj` не хранится. Не найдены: проверка смешения коннекторов в одной цепочке (диалект — один
  параметр команды на весь корпус), единая команда `dsc build` без вида, каскад view-on-view,
  вывод индексов, DDL для SQLite, тесты издателя. Отличие по хешу имени — абзац «Изменено по коду
  (отдельного решения нет)» в разделе «Имя view».
language: ru-RU
tags: [dashspec, adr, views]

dod:
  domain: data
  object: views
  decision: managed-views

boundaries:
  why: >-
    Авторская модель: берём БД, руками пишем в ней view (v_events, v_usage_daily, …), потом
    подключаем DashSpec — `datasource sql` указывает на эти view. Половина отчёта живёт вне спеки:
    логика агрегации и фильтрации продублирована SQL-кодом, который не версионируется вместе с
    каталогом, не проходит линт компилятора и невидим для навигации по графу. При этом этот SQL
    уже можно порождать: флоу-граф умеет путешествовать по базе
    (presentation/filter/filters-as-flow-nodes) — `source db → filter → group_by → order_by →
    projection`, компилятор сворачивает резолвящееся поддерево в один SELECT (пушдаун
    data/transform/group-by-branch и data/transform/runtime-grouping уже так работает);
    публикация уже компилирует артефакты из спеки — `dsc build types` даёт TypedRows.dll рядом с
    каталогом (data/row-types/compiled-by-dsc). Симметрия очевидна: раз типы строк компилируются
    из `.ds`, то и view — могут. Операторская метафора, из которой это выросло: «в SQL есть
    temp-таблицы — можно построить любую группировку программно». Managed views — то же, но
    постоянные и управляемые публикацией, а не сессией.
  when: >-
    Применяется к flow с явным маркером `module flow <name> view`: каждая source-цепочка модуля
    (source → трансформы → терминальный узел) эмитится одним view. Немаркированные flow в БД не
    пишутся; `datasource sql` и ручные view остаются люком для непокрытых примитивов и для сред
    без DDL-прав. Не входит: materialized views и temp-таблицы на рантайме (DDL на хост-пути);
    view для runtime-трансформеров (payload → payload после чтения) — они по определению после
    SQL.
  where:
    include:
      - src/DashSpec.Execution.Compilation/Views/ManagedViewsEmitter.cs
      - src/DashSpec.Modeling.Parse/DataFlow/ManagedViews.fs
      - src/DashSpec.Execution.Compilation/TypedRows/TypedRowsCompiler.cs
      - src/DashSpec.Cli/Program.cs
      - publishing/DashSpec.Publishing.SqlServer/SqlServerViewPublisher.cs
      - tests/DashSpec.Execution.Compilation.Tests/ManagedViewsEmitterTests.cs
    exclude: []

decision:
  what: >-
    Flow с маркером `view` эмитится в БД как view: `CREATE OR ALTER VIEW dashspec_<…> AS <select>`
    в диалекте коннектора источника, где окончание имени — `ManagedViews.sha12`: 12 знаков SHA-256
    текста порождаемого SELECT, нормализованного по пробелам; reader читает готовую view по этому
    детерминированному имени вместо сборки запроса по графу на рантайме (`dsc build views`, позже
    объединённый `dsc build`). Явный оп-ин, а не вывод движка: немаркированные flow в БД не
    пишутся, а `dashspec_`-префикс — только у эмитированного, что и решает границу «нашее /
    чужое». Полная защита от коллизий при параллельной работе: физическое имя view адресуется по
    содержимому (`dashspec_<flow>_<chain>_<sha12>`) — разные запросы дают разные физические имена и не
    могут затереть view друг друга, одинаковые запросы дают безопасный общий артефакт с
    байт-в-байт одним телом. Ссылки учитываются в `dashspec_view_leases (view_name, project_uid,
    updated_at_utc)` по `project_uid` проекта: публикация обновляет только строки своего
    проекта, а `--prune` удаляет физическую view только тогда, когда на неё не осталось ни одной
    активной ссылки. Плоская SQL `VIEW` не принимает рантайм-параметров, поэтому внешний `WHERE`
    карточки накладывается после тела view; если фильтр входит в граф до `summarize` по
    неключевой колонке или до `window` / `top`, плоская `VIEW` семантически неприменима, и
    компилятор либо эмитит inline table-valued function, либо выдаёт ошибку компиляции. DDL
    делает публикация, не хост: хост остаётся read-only-клиентом БД, права на `CREATE VIEW` — у
    учётки публикации, смешение коннекторов внутри одной цепочки — громкая ошибка компиляции
    (одна цепочка = один диалект). Пересборка каталога пересоздаёт managed views тем же билдом;
    drift между view и каталогом исключён конструкцией — view функция ревизии, не состояние.
  trade_off: >-
    Публикации нужны DDL-права — новый класс среды (учётка билда ≠ учётка хоста). Там, где
    DDL-прав нет, управляемые view недоступны: фолбэк — ручные view, это не рантайм-ветка, а
    выбор автора на этапе проектирования. В БД появляется двойная поверхность (наши view + чужие)
    — нужны конвенции имён и политика чистки осиротевших view при переименовании flow; граница
    подвижна: с добавлением узлов трансформаций ручные view сжимаются к нативным фичам диалекта.

alternatives:
  - id: keep-manual-views
    option: Продолжать ручные view.
    why: >-
      Текущее состояние: логика вне спеки, drift руками. Отвергается как цель, остаётся как
      исключение по явной метке.
  - id: materialized-views-or-runtime-temp-tables
    option: Materialized views / temp-таблицы на рантайме.
    why: >-
      DDL на хост-пути нарушает read-only host; политики refresh вне нашего контракта. Отвергнуто.
  - id: inline-sql-without-view
    option: Inline SQL без view (как сегодня читает raw-поток).
    why: >-
      Работает, но план не кэшируется, DBA слеп, автор не может переиспользовать выборку между
      карточками; остаётся механизмом чтения, view — стабильной поверхностью.

invariants:
  - id: managed-views.explicit-opt-in
    rule: >-
      Немаркированные flow в БД не пишутся; эмитируется только flow с маркером `view`, и
      `dashspec_`-префикс — только у эмитированного.
    enforcement: test
  - id: managed-views.content-addressed-name
    rule: >-
      Физическое имя view — функция содержимого SELECT (`<ast_sha12>`): одинаковые имена означают
      байт-в-байт одинаковое тело, а новый билд не перезаписывает старую view.
    enforcement: test
  - id: managed-views.filter-before-aggregation-needs-itvf
    rule: >-
      Плоская `VIEW` неприменима, когда фильтр входит в граф до `summarize` по неключевой колонке
      или до `window` / `top`: эмитится iTVF либо выдаётся ошибка компиляции.
    enforcement: test
  - id: managed-views.prune-only-without-leases
    rule: >-
      `--prune` удаляет физическую view только тогда, когда на неё не осталось ни одной активной
      ссылки (`COUNT(project_uid) == 0`).
    enforcement: manual
  - id: managed-views.ddl-by-publish-not-host
    rule: >-
      DDL делает публикация; хост остаётся read-only-клиентом БД и не трогает схему.
    enforcement: manual
  - id: managed-views.one-chain-one-dialect
    rule: >-
      Смешение коннекторов внутри одной цепочки — громкая ошибка компиляции: одна цепочка — один
      диалект.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/transform/group-by-branch
    kind: complements
  - target: data/transform/runtime-grouping
    kind: complements
  - target: data/row-types/compiled-by-dsc
    kind: extends
  - target: presentation/filter/filters-as-flow-nodes
    kind: complements
  - target: data/sql-dialect/datasource-and-dialect
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/Views/ManagedViewsEmitter.cs
        member: ManagedViewsEmitter.Emit
      role: enforces
      invariants:
        - managed-views.explicit-opt-in
        - managed-views.ddl-by-publish-not-host
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/ManagedViews.fs
        member: ManagedViews.sha12
      role: enforces
      invariants: [managed-views.content-addressed-name]
    - anchor:
        family: code
        file: src/DashSpec.Cli/Program.cs
        member: BuildViews
      role: enforces
      invariants:
        - managed-views.prune-only-without-leases
        - managed-views.ddl-by-publish-not-host
    - anchor:
        family: code
        file: publishing/DashSpec.Publishing.SqlServer/SqlServerViewPublisher.cs
        member: SqlServerViewPublisher.PruneOrphans
      role: enforces
      invariants: [managed-views.prune-only-without-leases]
    - anchor:
        family: code
        file: tests/DashSpec.Execution.Compilation.Tests/ManagedViewsEmitterTests.cs
        member: ManagedViewsEmitterTests
      role: enforces
      invariants:
        - managed-views.explicit-opt-in
        - managed-views.content-addressed-name
        - managed-views.filter-before-aggregation-needs-itvf
---

## Синтаксис

Автор явно маркирует flow; каждая source-цепочка модуля (source → трансформы → терминальный узел)
эмитится одним view:

```text
module flow usage_report view

source sessions_by_hour {
  use provider analytics_db
  from table app.sessions              // базовая таблица, НЕ готовая view
  ports
    output rows: SessionHourRow
}
sessions_by_hour -> filter window -> group_by sessions_per_hour -> .
end module
```

## Имя view

Формула из постановки решения:

`CREATE OR ALTER VIEW dashspec_<ns_slug>_<flow>_<chain>_<ast_sha8> AS <select>`, где `<ns_slug>` —
нормализованный `namespace` модуля flow, а `<ast_sha8>` — первые 8 символов SHA-256 канонического
AST порождаемого запроса.

Content-Addressed Views — физическое имя view = `dashspec_<flow>_<chain>_<ast_sha12>`, где
`<ast_sha12>` — 12 символов SHA-256 от канонического AST `SELECT`-запроса:

1. **Разные запросы = разные физические имена view:** если два пользователя написали разную логику
   в одноимённом `flow sameName view`, у них разные `<ast_sha12>` (`..._4a8f9c120b3e` и
   `..._7d2e1190fa44`). Они физически не могут затереть или испортить view друг друга через
   `CREATE OR ALTER VIEW`.
2. **Одинаковые запросы = безопасный общий артефакт:** если оба написали идентичный запрос,
   `<ast_sha12>` совпадает, и тело `SELECT` байт-в-байт одно и то же.

SQL `VIEW` (в отличие от таблицы) не хранит данных — это **чистая функция от текста `SELECT`**,
поэтому в одной БД физические вьюхи адресуются по содержимому (Content-Addressed): человеческие
имена (`project_id`, `namespace`, `flow`) у двух проектов DashSpec Studio, созданных с дефолтными
именами и подключённых к одной БД, совпадут, а имена view — нет.

**Изменено по коду (отдельного решения нет).** Было: окончание имени — хеш канонического AST порождаемого
запроса (`<ast_sha8>` / `<ast_sha12>`). Стало: `ManagedViews.sha12`
(src/DashSpec.Modeling.Parse/DataFlow/ManagedViews.fs) считает 12 знаков SHA-256 от текста порождаемого
`SELECT`, нормализованного по пробельным символам; канонического AST в формуле нет, `<ns_slug>` в имя не
входит — `dashspec_<flow>_<chain>_<sha12>`.

## Граница плоской `VIEW` и параметризованной `iTVF`

Плоская SQL `VIEW` не принимает рантайм-параметров (`@p0`), поэтому внешний `WHERE` карточки
накладывается *после* тела view (`SELECT * FROM dashspec_... WHERE ...`).

- Если фильтр карточки привязан к колонке, которая **сохранена в выходном типе view** (входит в
  ключ `by` у `summarize`, и в цепи нет `window` / `limit`, зависящих от фильтра), оптимизатор СУБД
  проталкивает внешний `WHERE` сквозь `VIEW` в базовую таблицу (predicate pushdown).
- Если же фильтр входит в граф **до** `summarize` по неключевой колонке (которая схлопывается при
  агрегации) или **до** `window` (`OVER (...)`) / `top`, плоская `VIEW` семантически неприменима:
  внешний `WHERE` либо не найдёт колонку, либо отфильтрует уже посчитанный по всей истории ранг. В
  этом случае компилятор либо эмитит **Inline Table-Valued Function (`iTVF`)**
  (`CREATE OR ALTER FUNCTION dashspec_...(@p0 ...) RETURNS TABLE AS RETURN (SELECT ...)`), которую
  оптимизатор СУБД инлайнит как параметризованную view с сохранением Index Seek, либо выдаёт
  ошибку компиляции при попытке скомпилировать такую цепь в безпараметрическую `VIEW`.

## Учёт ссылок (leases) по `project_uid` для безопасного `--prune`

При создании проекта DashSpec Studio генерирует в `.dsproj` уникальный `project_uid` (UUID, аналог
`ProjectGuid`). В БД ведётся таблица ссылок
`dashspec_view_leases (view_name, project_uid, updated_at_utc, PRIMARY KEY (view_name, project_uid))`:

- публикация проекта обновляет только строки своего `project_uid`;
- `dsc build views --prune` удаляет физическую `VIEW` из БД **только тогда, когда на неё не
  осталось ни одной активной ссылки (`COUNT(project_uid) == 0`)** — поэтому сборка мусора у одного
  пользователя никогда не удалит живые вьюхи другого.

## Mechanics

- Эмиттер живёт в компиляторе рядом с пушдауном: тот же резолвер поддерева, другой sink (DDL
  вместо параметризованного запроса).
- Коннектор-специфика DDL: PostgreSQL `CREATE OR REPLACE VIEW`, MS SQL `CREATE OR ALTER VIEW`,
  SQLite — пересоздание через DROP+CREATE. Уходит в SQL-dialect-слой
  ([data/sql-dialect/datasource-and-dialect](../sql-dialect/datasource-and-dialect.md)).
- Версионирование прод-каталогов: если в проде крутится старая ревизия, а билд уже накатил новые
  view — ломаем работающее. Кандидат-решения: ревизия-суффикс в имени (`..._r12`) + реестр живых
  ревизий, либо схема на ревизию. Решить до реализации (см. «Открытые вопросы»).
- Инспекция: `dsc build views --print` — показать эмитируемый DDL без применения (пайплайн-ревью,
  CI-диф).

## Expressive power и граница ручных view

Словарь db-трансформаций на момент решения линеен и одно-табличен: WHERE, GROUP BY + агрегаты,
ORDER BY, LIMIT, проекция, DISTINCT. Но граф flow — не цепочка: **сложность растёт добавлением
видов узлов, а не ограничена формой графа.** Join / UNION — узлы с несколькими входами (граф
держит fan-in), окна — узел с эмитом `OVER (PARTITION BY …)`, каждый узел оборачивает предыдущий
SELECT'ом (композиция = view-on-view бесплатно).

Следствие для границы: **«двойная поверхность» — не постоянное свойство, а функция от покрытия
примитивов.** Ручные view — не вечный параллельный путь, а костыль для непокрытого на сегодня
(окна, self-join, рекурсивные CTE, date-spine, UNION). Дорожная карта сужения границы = очередь
новых узлов трансформаций; `datasource sql` остаётся люком для нативных фич диалекта.

### Expressive power по диалектам (параметризованный артефакт ≠ везде)

«Параметризованная разворачиваемая view» (граница плоской `VIEW` и `iTVF` выше) переносима не на
все СУБД — эмиссия **функция от диалекта коннектора**:

| Диалект | Параметризованный артефакт | Инлайнится оптимизатором |
|---|---|---|
| SQL Server (tsql) | iTVF (`RETURNS TABLE AS RETURN (…)`) | ✅ |
| PostgreSQL | `LANGUAGE sql` set-returning function (`STABLE`) | ✅ (не `PL/pgSQL` — он чёрный ящик) |
| Oracle 23c+ | `SQL_MACRO (TABLE)` | ✅ |
| Oracle <23c | pipelined function | ❌ (MSTVF-класс) |
| DB2 LUW | inline SQL table function | ✅ |
| MySQL / MariaDB | **нет табличных функций на SQL** | — (только плоские views + внешний `WHERE`) |
| SQLite | C-API table-valued functions | n/a (не декларируется на SQL) |

Следствие: для диалектов без инлайнимого артефакта (MySQL-класс) цепочки «фильтр до
свёртки / окна» **не эмитят БД-артефакт** — reader читает их генерацией запроса по графу (нынешний
механизм), `dsc build views` пропускает только плоско-выразимые цепи. Это не падение фичи, а
честное per-dialect сужение той же границы.

## Открытые вопросы

1. ~~**Версионирование прод-ревизий**~~ — **закрыто content-addressing**: физическое имя — функция
   ревизии (`ast_sha12`), а не запись о ней. Новый билд никогда не перезаписывает старую view
   (другой SELECT → другое имя; append-only пространство имён), старая ревизия каталога продолжает
   вычислять своё имя и читать свою физически живую view — ревизии сосуществуют в одной БД без
   реестра. Одинаковое имя = байт-в-байт одинаковое тело, drift невозможен по построению.
   Суффиксы `_rN` / реестры живых ревизий нужны были бы только для человеческих имён — отпадают.
   Остаток — не версионирование, а гигиена: сборка мусора осиротевших view (`--prune` по leases +
   политика запуска / TTL, см. вопрос 5).
2. ~~Граница ручных view~~ — **закрыто операторским синтаксисом**: явный маркер
   `module flow <name> view`; всё без маркера и без `dashspec_` — чужое, не трогаем.
3. **Собираем ли view для runtime-трансформеров** (группировка payload → payload после чтения) —
   нет, они по определению после SQL; но их database-пушдаун (`order_by`, ранние `group_by`) —
   входит в эмит.
4. **Каскад**: view на view (flow читает managed view другого flow)? Порядок создания, циклы.
5. **Мониторинг осиротевших**: `dsc build views --prune` — дропать `dashspec_`-view, на которые не
   осталось активных leases (запись leases уже реализована; осталось: сама команда prune + политика
   запуска / TTL)?

## Future extensions (аннотация, не решение)

- **Вывод индексов.** Эмиттер знает профиль доступа каждого SELECT (он его сам построил): колонки
  WHERE → composite-кандидаты, GROUP BY / ORDER BY → сортирующие, плюс покрывающие (`INCLUDE` /
  covering). Кардинальность — из EXPLAIN / статистик на шаге публикации. Режим — **recommend, не
  auto-create**: `dsc build indexes --print` эмитит DDL-кандидатов с обоснованием (запрос →
  колонка → индекс); решение за человеком — индекс не производный артефакт, а физический дизайн с
  write-amplification. Обязательно: дедуп по префиксному совпадению (один `(a,b)` вместо `(a)`,
  `(a,b)`, `(a,b,c)`), диалектные фичи (INCLUDE, partial / filtered).

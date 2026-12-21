---
type: ADR
schema_version: 2
title: "Фильтры — узлы графа потоков (transform с типизированным параметром)"
description: >-
  Фильтр — типизированный transform-узел графа потоков с param-портом: оси bind, скоуп, опции и
  layout выражаются топологией и типами, а авторский синтаксис остаётся сахаром поверх IR.
status: draft
implementation: >-
  В работе. Внедрено: синтез param-узлов из сахара (`FilterNodeSynthesis.synthesize`, план —
  `FilterFlowSynthesis.synthesize`: дата — `daterange`, top — `int`, card-scope — свой экземпляр);
  каскадные домены — колонка `depends` таблицы `filters` (`FilterTableParser` в `DocumentProjector`),
  громкая проверка цели в `FilterFlowSynthesis`, предикат в `QueryCompiler.BuildDistinctFieldSql` и
  `ReportFieldOptionsLoader.LoadAsync` (в `samples` колонка не используется); hoisting по
  локальности (`FilterFlowHoisting.hoist`); `tail_reduce` из `transform series max = N`
  (`FilterFlowSynthesis.synthesizeReduce`, `ReduceBatchTransform`); состояние `when <filter>.no_data`
  (`CardVisibilityParser`); инертный выбор (`FilterState.ApplyDomain`). Не внедрено: блок
  `transforms on <узел>` (трансформации автора записываются как `transform use <id> { … }` внутри
  `data flow`) и явная узловая форма фильтра. Список `card filters a, b` на карточке удалён из
  синтаксиса: фильтр на карточку проводится блоком потока (`presentation/placement/flow`) и попадает
  в `LocalFilters`, откуда `FilterFlowSynthesis` берёт card-scope. План `FilterFlowPlan` строится при
  компиляции документа (`DocumentCompilePipeline`), но исполнение его не читает: условия привязанных
  фильтров по-прежнему собирает `QueryCompiler.AppendBoundFilters`, а `FilterFlowHoisting.hoist`
  вызывается только из тестов.
language: ru-RU
tags: [dashspec, adr, filter, dashflow]

dod:
  domain: presentation
  object: filter
  decision: filters-as-flow-nodes

boundaries:
  why: >-
    Механика фильтров — старейший слой DSL: она предшествует графу потоков, трансформациям,
    типизации и источникам. Пока вокруг неё вырос dashflow, фильтры остались до-графовой
    конструкцией с четырьмя осями (bind, show, видимость, layout). Цена конкретна (внутренний
    отчёт, 2026-11-06): выбор продукта из фильтра схлопывает матрицу, потому что опции грузятся
    без скоупа (`SELECT DISTINCT` по словарю таблицы на бутстрапе), а данные карточки — с её
    локальным периодом; список обещает около 40 продуктов, матрица в выбранном дне показывает 25.
    Скоуп-модель закрывает симптом, но оставляет правильную семантику внутри до-графовой
    механики, которую пришлось бы потом переделывать. У модели есть носитель, делающий все её
    случаи частными, — граф потоков.
  when: >-
    Применяется к фильтрам в том виде, в каком их пишет автор: таблица `filters`, `bind`,
    размещение на карточке блоком потока (`placement flow`), `series max`. Авторский синтаксис не
    меняется; явная узловая форма — только
    escape hatch для топологий, которые сахар не выражает, и легаси не депрекируется. Словарь
    локальностей исполнения расширяется только через ADR. Режимы «держать прошлый список» и
    «весь словарь» для пустого домена сознательно не вводятся.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Filter/FilterTypes.fs
      - src/DashSpec.Modeling.Parse/DataFlow/FilterNodeSynthesis.fs
      - src/DashSpec.Modeling.Parse/DataFlow/FilterFlowHoisting.fs
      - src/DashSpec.Modeling.Parse/Document/FilterFlowSynthesis.fs
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - src/DashSpec.Execution.Compilation/Bootstrap/ReportFieldOptionsLoader.cs
      - src/DashSpec.Execution.Runtime/FilterState.cs
      - src/DashSpec.Execution.Runtime/ReduceBatchTransform.cs
      - tests/DashSpec.Modeling.Parse.Tests/FilterFlowSynthesisTests.fs
      - tests/DashSpec.Modeling.Parse.Tests/FilterFlowHoistingTests.fs
      - tests/DashSpec.Modeling.Parse.Tests/FilterTableDependsTests.fs
      - tests/DashSpec.Modeling.Parse.Tests/TailReduceAndNoDataTests.fs
      - tests/DashSpec.Execution.Compilation.Tests/ReportFieldOptionsLoaderDependsTests.cs
      - tests/DashSpec.Core.Tests/DistinctFieldOptionsDependsTests.cs
      - tests/DashSpec.Core.Tests/FilterStateInertSelectionTests.cs
    exclude: []

decision:
  what: >-
    Фильтр — типизированный transform-узел графа с param-портом; всё, что выражено осями bind,
    show, видимость и layout, выражается топологией и типами. bind → входное ребро: колонка
    берётся из типа потока, а не по имени, несовместимость — compile-диагностик со спаном. Скоуп →
    размещение узла: report-flow — report-scope (одно состояние, все потребители вниз по
    рёбрам), card-flow — card-scope (свой экземпляр и вход); иерархия фиксированная
    (report → card), теневого поиска нет. Опции → distinct по входному потоку узла, лениво при
    первом открытии виджета; словарная деградация (фильтр напрямую от источника) — линт.
    Видимость и layout → презентация параметра (виджет тулбара или карточки), тот же паттерн,
    что диаграмма + presentation. Четыре оси схлопываются в две: узел в графе и презентация
    параметра. Авторский синтаксис — сахар поверх IR: транспилятор на чтении синтезирует узлы и
    рёбра (`bind` → ребро, `filter -> card.<id>` блока `placement flow` → размещение в card-flow,
    `series max` → узел `tail_reduce`). Единственное расширение таблицы — колонка `depends`:
    `depends = X` (id соседа или `report.<id>`) означает, что домен фильтра ограничен текущим
    значением X; предикат
    выводится из типов, в IR это scalar-ребро зависимости между param-узлами. Период
    подчиняется тем же правилам топологии: без своего `bind date` карточка питается от
    репортового потока, со своим — независима, со своим и `depends = report.<id>` — ограничена
    рамками репортового. Каждая трансформация объявляет локальность исполнения как контракт
    определения: `database` (свёртывается в запрос источника) или `runtime` (после загрузки).
    Компилятор поднимает `database`-узлы пути к его началу; подъём легален, когда типизация
    портов доказывает коммутативность, иначе — loud error, не тихий split. Дата — param-узел
    типа `daterange`, а не особый вид фильтра; «Другие» и `series max` — агрегирующий узел
    `tail_reduce`; пустой домен — состояние `.no_data` семейства `when`; инертный выбор —
    значение вне текущего домена хранится, но не применяется, с тултипом причины. Миграция —
    транспиляция legacy в IR на чтении, без окна двойной поддержки: один парсер, вторая механика
    в рантайме не заводится, диагностики маппятся на строки исходной спеки.
  trade_off: >-
    Большой рефактор: парсер, IR, сессия значений, тулбары, Designer; модель за сахаром глубже
    (locality, hoisting, проекция). Цена перекладывается на качество диагностик: каждое
    нарушение объясняется одной фразой на предметном языке. Компенсируется отсутствием
    промежуточной заплатки.

alternatives:
  - id: scope-model-over-current-mechanics
    option: >-
      Скоуп-модель поверх текущей механики: ось «видимость» становится осью «скоуп», резолюция
      домена опций в загрузчике (presentation/filter/options-data-domain).
    why: >-
      Закрывает кейс схлопывания, не трогая парсер, — симптоматическое лечение внутри до-графовой
      архитектуры, которую пришлось бы переделывать. Заменено этим решением.
  - id: distinct-scope-in-filter-declaration
    option: "`distinct_scope` в декларации фильтра (первый draft скоуп-модели)."
    why: >-
      Ещё одна декларация в осях, дублирующая то, что граф знает сам.
  - id: node-form-as-target-author-syntax
    option: Узловая форма как целевой авторский синтаксис.
    why: >-
      Явные рёбра для фильтров читаются хуже цепочек и дублируют то, что сахар уже выражает; граф
      остаётся IR, язык автора не растёт.
  - id: keep-and-disable-missing-options
    option: Оставить как есть и дизейблить отсутствующие опции.
    why: >-
      Полумера — пользователь видит мусор.

invariants:
  - id: filter-node.bind-is-input-edge
    rule: >-
      bind фильтра — входное ребро: колонка берётся из типа потока, а не по имени.
    enforcement: test
  - id: filter-node.author-syntax-unchanged
    rule: >-
      Таблица `filters`, `bind`, размещение фильтра блоком потока (`placement flow`,
      `presentation/placement/flow`) и `series max` остаются авторской поверхностью; узлы и рёбра
      синтезируются на чтении.
    enforcement: test
  - id: filter-node.options-from-input-flow
    rule: >-
      Домен опций фильтра — distinct по входному потоку его узла; для card-scope это поток
      карточки с её периодом.
    enforcement: test
  - id: filter-node.depends-scalar-edge
    rule: >-
      `depends` ограничивает домен фильтра текущим значением указанного фильтра; неизвестная или
      не-field цель `depends` — громкая ошибка.
    enforcement: test
  - id: filter-node.hoist-or-loud-error
    rule: >-
      `database`-узлы поднимаются к началу пути стабильным порядком; заблокированный подъём —
      громкий `DashSpecParseException`, а не тихий split на два запроса.
    enforcement: test
  - id: filter-node.locality-dictionary-by-adr
    rule: >-
      Словарь локальностей исполнения расширяется только через ADR; неизвестный плагин — громкая
      ошибка при hoisting.
    enforcement: manual
  - id: filter-node.tail-reduce-from-series-max
    rule: >-
      `series max = N` синтезирует агрегирующий узел `tail_reduce`.
    enforcement: test
  - id: filter-node.no-data-when
    rule: >-
      Пустой домен — состояние `.no_data` семейства `when`; `when` с другим точечным состоянием —
      громкая ошибка.
    enforcement: test
  - id: filter-node.inert-selection
    rule: >-
      Значение вне текущего домена хранится, но не применяется и не попадает в compiled-запрос;
      один клик его снимает, возврат домена делает значение снова активным.
    enforcement: test
  - id: filter-node.no-dual-support
    rule: >-
      Legacy транслируется в IR на чтении; второго парсера и второй механики в рантайме нет.
    enforcement: manual

supersedes:
  - presentation/filter/options-data-domain
superseded_by: []
depends_on: []
related:
  - target: presentation/filter/options-data-domain
    kind: alternative-to
  - target: presentation/card/transform-diagramlibrary
    kind: complements
  - target: language/report/scale-pages-gates-and-suites
    kind: extends
  - target: presentation/filter/scopes-and-toolbar-grouping
    kind: extends
  - target: presentation/placement/flow
    kind: complements
  - target: presentation/viz-axis/axis-presentation
    kind: extends
  - target: data/dataflow/data-plane
    kind: extends
  - target: data/types/dashflow-type-system
    kind: extends
  - target: data/transform/plugins
    kind: extends
  - target: data/dataflow/flow-composition-subprocess
    kind: complements
  - target: data/dataflow/unified-graph-flow-and-routing
    kind: complements
  - target: data/dataflow/report-page-data-flow
    kind: complements
  - target: host/surface-blazor/separation-and-contract-testing
    kind: complements
  - target: data/transform/fill-dates
    kind: complements
  - target: plugins/input/input-module
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/FilterNodeSynthesis.fs
        member: FilterNodeSynthesis.synthesize
      role: enforces
      invariants:
        - filter-node.bind-is-input-edge
        - filter-node.author-syntax-unchanged
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/FilterFlowSynthesis.fs
        member: FilterFlowSynthesis
      role: enforces
      invariants:
        - filter-node.bind-is-input-edge
        - filter-node.author-syntax-unchanged
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Filter/FilterTypes.fs
        member: FilterDefinition.DependsOn
      role: enforces
      invariants: [filter-node.depends-scalar-edge]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/FilterFlowHoisting.fs
        member: FilterFlowHoisting.hoist
      role: enforces
      invariants: [filter-node.hoist-or-loud-error]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/FilterFlowHoisting.fs
        member: FilterFlowHoisting.RuntimePluginRegistry.isRuntime
      role: enforces
      invariants: [filter-node.locality-dictionary-by-adr]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/QueryCompiler.cs
        member: QueryCompiler.BuildDistinctFieldSql
      role: enforces
      invariants:
        - filter-node.options-from-input-flow
        - filter-node.depends-scalar-edge
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/Bootstrap/ReportFieldOptionsLoader.cs
        member: ReportFieldOptionsLoader.LoadAsync
      role: enforces
      invariants: [filter-node.depends-scalar-edge]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/FilterState.cs
        member: FilterState.ApplyDomain
      role: enforces
      invariants: [filter-node.inert-selection]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ReduceBatchTransform.cs
        member: ReduceBatchTransform
      role: enforces
      invariants: [filter-node.tail-reduce-from-series-max]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/FilterFlowSynthesisTests.fs
        member: FilterFlowSynthesisTests
      role: enforces
      invariants:
        - filter-node.bind-is-input-edge
        - filter-node.author-syntax-unchanged
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/FilterFlowHoistingTests.fs
        member: FilterFlowHoistingTests
      role: enforces
      invariants: [filter-node.hoist-or-loud-error]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/FilterTableDependsTests.fs
        member: FilterTableDependsTests
      role: enforces
      invariants:
        - filter-node.depends-scalar-edge
        - filter-node.author-syntax-unchanged
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/TailReduceAndNoDataTests.fs
        member: tail reduce node synthesizes from series max sugar with tail label
      role: enforces
      invariants: [filter-node.tail-reduce-from-series-max]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/TailReduceAndNoDataTests.fs
        member: when no_data parses into the when family with message
      role: enforces
      invariants: [filter-node.no-data-when]
    - anchor:
        family: code
        file: tests/DashSpec.Execution.Compilation.Tests/ReportFieldOptionsLoaderDependsTests.cs
        member: ReportFieldOptionsLoaderDependsTests
      role: enforces
      invariants: [filter-node.depends-scalar-edge]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DistinctFieldOptionsDependsTests.cs
        member: DistinctFieldOptionsDependsTests.card_field_domain_query_scopes_by_card_period_and_excludes_self_selection
      role: enforces
      invariants: [filter-node.options-from-input-flow]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FilterStateInertSelectionTests.cs
        member: FilterStateInertSelectionTests
      role: enforces
      invariants: [filter-node.inert-selection]
---

## Авторский синтаксис — сахар поверх IR

Единственное расширение таблицы — колонка **`depends`** (каскадные домены):

```text
filters
  | id       | bind  | column              | label     | widget   | ref      | range | depends        |
  | platform | field | v_activity.platform | Платформа | combobox | platform | -     | -              |
  | product  | field | v_activity.product  | Продукт   | combobox | product  | -     | platform       |
end filters
```

`depends = X` (id соседа или `report.<id>`) означает: домен этого фильтра ограничен текущим
значением X. Предикат выводится из типов (field — равенство в distinct-запросе опций, date —
рамки диапазона). Механизм общий: «период карточки в рамках репортового» и «продукты выбранной
платформы» — одна конструкция.

Переопределение периода — замена точки подключения потока, не пересечение диапазонов.

### Трансформации автора: `transforms on <узел>`

Не внедрено: блока `transforms on` в коде нет. Сейчас: трансформации автора записываются как
`transform use <id> { … }` внутри `data flow` (`samples/demo/flows/demo-report.ds`).

```text
transforms on events_tz
  time_tz { tz = session }
  rename { from = "app", to = "product" }
end transforms
```

Блок — цепочка трансформ на дефолтном выходе узла, порядок сверху вниз; явное ребро от того же
узла цепляется к выходу блока; несколько блоков на один узел — линт «объедини». Точка
подключения при ветвлении уточняется портом в заголовке (`transforms on events_tz [by_product]`)
— тот же механизм, что уточнение рёбер потока; в линейной цепочке уточнение не нужно. Параметры
трансформа — в его блоке; порта сахару не нужны.

Designer и превью показывают execution-группировку (database-блок / pipeline-блок).

## Текст спеки — проекция графа документа

SSOT документа — собственный граф DashSpec: `ParseTree` (Modeling.Parse/Syntax) несёт полный
текст, AST со спанами и токены; пустые строки и комментарии — first-class узлы (lossless по
построению). Parse (текст → граф) и print (граф → текст) — два направления одной проекции;
разъехаться они не могут. Print — спан-хирургия: правка узла = вырезать спан и вклеить новый
текст, остальное — байт-в-байт; требования каноничности print нет. Designer мутирует ту же IR и
сохраняет через print; синтезированные узлы показывает свёрнутыми группами. Code Center
(`DocumentGraphBridge`) — адаптер-потребитель графа документа. Потоковый IR (`DashflowTypes` и
семья) — внутреннее представление без текста и спанов; проекция на него не опирается.

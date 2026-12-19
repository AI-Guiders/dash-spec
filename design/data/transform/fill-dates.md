---
type: ADR
schema_version: 2
title: "Transform `fill_dates` — явная достройка пропущенных дат периода"
description: >-
  Пропуски по датам в данных восполняет runtime-transform потока `fill_dates`, который автор
  пишет в `.ds`; период берётся из фильтра, шаг — из `grain`, значение пропуска — из `fill`.
status: accepted
implementation: >-
  Реализован как runtime-transform. Объявление —
  src/DashSpec.Modeling.Parse/stdlib/transforms/runtime/fill_dates.ds (locality = runtime,
  type_effect = identity, requires_block = true). Исполнение — FillDatesBatchTransform.Apply
  (src/DashSpec.Execution.Runtime/FillDatesBatchTransform.cs), шаг диспетчеризует
  DataFlowBatchExecutor.Apply по id fill_dates; период читается из состояния фильтров карточки
  (CardQueryFilterState.Compose), которое DataFlowCardDataPipeline.ApplyTransforms получает
  необязательным аргументом; в обратном проходе DataFlowExecutionPath.Invert шаг — тождество.
  Тесты — tests/DashSpec.Core.Tests/FillDatesBatchTransformTests.cs (15 тестов).
language: ru-RU
tags: [dashspec, adr, dashflow, transform]

dod:
  domain: data
  object: transform
  decision: fill-dates

boundaries:
  why: >-
    View и таблицы фактов отдают строки только за дни, где что-то было. Heatmap и другие
    диаграммы строят ось из строк, поэтому день без данных пропадает с оси (на проде
    «Пик одновременности» терял колонку 13.12 при фильтре по продукту). Решение «что
    показать, когда данных нет» принадлежит автору отчёта, который знает только язык, а
    не рантайму: существующее заполнение часов (`TimeSeriesGrid`, `BuildHourGrid`) скрыто
    в коде, и повторять этот путь для дат нельзя.
  when: >-
    Применяется, когда автор добавил шаг `fill_dates` в transformers потока карточки.
    Потоки без шага не меняются. Шаг ставится после `to_zone`, чтобы календарные дни
    считались в зоне отчёта.
  where:
    include:
      - src/DashSpec.Modeling.Parse/stdlib/transforms/runtime/fill_dates.ds
      - src/DashSpec.Execution.Runtime/FillDatesBatchTransform.cs
      - src/DashSpec.Execution.Runtime/DataFlowBatchExecutor.cs
      - src/DashSpec.Execution.Runtime/DataFlowCardDataPipeline.cs
      - src/DashSpec.Execution.Runtime/DataFlowExecutionPath.cs
      - src/DashSpec.Execution.Runtime/CardQueryFilterState.cs
      - src/DashSpec.Surface.Blazor/Services/Rendering/CardRenderService.cs
      - tests/DashSpec.Core.Tests/FillDatesBatchTransformTests.cs
    exclude:
      - src/DashSpec.Execution.Runtime/MatrixPayloadBuilder.cs

decision:
  what: >-
    В stdlib объявляется transform `fill_dates` с `locality = runtime` и
    `type_effect = identity`. Параметры (в порядке объявления в stdlib): `column` — колонка с
    датой; `period` — имя фильтра периода; `by` — колонка серии (необязательна); `grain` —
    `day` (по умолчанию), `month`, `year` или имя фильтра с этим значением; `fill` — `null`
    (по умолчанию) или `0`. Для каждого шага сетки периода и каждого значения `by`, найденного в данных,
    transform добавляет строку, если такой пары нет; колонка `column` получает дату шага,
    колонка `by` — значение серии, числовые колонки — `fill`, остальные — null. Период
    читается из `FilterState`, собранного для карточки (`CardQueryFilterState.Compose`),
    так что локальный период карточки сильнее периода отчёта. Контекст фильтров
    передаётся в `DataFlowCardDataPipeline.ApplyTransforms` необязательным аргументом;
    остальные шаги его не используют. В обратном проходе потока (`Invert`) `fill_dates` —
    тождество: он добавляет строки и не сдвигает координаты, клик по ячейке heatmap
    продолжает работать. `MatrixPayloadBuilder` не меняется: он уже пропускает ячейки с
    null.
  trade_off: >-
    Достройка в рантайме читает все строки батча и умножает их на число дат; для больших
    выборок дешевле было бы строить ряд дат в БД (см. `data/transform/fill-dates-database`,
    deferred). Transform получает контекст фильтров, которого у других шагов нет; это
    единственное отступление от чистого `Apply(batch, parameters)`. Значение `fill = 0`
    стирает различие «ноль» / «нет данных», поэтому по умолчанию стоит `null`, а `0`
    автор выбирает явно.

alternatives:
  - id: calendar-in-view
    option: Добавить календарь в SQL view (`LEFT JOIN` на ряд дат).
    why: >-
      Календаря в схеме нет; период известен отчёту, а не view; решение «что показать при
      пустоте» уходит в SQL вне `.ds`; выдача раздувается на продукт × день.
  - id: chart-property
    option: Свойство диаграммы вида `x_range = <фильтр>`.
    why: >-
      Решает только heatmap, дублирует связь фильтра с карточкой в `data flow` и
      добавляет второе место, где задаётся ось. Transform в потоке виден рядом с
      `to_zone` и работает для любого вида диаграммы.
  - id: implicit-axis-from-flow-edge
    option: Брать период из ребра `usage_date -> heatmap` без новых слов в языке.
    why: >-
      Поведение возникает из проводки, и существующие отчёты изменят вид без правки
      спека; автор не видит, что и где достраивается.
  - id: database-locality-first
    option: Сразу делать `fill_dates` как `database`-узел с date-spine в SQL.
    why: >-
      Требует CTE-хука и ряда дат в каждом диалектном бэкенде (`tsql`, `postgres`,
      `sqlite`), а узел до `to_zone` считает дни в UTC. Отложено отдельным решением.

invariants:
  - id: fill-dates.explicit-in-spec
    rule: >-
      Поток без шага `fill_dates` не получает достроенных строк; никакой вид диаграммы не
      достраивает даты сам.
    enforcement: test
  - id: fill-dates.grid-from-period
    rule: >-
      Сетка дат начинается в начале и заканчивается в конце периода из фильтра
      `period` включительно, с шагом `grain`; в сетку не попадают даты вне периода, а
      строки данных вне периода не удаляются этим шагом.
    enforcement: test
  - id: fill-dates.series-from-data
    rule: >-
      При заданном `by` достраивается произведение «дата сетки × значение `by` из
      данных»; серии, которых в данных нет, не появляются.
    enforcement: test
  - id: fill-dates.existing-rows-untouched
    rule: >-
      Существующие строки проходят шаг без изменений; добавляются только отсутствующие
      пары (дата, серия).
    enforcement: test
  - id: fill-dates.fill-null-keeps-cell-empty
    rule: >-
      При `fill = null` достроенная ячейка heatmap остаётся пустой, а не равной нулю.
    enforcement: test
  - id: fill-dates.invert-is-identity
    rule: >-
      `DataFlowExecutionPath.Invert()` проходит шаг `fill_dates` без исключения и без
      изменения координат.
    enforcement: test
  - id: fill-dates.card-local-period
    rule: >-
      Период, который читает шаг, берётся из состояния фильтров карточки с учётом
      локального периода карточки.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/transform/fill-dates-database
    kind: alternative-to
  - target: data/dataflow/data-plane
    kind: extends
  - target: presentation/filter/filters-as-flow-nodes
    kind: complements
  - target: data/views/managed-views
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/stdlib/transforms/runtime/fill_dates.ds
        member: fill_dates
      role: subject
      invariants: [fill-dates.explicit-in-spec]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/FillDatesBatchTransform.cs
        member: FillDatesBatchTransform.Apply
      role: enforces
      invariants:
        - fill-dates.grid-from-period
        - fill-dates.series-from-data
        - fill-dates.existing-rows-untouched
        - fill-dates.fill-null-keeps-cell-empty
        - fill-dates.card-local-period
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FillDatesBatchTransformTests.cs
        member: Flow_without_the_step_adds_no_rows
      role: enforces
      invariants: [fill-dates.explicit-in-spec]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FillDatesBatchTransformTests.cs
        member: Missing_days_inside_the_period_are_added
      role: enforces
      invariants: [fill-dates.grid-from-period]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FillDatesBatchTransformTests.cs
        member: Month_grain_steps_by_month_from_the_period_anchor
      role: enforces
      invariants: [fill-dates.grid-from-period]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FillDatesBatchTransformTests.cs
        member: Rows_outside_the_period_are_kept_and_not_extended
      role: enforces
      invariants: [fill-dates.grid-from-period]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FillDatesBatchTransformTests.cs
        member: Series_from_the_data_get_a_row_for_every_date_of_the_period
      role: enforces
      invariants: [fill-dates.series-from-data]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FillDatesBatchTransformTests.cs
        member: Series_absent_from_the_data_do_not_appear
      role: enforces
      invariants: [fill-dates.series-from-data]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FillDatesBatchTransformTests.cs
        member: Existing_rows_pass_through_unchanged
      role: enforces
      invariants: [fill-dates.existing-rows-untouched]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FillDatesBatchTransformTests.cs
        member: Default_fill_is_null_so_the_cell_stays_empty
      role: enforces
      invariants: [fill-dates.fill-null-keeps-cell-empty]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FillDatesBatchTransformTests.cs
        member: Inverting_a_path_with_the_step_is_the_identity_for_the_step
      role: enforces
      invariants: [fill-dates.invert-is-identity]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FillDatesBatchTransformTests.cs
        member: Executor_runs_the_step_with_the_filter_context
      role: enforces
      invariants: [fill-dates.card-local-period]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DataFlowBatchExecutor.cs
        member: DataFlowBatchExecutor
      role: subject
      invariants: [fill-dates.explicit-in-spec]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/DataFlowExecutionPath.cs
        member: DataFlowExecutionPath
      role: subject
      invariants: [fill-dates.invert-is-identity]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardQueryFilterState.cs
        member: CardQueryFilterState
      role: subject
      invariants: [fill-dates.card-local-period]
---

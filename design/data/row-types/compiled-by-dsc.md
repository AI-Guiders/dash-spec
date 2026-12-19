---
type: ADR
schema_version: 2
title: "Row types компилируются в CLR-типы (dsc build types, Roslyn) — доменный объект доезжает до рендера"
description: >-
  Типы строк из спек компилируются в CLR-типы на публикации корпуса (`dsc build types`, Roslyn), а
  хост грузит готовую сборку без передеплоя — рендер получает честный `TItem`.
status: accepted
implementation: >-
  Реализовано: `TypedRowsCompiler` (Roslyn `CSharpCompilation`) в
  src/DashSpec.Execution.Compilation/TypedRows/, команда `dsc build types <corpus-dir> [--out
  <dir>]` (src/DashSpec.Cli/Program.cs → `TypedRowsCompiler.CompileUnits`), загрузка сборок хостом
  (`HostBootstrapService.LoadCatalog` → `TypedRowsCompiler.LoadDirectory`), `CompiledRowTypes`,
  `ChartDataBuilder.BuildTable`, `TypedTableGrid<TRow>`. Сборки — по одной на модуль,
  `DashSpec.TypedRows.<unit_id>.dll` (data/row-types/modular-typed-rows-in-wiring-graph). Типы,
  которых нет в реестре, компилирует в памяти `TypedRowsCompiler.EnsureDocumentRowTypesCompiled`
  (вызывается из PrecompiledReportBundle при сборке отчёта). Тест
  `Compiles_and_creates_typed_rows_from_the_wire`
  (tests/DashSpec.Core.Tests/TypedRowsCompilerTests.cs) покрывает компиляцию и создание
  типизированной строки через `RowTypeRegistry.Create`; вызов `BuildTable` с именем типа
  (`TablePayload.TypedItems`, `RowType`) тестом не покрыт. Во всех полях скомпилированного типа
  свойства nullable независимо от `optional`. Не внедрена выгрузка сборки при обновлении:
  `AssemblyLoadContext` создаётся с `isCollectible: false`, повторная загрузка того же пути в
  `CompiledRowTypes.LoadCore` пропускается. Отличие по проводу — абзац «Изменено по коду
  (отдельного решения нет)» в теле.
language: ru-RU
tags: [dashspec, adr, row-types]

dod:
  domain: data
  object: row-types
  decision: compiled-by-dsc

boundaries:
  why: >-
    Спека декларирует типы строк (`type UsageEventRow { … }`), но компилятор DashSpec хранит их как
    данные (`RowTypeDef` в каталоге) — CLR-типа не существует. По дороге к рендеру доменный объект
    теряется: reader материализует плоские `DashValue[]`, и рендер получает безымянный массив.
    Wire-контракт «значение + схема рядом» (data/row-types/batch-analyzers) это узаконивал — ценой
    того, что нативные механизмы гридов (LINQ-выражения по свойствам `TItem`: группировка,
    сортировка, фильтры) не работают: у массива нет членов. Группировка таблиц
    (data/transform/runtime-grouping) упёрлась в это же: `AllowGrouping` требует POCO, и группы
    пришлось собирать руками. Компиляция типов — шаг публикации корпуса (Roslyn внутри dsc), не
    рантайм и не передеплой хоста: хост грузит готовую сборку рядом с каталогом.
  when: >-
    Применяется к типам строк, объявленным в корпусе (types-юниты `.ds`), и к рендеру таблиц,
    которому нужен настоящий `TItem`. `DashValue[]` остаётся проводом конвейера
    (runtime-трансформеры, фильтры) и едет в payload таблицы рядом с типизированными строками
    (`TablePayload.Rows`); рендер таблицы читает `TypedItems` и `RowType`.
  where:
    include:
      - src/DashSpec.Execution.Compilation/TypedRows/**
      - src/DashSpec.Execution.Runtime/CompiledRowTypes.cs
      - src/DashSpec.Execution.Runtime/ChartDataBuilder.cs
      - src/DashSpec.Cli/Program.cs
      - src/DashSpec.Host/Services/HostBootstrapService.cs
      - src/DashSpec.Modeling.Core/TypeSystem.fs
      - plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/TypedTableGrid.razor
      - plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/TypedTableGrid.razor.cs
      - tests/DashSpec.Core.Tests/TypedRowsCompilerTests.cs
    exclude: []

decision:
  what: >-
    Row types из спек компилируются в CLR-типы командой `dsc build types` (Roslyn
    `CSharpCompilation`); хост грузит готовую сборку рядом с каталогом без передеплоя; рендер
    получает честный `TItem`. dsc парсит types-юниты `.ds` (F#-модель — SSOT как всегда), генерирует
    C# — `sealed class` с типизированными свойствами (`date` → `DateOnly?`, `string` → `string?`,
    `int` → `int?`, `decimal` → `decimal?`, `datetime` → `DateTime?`, …), конструктор из `DashValue[]`
    (значения через `ToClr()` + unbox) и реестр `RowTypeRegistry` (`имя → typeof(T)`,
    `имя → фабрика(DashValue[]) → object`) — и компилирует Roslyn'ом в сборку, которую кладёт рядом
    с каталогом корпуса. Никаких csproj у автора: автор работает только с .ds (+ вьюхи в БД);
    публикация корпуса = .ds (+ пересобранная сборка типов, если менялись типы строк); Source
    Generators не используются — компиляция живёт внутри dsc (это .NET-инструмент слоя исполнения;
    моделирование остаётся F#). Хост не передеплоивается: при загрузке / обновлении каталога он
    находит сборку рядом, грузит рантаймом (AssemblyLoadContext, unload при обновлении) и связывает
    с каталогом по имени. Материализация в конвейере: `BuildTable` (конвейер, не рендер) строит
    CLR-строки через реестр по `RowsType` — payload несёт типизированные строки (реальный `TItem[]`)
    + `Type` для generic-инстанцирования; рядом в payload остаётся `DashValue[]` (`TablePayload.Rows`).
    Рендер тупой: `MakeGenericType(payload.RowType)` +
    `DynamicComponent`, ноль резолва типов и ноль фабрик на стороне рендера. Тип не найден → громкая
    ошибка: сборка типов — шаг пайплайна публикации, отдельного wire-пути нет.
  trade_off: >-
    Смена типов строк требует `dsc build types` (публикация); правки остальных частей спеки живут на
    лету, как сейчас.

alternatives:
  - id: runtime-type-emission
    option: Runtime-генерация типов (Emit).
    why: >-
      Запрещена линией проекта — рефлексия / генерация на горячем пути; компиляция на публикации даёт
      то же без рантайм-механики.
  - id: source-generators-with-csproj
    option: Source Generators (csproj-обвязка корпуса).
    why: >-
      Требуют csproj у автора и пересборки при публикации; автор работает только с ds, а хост не
      передеплоивается. Roslyn внутри dsc покрывает то же.
  - id: stay-on-wire-arrays
    option: Остаться на wire-массивах навсегда.
    why: >-
      Каждый нативный механизм гриды приходится reimplement'ить руками (группировка уже,
      сортировка / фильтры следующие) — накопление ручного дубля.
  - id: dictionary-rows
    option: "`Dictionary<string, object>` строки."
    why: >-
      Не члены типа, LINQ-выражения не работают.

invariants:
  - id: row-types.compiled-at-publish-not-runtime
    rule: >-
      Типы строк компилируются в CLR-типы на публикации (`dsc build types`, Roslyn), а не
      генерируются в рантайме.
    enforcement: test
  - id: row-types.no-csproj-for-author
    rule: >-
      Автор работает только с .ds (+ вьюхи в БД); csproj и Source Generators у автора нет.
    enforcement: manual
  - id: row-types.host-not-redeployed
    rule: >-
      Хост не передеплоивается: сборка типов грузится при загрузке / обновлении каталога и связывается
      с каталогом по имени.
    enforcement: manual
  - id: row-types.materialized-in-pipeline
    rule: >-
      `BuildTable` (конвейер, не рендер) строит CLR-строки через реестр по `RowsType`; рендер
      получает типизированные строки + `Type` и не резолвит типы; тип не найден → громкая ошибка.
    enforcement: test
  - id: row-types.wire-array-rides-with-typed-rows
    rule: >-
      `DashValue[]` остаётся проводом конвейера (runtime-трансформеры, фильтры) и едет в payload
      таблицы рядом с типизированными строками (`TablePayload.Rows`, `TypedItems`, `RowType`); рендер
      таблицы читает `TypedItems` и `RowType`.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/row-types/batch-analyzers
    kind: complements
  - target: data/transform/runtime-grouping
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/TypedRows/TypedRowsCompiler.cs
        member: TypedRowsCompiler.Compile
      role: enforces
      invariants:
        - row-types.compiled-at-publish-not-runtime
        - row-types.no-csproj-for-author
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/TypedRows/TypedRowsCompiler.cs
        member: TypedRowsCompiler.LoadDirectory
      role: enforces
      invariants: [row-types.host-not-redeployed]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CompiledRowTypes.cs
        member: CompiledRowTypes
      role: enforces
      invariants: [row-types.materialized-in-pipeline]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartDataBuilder.cs
        member: ChartDataBuilder.BuildTable
      role: enforces
      invariants:
        - row-types.materialized-in-pipeline
        - row-types.wire-array-rides-with-typed-rows
    - anchor:
        family: code
        file: src/DashSpec.Cli/Program.cs
        member: BuildTypes
      role: enforces
      invariants: [row-types.compiled-at-publish-not-runtime]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/HostBootstrapService.cs
        member: HostBootstrapService
      role: enforces
      invariants: [row-types.host-not-redeployed]
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/TypedTableGrid.razor.cs
        member: TypedTableGrid
      role: subject
      invariants: [row-types.materialized-in-pipeline]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/TypedRowsCompilerTests.cs
        member: Compiles_and_creates_typed_rows_from_the_wire
      role: enforces
      invariants:
        - row-types.compiled-at-publish-not-runtime
        - row-types.materialized-in-pipeline
---

## Провод таблицы

**Изменено по коду (отдельного решения нет).** Было: `DashValue[]` остаётся внутренним проводом
конвейера, за payload-границей таблицы его нет. Стало: `DashValue[]` остаётся проводом конвейера
(runtime-трансформеры, фильтры) и едет в payload таблицы рядом с типизированными строками
(`TablePayload.Rows`, `TypedItems`, `RowType` — `ChartDataBuilder.BuildTable`); рендер таблицы читает
`TypedItems` и `RowType` (`RadzenCardViz.razor` передаёт их в `TypedTableGrid`).

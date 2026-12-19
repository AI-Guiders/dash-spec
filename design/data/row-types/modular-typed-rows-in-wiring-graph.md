---
type: ADR
schema_version: 2
title: "Модульные сборки TypedRows и хранение соответствия типов строкам и сборкам прямо в WiringGraph"
description: >-
  Каждый тип строки получает координату происхождения (модуль, пространство имён, сборка); она
  хранится в `WiringGraph` вместе с узлами типов и рёбрами привязки, а компиляция идёт одной
  сборкой на модуль.
status: accepted
implementation: >-
  Реализовано: `RowTypeOrigin` (src/DashSpec.Modeling.Core/TypeSystem.fs) доступна для
  `RowTypeDef` как расширение `Origin` (не поле записи: `RowTypeDef.withOrigin` / `originOf`);
  присваивается при парсинге `module types <id>` (`TypeProjector.projectTypesFromAst`) и при
  выводе типов в `module flow <id>` (`DataFlowProjector.parseModule`). Узлы `WiringNodeKind.RowType`,
  рёбра `WiringEdgeKind.TypeBind` и словарь `WiringGraph.RowTypes`
  (src/DashSpec.Modeling.Core/WiringGraph.fs) строит `DocumentWiringGraphBuilder`. Компиляция —
  `TypedRowsCompiler.CompileUnits` и `EnsureDocumentRowTypesCompiled`; реестр — `CompiledRowTypes`
  (`LoadedAssemblies`, `Origins`, `TryGetOrigin`). Тест —
  `WiringGraph_stores_modular_RowTypeOrigin_and_CompileUnits_splits_assemblies_by_unit`
  (tests/DashSpec.Execution.Compilation.Tests/ReportCompilerCompileTests.cs). Отличия от текста
  решения: `LoadDirectory` — метод `TypedRowsCompiler`, а не `CompiledRowTypes`;
  `EnsureDocumentRowTypesCompiled` берёт координату из `document.WiringGraph.RowTypes` с запасом
  `def.Origin`, компилирует только типы, которых нет в реестре, и называет in-memory сборку
  `DashSpec.TypedRows.<UnitId>.<guid>`; в CLR не компилируются типы с полями из квалифицированных
  имён (`r.name`) — они отфильтровываются в обоих методах компиляции.
language: ru-RU
tags: [dashspec, adr, row-types]

dod:
  domain: data
  object: row-types
  decision: modular-typed-rows-in-wiring-graph

boundaries:
  why: >-
    В первичной реализации компиляции строковых типов в CLR
    (data/row-types/compiled-by-dsc, `TypedRowsCompiler` + `CompiledRowTypes`) все типы корпуса
    сваливались в одну монолитную сборку `DashSpec.TypedRows.dll`. Были потеряны границы модулей
    `module types <unit_id>` и `namespace`: типы объявляются в отдельных модулях или выводятся в
    `module flow <flow_id>`, но компилировались в одну сборку. В `WiringGraph` не были
    представлены сами типы строк (`RowTypeDef`), их принадлежность к модулю (`UnitId`, `Namespace`,
    `AssemblyName`) и рёбра привязки типов к узлам потока и карточкам (`TypeBind`). А
    `CompiledRowTypes` отслеживал только один `LoadedFrom` вместо реестра модульных сборок,
    индексированного по координатам из графа.
  when: >-
    Применяется к объявленным (`module types <id>`) и выведенным (`module flow <id>`) типам строк
    документа: к их представлению в `WiringGraph`, к компиляции в CLR-сборки и к загрузке реестра.
  where:
    include:
      - src/DashSpec.Modeling.Core/TypeSystem.fs
      - src/DashSpec.Modeling.Core/WiringGraph.fs
      - src/DashSpec.Modeling.Parse/Document/DocumentWiringGraphBuilder.fs
      - src/DashSpec.Modeling.Parse/Types/TypeProjector.fs
      - src/DashSpec.Execution.Compilation/TypedRows/TypedRowsCompiler.cs
      - src/DashSpec.Execution.Runtime/CompiledRowTypes.cs
      - tests/DashSpec.Execution.Compilation.Tests/ReportCompilerCompileTests.cs
    exclude: []

decision:
  what: >-
    Каждому `RowTypeDef` сопоставляется координата происхождения `RowTypeOrigin` (`UnitId`,
    `Namespace`, `AssemblyName` = `DashSpec.TypedRows.<UnitId>`), присваиваемая при парсинге
    `module types <id>` и при выводе типов в `module flow <id>`. В `WiringGraph` для каждого типа
    создаётся узел `type.<TypeName>` со `Scope = Some "unit:<UnitId>"`, от него проводятся рёбра
    `TypeBind` к узлам потока (`source` / `transformer`) и карточкам, использующим этот тип, а
    сам граф хранит словарь `RowTypes: IReadOnlyDictionary<string, RowTypeOrigin>` — прямую связь
    имени типа с модулем и CLR-сборкой. Компиляция помодульная:
    `TypedRowsCompiler.CompileUnits(definitions, outputDirectory)` группирует типы по
    `Origin.UnitId` и компилирует отдельную сборку `DashSpec.TypedRows.<UnitId>.dll` на каждый
    модуль; `EnsureDocumentRowTypesCompiled(document)` берёт соответствие `TypeName -> RowTypeOrigin`
    напрямую из `document.WiringGraph.RowTypes` и компилирует по одной in-memory сборке на модуль.
    `CompiledRowTypes` хранит мультисборочный реестр `LoadedAssemblies` и карту
    `Origins: IReadOnlyDictionary<string, RowTypeOrigin>`.
  trade_off: ""

alternatives: []

invariants:
  - id: typed-rows.origin-on-every-row-type
    rule: >-
      Каждому `RowTypeDef` сопоставлена координата происхождения `RowTypeOrigin` (`UnitId`,
      `Namespace`, `AssemblyName`), присваиваемая при парсинге `module types <id>` и при выводе
      типов в `module flow <id>`.
    enforcement: manual
  - id: typed-rows.graph-is-source-of-truth
    rule: >-
      Соответствие типа строки его `.ds`-модулю, `namespace`, CLR-сборке и потребляющим узлам
      потока и карточкам хранится в `WiringGraph` (узлы `RowType`, рёбра `TypeBind`, словарь
      `RowTypes`).
    enforcement: test
  - id: typed-rows.assembly-per-unit
    rule: >-
      Каждый `module types <id>` / `module flow <id>` компилируется в свою сборку
      `DashSpec.TypedRows.<id>.dll`.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/row-types/compiled-by-dsc
    kind: extends
  - target: data/types/dashflow-type-system
    kind: complements
  - target: data/dataflow/unified-graph-flow-and-routing
    kind: complements
  - target: language/syntax/inductive-operator-composition
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/TypeSystem.fs
        member: RowTypeOrigin
      role: enforces
      invariants: [typed-rows.origin-on-every-row-type]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Types/TypeProjector.fs
        member: TypeProjector.parseTypesModule
      role: enforces
      invariants: [typed-rows.origin-on-every-row-type]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/WiringGraph.fs
        member: WiringGraph.RowTypes
      role: enforces
      invariants: [typed-rows.graph-is-source-of-truth]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentWiringGraphBuilder.fs
        member: DocumentWiringGraphBuilder
      role: enforces
      invariants: [typed-rows.graph-is-source-of-truth]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/TypedRows/TypedRowsCompiler.cs
        member: TypedRowsCompiler.CompileUnits
      role: enforces
      invariants: [typed-rows.assembly-per-unit]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/TypedRows/TypedRowsCompiler.cs
        member: TypedRowsCompiler.EnsureDocumentRowTypesCompiled
      role: enforces
      invariants:
        - typed-rows.assembly-per-unit
        - typed-rows.graph-is-source-of-truth
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CompiledRowTypes.cs
        member: CompiledRowTypes.LoadedAssemblies
      role: subject
      invariants: [typed-rows.assembly-per-unit]
    - anchor:
        family: code
        file: tests/DashSpec.Execution.Compilation.Tests/ReportCompilerCompileTests.cs
        member: WiringGraph_stores_modular_RowTypeOrigin_and_CompileUnits_splits_assemblies_by_unit
      role: enforces
      invariants:
        - typed-rows.graph-is-source-of-truth
        - typed-rows.assembly-per-unit
---

## Координата происхождения типа `RowTypeOrigin`

| Поле | Значение |
|------|----------|
| `UnitId` | Идентификатор модуля `module types <unit_id>` (или `module flow <flow_id>` для выведенных типов) |
| `Namespace` | Пространство имён модуля (`namespace ...`) |
| `AssemblyName` | Каноническое имя модульной CLR-сборки `DashSpec.TypedRows.<UnitId>` |

При парсинге `module types <id>` и выводе типов в `module flow <id>` каждому `RowTypeDef`
автоматически присваивается `RowTypeOrigin(env.Id, env.Namespace, $"DashSpec.TypedRows.{env.Id}")`.

## Узлы, рёбра и таблица в `WiringGraph`

- В `WiringNodeKind` добавлен `RowType`. Для каждого типа документа создаётся узел `type.<TypeName>`
  со `Scope = Some "unit:<UnitId>"`.
- В `WiringEdgeKind` добавлен `TypeBind`. От узла `type.<TypeName>` проводятся рёбра `TypeBind` к
  узлам потока (`source` / `transformer`) и карточкам (`card`), использующим этот тип.
- Сам `WiringGraph` хранит словарь `RowTypes: IReadOnlyDictionary<string, RowTypeOrigin>`,
  связывающий имя типа напрямую с его модулем и CLR-сборкой (`UnitId`, `Namespace`, `AssemblyName`).

## Помодульная компиляция и загрузка

1. **`TypedRowsCompiler.CompileUnits(definitions, outputDirectory)`**: группирует `RowTypeDef`
   по `Origin.UnitId` и компилирует отдельную сборку `DashSpec.TypedRows.<UnitId>.dll` на каждый
   модуль `types` / `flow`.
2. **`TypedRowsCompiler.EnsureDocumentRowTypesCompiled(document)`**: берёт соответствие
   `TypeName -> RowTypeOrigin` напрямую из **`document.WiringGraph.RowTypes`**, группирует ещё не
   загруженные типы по `Origin.UnitId` (`Origin.AssemblyName`) и компилирует по одной in-memory
   сборке `DashSpec.TypedRows.<UnitId>.dll` на каждый модуль графа.
3. **`CompiledRowTypes`**: хранит мультисборочный реестр `LoadedAssemblies` и карту
   `Origins: IReadOnlyDictionary<string, RowTypeOrigin>`, а также метод `LoadDirectory(catalogDir)`,
   загружающий все `DashSpec.TypedRows*.dll` рядом с каталогом.

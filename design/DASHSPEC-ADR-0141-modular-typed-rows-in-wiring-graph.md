---
type: ADR
id: DASHSPEC-ADR-0141
title: "Модульные сборки TypedRows и хранение соответствия типов строкам и сборкам прямо в WiringGraph"
status: "Accepted"
implementation: "Реализовано в TypeSystem.fs (RowTypeOrigin на RowTypeDef), WiringGraph.fs (WiringNodeKind.RowType, WiringEdgeKind.TypeBind, WiringGraph.RowTypes), DocumentWiringGraphBuilder.fs, TypeModuleParser.fs, TypedRowsCompiler.cs (CompileUnits и графовая группировка в EnsureDocumentRowTypesCompiled) и CompiledRowTypes.cs (мультисборочный реестр с привязкой к RowTypeOrigin)."
date: 2026-11-26
tags: [dashspec, adr, architecture, compiler, typed-rows, wiring-graph, types, roslyn]
language: ru-RU
relates:
  - DASHSPEC-ADR-0079
  - DASHSPEC-ADR-0091
  - DASHSPEC-ADR-0124
  - DASHSPEC-ADR-0139
---

# DASHSPEC-ADR-0141: Модульные сборки `TypedRows` и хранение соответствия типов в `WiringGraph`

## Context

В первичной реализации компиляции строковых типов в CLR (`DASHSPEC-ADR-0124`, `TypedRowsCompiler` + `CompiledRowTypes`) все типы корпуса сваливались в одну монолитную сборку `DashSpec.TypedRows.dll`:

1. **Потеря границ модулей `module types <unit_id>` и `namespace`:**
   Несмотря на то, что в `.ds` типы объявляются в отдельных модулях `module types <unit_id>` со своим `namespace <Namespace>` (или выводятся в `module flow <flow_id>`), `TypedRowsCompiler` компилировал все `RowTypeDef` в одну сборку `DashSpec.TypedRows.dll`.
2. **Отсутствие соответствия типов и сборок в графе (`WiringGraph`):**
   `WiringGraph` содержал узлы карточек, фильтров, слотов и потоков, но сами типы строк (`RowTypeDef`), их принадлежность к модулю (`UnitId`, `Namespace`, `AssemblyName`) и рёбра привязки типов к узлам потока и карточкам (`TypeBind`) не были представлены в `WiringGraph`.
3. **Однослотовый `CompiledRowTypes`:**
   `CompiledRowTypes` отслеживал только один `LoadedFrom`, вместо реестра модульных сборок `DashSpec.TypedRows.<unit_id>.dll`, индексированного по координатам из графа.

## Decision

### 1. Координата происхождения типа `RowTypeOrigin`

Каждому `RowTypeDef` сопоставляется его координата происхождения в графе модулей (`RowTypeOrigin`):
- `UnitId`: идентификатор модуля `module types <unit_id>` (или `module flow <flow_id>` для выведенных типов);
- `Namespace`: пространство имён модуля (`namespace ...`);
- `AssemblyName`: каноническое имя модульной CLR-сборки `DashSpec.TypedRows.<UnitId>`.

При парсинге `module types <id>` (`TypeModuleParser.parseTypesModule`) и выводе типов в `module flow <id>` (`DashflowModuleParser`) каждому `RowTypeDef` автоматически присваивается `RowTypeOrigin(env.Id, env.Namespace, $"DashSpec.TypedRows.{env.Id}")`.

### 2. Узлы `WiringNodeKind.RowType`, рёбра `WiringEdgeKind.TypeBind` и таблица `WiringGraph.RowTypes`

В `WiringGraph` (`src/DashSpec.Modeling.Core/WiringGraph.fs` и `DocumentWiringGraphBuilder.fs`):
- В `WiringNodeKind` добавляется `RowType`. Для каждого типа документа создаётся узел `type.<TypeName>` со `Scope = Some "unit:<UnitId>"`.
- В `WiringEdgeKind` добавляется `TypeBind`. От узла `type.<TypeName>` проводятся рёбра `TypeBind` к узлам потока (`source` / `transformer`) и карточкам (`card`), использующим этот тип.
- Сам `WiringGraph` хранит словарь `RowTypes: IReadOnlyDictionary<string, RowTypeOrigin>`, связывающий имя типа напрямую с его модулем и CLR-сборкой (`UnitId`, `Namespace`, `AssemblyName`).

### 3. Помодульная компиляция и загрузка (`TypedRowsCompiler` + `CompiledRowTypes`)

1. **`TypedRowsCompiler.CompileUnits(definitions, outputDirectory)`**:
   Группирует `RowTypeDef` по `Origin.UnitId` и компилирует отдельную сборку `DashSpec.TypedRows.<UnitId>.dll` на каждый модуль `types` / `flow`.
2. **`TypedRowsCompiler.EnsureDocumentRowTypesCompiled(document)`**:
   Берёт соответствие `TypeName -> RowTypeOrigin` напрямую из **`document.WiringGraph.RowTypes`**, группирует ещё не загруженные типы по `Origin.UnitId` (`Origin.AssemblyName`) и компилирует по одной in-memory сборке `DashSpec.TypedRows.<UnitId>.dll` на каждый модуль графа.
3. **`CompiledRowTypes`**:
   Хранит мультисборочный реестр `LoadedAssemblies` и карту `Origins: IReadOnlyDictionary<string, RowTypeOrigin>`, а также метод `LoadDirectory(catalogDir)`, загружающий все `DashSpec.TypedRows*.dll` рядом с каталогом.

## Consequences

- **Модульность CLR-типов:** каждый `module types <id>` компилируется в свою сборку `DashSpec.TypedRows.<id>.dll`.
- **Граф как единственный источник истины (SSOT):** соответствие между типом строки, его `.ds`-модулем, `namespace`, CLR-сборкой и потребляющими его узлами потока/карточками хранится непосредственно в `WiringGraph`.

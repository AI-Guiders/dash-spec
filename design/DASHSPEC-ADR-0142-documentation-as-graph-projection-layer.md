---
type: ADR
id: DASHSPEC-ADR-0142
title: "Типизированная адресация подграфа Document.ResolvedDocumentation через LanguageObjectRef и сборка книги без повторного парсинга диска"
status: "Accepted"
implementation: "Реализовано в DashSpecAstNodes.fs (LanguageObjectKind и LanguageObjectRef с CustomEquality/CustomComparison и IEquatable/IComparable), DashSpecDocumentation.fs (DashSpecSymbolDoc.Target: LanguageObjectRef, indexBySymbol -> IReadOnlyDictionary<LanguageObjectRef, DashSpecSymbolDoc>), UnitProjector.fs (SurfaceTextCatalog поверх Map<LanguageObjectRef, string>), DocumentTypes.fs, DashSpecDocGenerator.cs (ClassifyStdlibDoc по ObjectKind/Namespace и BuildWorkspaceCatalogFromResolvedDocs) и Help.razor."
date: 2026-11-27
tags: [dashspec, adr, architecture, documentation, language-object-ref, compilation-pipeline]
language: ru-RU
relates:
  - DASHSPEC-ADR-0098
  - DASHSPEC-ADR-0130
  - DASHSPEC-ADR-0138
  - DASHSPEC-ADR-0139
  - DASHSPEC-ADR-0143
  - DASHSPEC-ADR-0144
  - DASHSPEC-ADR-0145
---

# DASHSPEC-ADR-0142: Типизированная адресация `Document.ResolvedDocumentation` через `LanguageObjectRef` и отказ от повторного парсинга диска

## Context

У скомпилированного `DashboardDocument` (`src/DashSpec.Modeling.Parse/Document/DocumentTypes.fs`) уже есть подграф документации **`document.ResolvedDocumentation`**, который собирается штатным двухфазным компилятором во время `UnitImport.registerEnvelopeWithQualifier` (`state.RegisterUnitDocsFromTree(Some path, tree)` в `UnitImport.fs:289`) и сливается в `DashboardComposer.mergeTabModules`.

В `DashSpec.Modeling.Parse.Syntax` (`DashSpecAstNodes.fs:58-90`) также уже существует каноническая типизированная адресация объектов языка **`LanguageObjectRef = { Kind: LanguageObjectKind option; Path: DotSyntax }`**, используемая в `module texts` и `module defaults`.

Однако в `DashSpecDocumentation.fs` и `DashSpecDocGenerator.cs` оставались три нарушения:
1. **Строковые ключи `IReadOnlyDictionary<string, DashSpecSymbolDoc>` и `Kind: string`:**
   Вместо существующего `LanguageObjectRef` использовались сырые строки `Kind: string`, `ReferencedSymbols: string[]` и склеенный через точку ключ `$"{shortKind}.{d.Id}"`.
2. **Лестница `if (resName.StartsWith("stdlib/..."))` в `DashSpecDocGenerator`:**
   Классификация символов стандартной библиотеки зависела от физических путей папок, а не от типизированного `Target.Kind`.
3. **Повторное сканирование диска в `BuildWorkspaceCatalog`:**
   При открытии `/help` `DashSpecDocGenerator` игнорировал уже собранный компилятором подграф `Session.Document.ResolvedDocumentation` и заново парсил с диска все `.ds`-файлы рабочего каталога через `UnitIndexModule.corpusFiles`.

## Decision

1. **Единая типизированная адресация через существующий `LanguageObjectRef`:**
   - Существующий DU `LanguageObjectKind` (`DashSpecAstNodes.fs:58`) дополняется уже имеющимися DU ядра:
     `Module of kind: DashSpecModuleKind` | `Block of keyword: DashSpecBlockKeyword` | `Type` | `Port` | `Operator` | `Subgrammar` | `Unit` | `Hotkey` (наряду с `Report`, `Section`, `Page`, `Card`, `Filter`, `Diagram`, `Field`, `View`, `Rule`).
   - Узел `DashSpecSymbolDoc` несёт типизированный **`Target: LanguageObjectRef`** и **`ReferencedSymbols: LanguageObjectRef[]`**, а подграф документации индексируется по **`LanguageObjectRef`**.
2. **Классификация `stdlib` по `Target.Kind` и предпрогрев `StdlibCatalog`:**
   - `StdlibCatalog` классифицирует узлы по `Target.Kind: LanguageObjectKind option` без `if (resName.StartsWith(...))`, собирается один раз при инициализации и кэшируется в памяти процесса.
3. **Использование уже собранного `Session.Document.ResolvedDocumentation`:**
   - Сборка книги документации рабочего каталога (`symbols = "workspace"`) читает уже собранный компилятором подграф `document.ResolvedDocumentation` без повторного обхода диска при открытии `/help`.

## Consequences

- `LanguageObjectRef` (`LanguageObjectKind` + `DotSyntax`) становится единым типизированным ключом адресации объектов языка в `module texts`, `module defaults` и `document.ResolvedDocumentation`.
- Исключается повторное чтение и парсинг `.ds`-файлов рабочего каталога при переходе на `/help`.

---
type: ADR
schema_version: 2
title: "Декларативный граф грамматики синтаксиса (DashSpecGrammarGraph): единый автомат вложенности контейнеров и цепочек токенов"
description: >-
  Правила «какой блок допустим внутри какого контейнера» и «какой токен ожидается после какого
  токена в строке» заданы декларативно в одном модуле DashSpecGrammarGraph над типизированным
  деревом; редакторский интеллект только проецирует его ожидания в подсказки.
status: accepted
implementation: >-
  Реализован в слое src/DashSpec.Modeling.Parse/Syntax: GrammarGraphTypes.fs (GrammarScope,
  GrammarSymbolKind, GrammarExpectation, GrammarQueryResult), GrammarGraphContainerRules.fs
  (containerStarters, moduleStarters), GrammarGraphTransitions.fs (lineTransitions,
  propertyValueDomain, describeExpectation, diagnoseStatementTokens) и фасад DashSpecGrammarGraph.fs
  (expectedAt возвращает GrammarQueryResult: scope, объемлющий блок, префикс, expectations).
  GrammarScope.Block несёт `blockId: string option`. Граф подключён в DashSpecEditorIntelligence
  (GetCompletionsAtOffset) и DashSpecCompletion; ветвящаяся императивная логика из
  DashSpecEditorIntelligence удалена. Сверх решения графом пользуются парсеры —
  diagnoseStatementTokens сообщает о неожиданном операторе (DataFlowProjector, FlowPortsParser) —
  и каталог документации (DocumentationGrammarChildren: containerStarters, propertyValueDomain).
  Тест «the vocabulary of a declared kind reaches the grammar graph»
  (tests/DashSpec.Modeling.Parse.Tests/ModuleKindPluginTests.fs) проверяет containerStarters для
  вида, объявленного плагином; тестов expectedAt и lineTransitions нет.
language: ru-RU
tags: [dashspec, adr, syntax]

dod:
  domain: language
  object: syntax
  decision: declarative-syntax-grammar-graph

boundaries:
  why: >-
    После перевода компилятора на типизированное дерево `ParseTree`
    (`language/syntax/unified-graph-pipeline-and-typed-ast`), микроядро юнитов (`UnitGrammar` /
    `UnitProjector`, `language/construct/pluggable-compiler-microkernel-and-value-types`) и
    трёхуровневую иерархию конструктов (`Construct`, `language/construct/hierarchy-three-tiers`)
    словари отдельных сущностей уже живут в декларативных реестрах: виды юнитов и импортов —
    `stdlib/units/units.ds` (`ImportKindRegistry`); трансформы и их параметры —
    `stdlib/transforms/**.ds` (`TransformDeclarations`); виды диаграмм и их схемы —
    `DiagramKindRegistry`; схемы свойств блоков — `PropertySchemas`. Однако правила следования
    оставались закодированными императивными `if/else`-ветками в `DashSpecEditorIntelligence.cs` и
    `DashSpecCompletion.fs`. В языке DashSpec в каждой позиции (кроме свободного выбора
    идентификатора при объявлении) множество допустимых следующих токенов строго детерминировано
    текущим контейнером (`GrammarScope`) и префиксом токенов текущей строки. Императивные
    `if`-проверки приводили к рассинхронизации с реальными парсерами — например, предложение
    `transform <plugin>` без обязательного `use` внутри `transformer` или предложение карточек вне
    блока `report`.
  when: >-
    Применяется к вычислению допустимых следующих токенов по типизированному дереву `ParseTree` —
    детерминированный IntelliSense в любой точке файла. Не покрывает свободный выбор идентификатора
    при объявлении.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Syntax/DashSpecGrammarGraph.fs
      - src/DashSpec.Modeling.Parse/Syntax/GrammarGraphTypes.fs
      - src/DashSpec.Modeling.Parse/Syntax/GrammarGraphContainerRules.fs
      - src/DashSpec.Modeling.Parse/Syntax/GrammarGraphTransitions.fs
      - src/DashSpec.Modeling.Parse/Syntax/DocumentationGrammarChildren.fs
      - src/DashSpec.Execution.Compilation/DashSpecEditorIntelligence.cs
      - src/DashSpec.CodeCenter/DashSpecCompletion.fs
    exclude: []

decision:
  what: >-
    В слое `DashSpec.Modeling.Parse.Syntax` вводится декларативный граф переходов грамматики
    `DashSpecGrammarGraph`. Позиция в `ParseTree` однозначно определяет стек активных
    контейнеров — `GrammarScope`. Каждое исходящее ребро графа из состояния `(GrammarScope,
    PrefixTokens)` указывает на типизированный класс ожидаемого токена — `GrammarExpectation`. Два
    слоя рёбер: мапа контейнеров — какие открывающие ключевые слова блоков, клаузы, схемы
    `PropertySchemas` и символы могут начинать строку внутри данного `GrammarScope`; граф
    переходов внутри строки — по уже набранным на строке типизированным токенам (`SyntaxToken`)
    детерминированно возвращает следующие ожидаемые токены. `DashSpecEditorIntelligence` больше не
    содержит грамматических `if`-веток: он вызывает `DashSpecGrammarGraph.expectedAt tree
    caretOffset` и отображает `GrammarExpectation` в `CompletionSuggestion`, разрешая `SymbolRef`
    через `DashSpecWorkspaceIndex` / `UnitIndex`; C#-обвязка становится тонким проектором
    `GrammarExpectation -> CompletionSuggestion`.
  trade_off: ""

alternatives: []

invariants:
  - id: grammar-graph.rules-are-declarative
    rule: >-
      Переходы между контейнерами и токенами заданы декларативно в одном модуле слоя
      `DashSpec.Modeling.Parse.Syntax`; в `DashSpecEditorIntelligence` нет грамматических
      `if`-веток.
    enforcement: manual
  - id: grammar-graph.expectations-are-typed
    rule: >-
      Каждое ребро графа из состояния `(GrammarScope, PrefixTokens)` указывает на типизированный
      класс `GrammarExpectation`.
    enforcement: manual
  - id: grammar-graph.intellisense-reads-the-graph
    rule: >-
      IntelliSense получает ожидания только через `DashSpecGrammarGraph.expectedAt` и предлагает
      те одиночные токены, которые реально принимает парсер в данном `GrammarScope`.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/syntax/unified-graph-pipeline-and-typed-ast
    kind: extends
  - target: language/construct/pluggable-compiler-microkernel-and-value-types
    kind: extends
  - target: language/construct/hierarchy-three-tiers
    kind: extends
  - target: plugins/studio/host-plugin
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/DashSpecGrammarGraph.fs
        member: DashSpecGrammarGraph.expectedAt
      role: enforces
      invariants: [grammar-graph.intellisense-reads-the-graph]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/GrammarGraphContainerRules.fs
        member: GrammarGraphContainerRules.containerStarters
      role: enforces
      invariants: [grammar-graph.rules-are-declarative]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/GrammarGraphTransitions.fs
        member: GrammarGraphTransitions.lineTransitions
      role: enforces
      invariants: [grammar-graph.rules-are-declarative]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/GrammarGraphTypes.fs
        member: GrammarExpectation
      role: enforces
      invariants: [grammar-graph.expectations-are-typed]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/DashSpecEditorIntelligence.cs
        member: DashSpecEditorIntelligence.GetCompletionsAtOffset
      role: enforces
      invariants: [grammar-graph.intellisense-reads-the-graph]
    - anchor:
        family: code
        file: src/DashSpec.CodeCenter/DashSpecCompletion.fs
        member: DashSpecCompletion
      role: enforces
      invariants: [grammar-graph.intellisense-reads-the-graph]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/DashSpecWorkspaceIndex.cs
        member: DashSpecWorkspaceIndex
      role: subject
      invariants: [grammar-graph.intellisense-reads-the-graph]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/UnitIndex.fs
        member: UnitIndex
      role: subject
      invariants: [grammar-graph.intellisense-reads-the-graph]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/ModuleKindPluginTests.fs
        member: the vocabulary of a declared kind reaches the grammar graph
      role: enforces
      invariants: [grammar-graph.rules-are-declarative]
---

## Узлы области видимости (`GrammarScope`)

Позиция в `ParseTree` однозначно определяет стек активных контейнеров (`DashSpecAstNode.ModuleDeclaration`
и `DashSpecAstNode.BlockDeclaration`, чей `HeaderSpan.End < caretOffset`):

```fsharp
[<RequireQualifiedAccess>]
type GrammarScope =
    | Root
    | Module of kind: DashSpecModuleKind
    | Block of keyword: DashSpecBlockKeyword * blockId: string option * parent: GrammarScope
```

## Типизированные ожидания (`GrammarExpectation`)

```fsharp
[<RequireQualifiedAccess>]
type GrammarSymbolKind =
    | UnitOfKind of unitKeyword: string
    | Namespace
    | RowType
    | DeclaredFilter
    | DeclaredCard
    | DeclaredFlowNode
    | DeclaredPort of role: PortDeclRole

[<RequireQualifiedAccess>]
type GrammarExpectation =
    | Keyword of word: string * detail: string
    | PropertyKey of spec: PropertySchemas.PropertySpec * context: string
    | ClosingKeyword of word: string
    | UnitKindKeyword
    | ImportKindKeyword
    | TransformPluginId
    | DiagramKindId
    | SymbolRef of kind: GrammarSymbolKind
    | ValueDomain of propertyKey: string * values: string list

type GrammarQueryResult =
    { Scope: GrammarScope
      EnclosingBlock: BlockDeclarationSyntax option
      Prefix: string
      Expectations: GrammarExpectation list }
```

## Два слоя рёбер графа

1. **Мапа контейнеров (`GrammarScope -> GrammarExpectation list`).** Определяет, какие
   открывающие ключевые слова блоков, клаузы, схемы `PropertySchemas` и символы могут начинать
   строку внутри данного `GrammarScope`.
2. **Граф переходов внутри строки (`GrammarScope -> SyntaxToken list -> GrammarExpectation list`).**
   По уже набранным на текущей строке типизированным токенам (`SyntaxToken`) детерминированно
   возвращает следующие ожидаемые токены:
   - `[module]` → `UnitKindKeyword`
   - `[end]` → `ClosingKeyword` активного контейнера
   - `[import]` → `ImportKindKeyword` → `Keyword "from"` → `SymbolRef Namespace`
   - `(Block Ports, [default])` → `Keyword "input" | Keyword "output"` → `SymbolRef (DeclaredPort role)`
   - `(Block Ports, [input])` → `Keyword "stream" | Keyword "scalar"` → `<ident>` → `:` → `SymbolRef RowType`
   - `(Block Ports, [output])` → `Keyword "stream"` → `<ident>` → `:` → `SymbolRef RowType`
   - `(Block Transformer, [transform])` → `Keyword "use"` → `TransformPluginId`
   - `(Block Filter, [bind])` → `Keyword "field" | Keyword "date" | Keyword "top"`
   - `(Block Connect, [use])` → `Keyword "palette" | Keyword "flow"` → `SymbolRef (UnitOfKind ...)`
   - `(Block Source, [use])` → `Keyword "provider"` → `ValueDomain("provider", ...)`

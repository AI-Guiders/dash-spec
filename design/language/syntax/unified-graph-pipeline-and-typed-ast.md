---
type: ADR
schema_version: 2
title: "Единый графовый конвейер (parse → graph → IR) и типизированный AST членов"
description: >-
  Один проход парса даёт типизированное дерево и граф концептов: все блочные контейнеры языка —
  первоклассные кейсы, члены блоков — типизированные узлы, а модульные компиляторы проецируют IR
  прямо из дерева.
status: accepted
implementation: >-
  Реализован полностью, без запасных путей через построчное чтение токенов: первоклассные виды
  модулей `DashSpecModuleKind` (Flow of emitViews: bool и др.), `DashSpecBlockKeyword`,
  типизированные узлы членов и проекция модулей напрямую из AST. Имена в коде: вместо
  `ModuleGrammar.unwrap` — `UnitGrammar.unwrap`; модульных парсеров, названных в оригинале
  (`TypeModuleParser`, `DashflowModuleParser`, `LayoutModuleParser`, `PresentationModuleParser`,
  `TransformModuleParser`), нет — проекцию делают `TypeProjector`, `DataFlowProjector`,
  `LayoutProjector`, `UnitProjector`, `TransformDeclarationParser`; `flattenTokens` и `blockReader`
  отсутствуют (остались только имена тестовых файлов `TypeModuleParserTests.fs`,
  `LayoutModuleParserTests.fs`). Сверх записи оригинала: `ClauseKind` имеет типизированные
  `ScopeClause of scope: LayoutScopeSyntax` и `DefaultPortClause of direction: PortDirection *
  portName: string`, а также `UseProviderClause` и `UsePresetClause`; в дереве есть
  `ImportDeclaration`, `CardReference`, `EndBlock`, `BlankLine`. Узлы покрыты тестами
  (см. code_correspondence).
language: ru-RU
tags: [dashspec, adr, syntax]

dod:
  domain: language
  object: syntax
  decision: unified-graph-pipeline-and-typed-ast

boundaries:
  why: >-
    По архитектуре языка (presentation/card/fold-chrome,
    data/dataflow/unified-graph-flow-and-routing) конвейер DashSpec задуман как единый графовый
    пайплайн: текст → парс в синтаксическое дерево / граф концептов → работа компилятора и редактора
    с графом → проекция графа обратно в текст. Исторически в коде образовались две параллельные
    трубы. Поверхностное дерево и `DashSpecConceptGraph` знали только блоки дашборда (`card`,
    `section`, `page`, `phase`, `group`): блоки модульных юнитов (`type`, `source`, `transformer`,
    `ports`, `transform use`, `palette`, `tooltip`, `host`, `surfaces`, `defaults`) попадали в `Other`
    или классифицировались как `Content`, а всё содержимое блоков складывалось в безликий узел
    `DashSpecAstNode.Line { Tokens }` без семантики членов. Поэтому императивные парсеры модулей не
    читали `ParseTree`, а создавали второй `TokenReader` по сырой строке и заново разбирали текст
    циклами `while not reader.IsEof`.
  when: >-
    Применяется к парсу и проекции модульных юнитов (type, source / dashflow, layout, presentation,
    transform) и к генерации / структурному редактированию спек. Узел `Line` остаётся для
    комментариев (trivia) и синтаксически незавершённых строк при живом редактировании в Studio
    (graceful recovery).
  where:
    include:
      - src/DashSpec.Modeling.Parse/Syntax/**
      - src/DashSpec.Modeling.Parse/Formatting/BlockSurfaceLineClassifier.fs
      - src/DashSpec.Modeling.Parse/UnitGrammar.fs
      - src/DashSpec.Modeling.Parse/Types/TypeProjector.fs
      - src/DashSpec.Modeling.Parse/DataFlow/DataFlowProjector.fs
      - src/DashSpec.Modeling.Parse/Layout/LayoutProjector.fs
      - src/DashSpec.Modeling.Parse/Document/UnitProjector.fs
      - src/DashSpec.CodeCenter/DashSpecConceptGraphBuilder.fs
      - tests/DashSpec.Modeling.Parse.Tests/TypeModuleParserTests.fs
      - tests/DashSpec.Modeling.Parse.Tests/FlowSurfaceSyntaxTests.fs
      - tests/DashSpec.Modeling.Parse.Tests/DiagramBlockTests.fs
      - tests/DashSpec.Modeling.Parse.Tests/ModuleHeaderParserTests.fs
      - tests/DashSpec.Modeling.Parse.Tests/CommentTriviaTests.fs
    exclude: []

decision:
  what: >-
    Полный словарь блочных контейнеров во всех видах модулей: `DashSpecBlockKeyword`,
    `DashSpecKeywords` и `BlockSurfaceLineClassifier` включают все блочные конструкции языка как
    первоклассные кейсы (`Type`, `Source`, `Transformer`, `Ports`, `Transform`, `Series`, `Palette`,
    `Tooltip`, `Host`, `Surfaces`, `Defaults` и остальные блоки языка — полный перечень в
    `Syntax/DashSpecBlockKeyword.fs`), а узел `BlockDeclarationSyntax` несёт типизированную
    метаинформацию заголовка (`TypeAnnotation`, `Origin`). Вместо универсальной свалки `Line` для
    валидных конструкций — типизированные узлы членов `DashSpecAstNode` и соответствующие им
    `DashSpecConceptKind` в `DashSpecConceptGraph`: `TypeFieldDeclaration`, `PropertyAssignment`
    (одно присваивание `key = value` на строку), `ClauseDeclaration` с позиционным `ClauseKind`,
    `PortDeclaration`, `FlowLinkDeclaration`, `GridRowDeclaration`, `TableRowDeclaration`,
    `ImportDeclaration`, `CardReference`; `Line` остаётся для комментариев и незавершённых строк.
    Единый конвейер — парс → граф → семантический
    IR / мутация → печать: модульные компиляторы читают готовые типизированные узлы из дерева
    (`DashSpecSurfaceSyntax.parse`) без пересборки токенов и без `substring` по `Span`; генерация и
    структурное редактирование (`dsc generate types`, `DashSpecAstPrinter`) работают по загруженному
    в память AST, без склейки строк и без повторного чтения файлов с диска.
  trade_off: >-
    За однозначность строчной грамматики, форматтера и AST принято правило языка: одно присваивание
    `key = value` на строку — несколько присваиваний в строке стали ошибкой.

alternatives: []

invariants:
  - id: typed-ast.all-block-containers-first-class
    rule: >-
      Все блочные конструкции языка — первоклассные кейсы словаря блоков и классификатора строк;
      блок модульного юнита не попадает в `Other` / `Content`.
    enforcement: manual
  - id: typed-ast.members-are-typed-nodes
    rule: >-
      Внутри блоков — типизированные узлы членов вместо безликого `Line`; `Line` остаётся только для
      комментариев (trivia) и синтаксически незавершённых строк.
    enforcement: test
  - id: typed-ast.one-property-per-line
    rule: >-
      Одно присваивание `key = value` на строку.
    enforcement: test
  - id: typed-ast.clause-kind-is-positional
    rule: >-
      `ClauseDeclaration` несёт позиционный `ClauseKind`, без нетипизированных строковых свалок.
    enforcement: manual
  - id: typed-ast.shared-source-origin
    rule: >-
      Единое представление источника `SourceOriginSyntax` для шапки `source = Origin(…)` и
      `from view / sql / xlsx`.
    enforcement: test
  - id: typed-ast.projectors-read-tree
    rule: >-
      Модульные компиляторы читают готовые типизированные узлы из дерева, без пересборки токенов и
      без `substring` по `Span`.
    enforcement: manual
  - id: typed-ast.editing-works-on-in-memory-ast
    rule: >-
      Генерация и структурное редактирование работают по AST в памяти (`DashSpecAstPrinter`), без
      склейки строк и без повторного чтения файлов с диска.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/card/fold-chrome
    kind: complements
  - target: data/dataflow/unified-graph-flow-and-routing
    kind: complements
  - target: language/syntax/single-unit-file-type
    kind: complements
  - target: data/row-types/authored-surface-for-inferred-types
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/DashSpecBlockKeyword.fs
        member: DashSpecBlockKeyword
      role: enforces
      invariants: [typed-ast.all-block-containers-first-class]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Formatting/BlockSurfaceLineClassifier.fs
        member: BlockSurfaceLineClassifier
      role: enforces
      invariants: [typed-ast.all-block-containers-first-class]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/LanguageObjectRef.fs
        member: DashSpecModuleKind
      role: subject
      invariants: [typed-ast.all-block-containers-first-class]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/DashSpecAstNodes.fs
        member: DashSpecAstNode
      role: enforces
      invariants:
        - typed-ast.members-are-typed-nodes
        - typed-ast.clause-kind-is-positional
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/DashSpecSurfaceSyntax.fs
        member: DashSpecSurfaceSyntax.parse
      role: enforces
      invariants:
        - typed-ast.members-are-typed-nodes
        - typed-ast.one-property-per-line
        - typed-ast.shared-source-origin
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Types/TypeProjector.fs
        member: TypeProjector
      role: enforces
      invariants: [typed-ast.projectors-read-tree]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/DataFlowProjector.fs
        member: DataFlowProjector
      role: enforces
      invariants: [typed-ast.projectors-read-tree]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutProjector.fs
        member: LayoutProjector
      role: enforces
      invariants: [typed-ast.projectors-read-tree]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/DashSpecAstPrinter.fs
        member: DashSpecAstPrinter.print
      role: enforces
      invariants: [typed-ast.editing-works-on-in-memory-ast]
    - anchor:
        family: code
        file: src/DashSpec.CodeCenter/DashSpecConceptGraphBuilder.fs
        member: DashSpecConceptGraphBuilder.build
      role: enforces
      invariants: [typed-ast.members-are-typed-nodes]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/TypeModuleParserTests.fs
        member: "surface syntax parses type blocks into TypeFieldDeclaration and PropertyAssignment nodes"
      role: enforces
      invariants:
        - typed-ast.all-block-containers-first-class
        - typed-ast.members-are-typed-nodes
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/FlowSurfaceSyntaxTests.fs
        member: "ports block parses into PortDeclaration nodes and projects ParsedPorts"
      role: enforces
      invariants:
        - typed-ast.all-block-containers-first-class
        - typed-ast.members-are-typed-nodes
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/FlowSurfaceSyntaxTests.fs
        member: "source header Origin and body FromClause share SourceOriginSyntax and project without TokenReader"
      role: enforces
      invariants:
        - typed-ast.shared-source-origin
        - typed-ast.projectors-read-tree
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DiagramBlockTests.fs
        member: "a line with several assignments is an error that asks for one property per line"
      role: enforces
      invariants: [typed-ast.one-property-per-line]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/CommentTriviaTests.fs
        member: "comment-only line inside a module is kept as a trivia line"
      role: enforces
      invariants: [typed-ast.members-are-typed-nodes]
---

**Устарело:** отдельные парсеры `TypeModuleParser`, `DashflowModuleParser`, `LayoutModuleParser`, `PresentationModuleParser` и `TransformModuleParser` в коде нет — модули читает единый разбор юнита (`language/syntax/single-unit-file-type`). Действует: единый граф и типизированный AST.

## Полный словарь блочных контейнеров

`DashSpecBlockKeyword`, `DashSpecKeywords` и `BlockSurfaceLineClassifier` включают все блочные
конструкции языка как первоклассные кейсы:

- `Type` (`type <id> … end type`)
- `Source` (`source <id> [: RowType] [= Origin(…)] …`)
- `Transformer` (`transformer <id> { … }`)
- `Ports` (`ports … end ports`)
- `Transform` (`transform use <pluginId> { … }`)
- `Series` (`transform series … end series`)
- `Palette` (`palette [<id>] … end palette`)
- `Tooltip` (`tooltip [<id>] … end tooltip`)
- `Host` (`host … end host`)
- `Surfaces` (`surfaces … end surfaces`)
- `Defaults` (`defaults … end defaults`)

Сейчас: DU `DashSpecBlockKeyword` содержит и остальные блоки языка (`Card`, `Page`, `Filters`,
`Connect`, `Show`, `Flow` и др.) плюс fallback `Other of name: string` для `bindings`, `phrases`,
`command`, `hotkey`, `hotkeys` и имён видов диаграмм — полный перечень в
`src/DashSpec.Modeling.Parse/Syntax/DashSpecBlockKeyword.fs`.

Узел `BlockDeclarationSyntax` несёт типизированную метаинформацию заголовка: `TypeAnnotation:
string option` (опциональная аннотация `: RowType` на `source`) и `Origin: SourceOriginSyntax option`
(опциональный инициализатор `= Origin(…)` на `source`).

## Типизированные узлы членов внутри блоков (6 грамматических семейств)

Вместо универсальной свалки `Line` для валидных конструкций языка — типизированные узлы
`DashSpecAstNode` (и соответствующие `DashSpecConceptKind` в `DashSpecConceptGraph`):

1. **`TypeFieldDeclaration of TypeFieldSyntax`** (внутри `type <id>`): `Optional: bool`,
   `FieldType: DashType`, `FieldPath: DotSyntax`, `FieldName: string`, `Tokens: SyntaxToken[]`.
2. **`PropertyAssignment of PropertySyntax`** (одно присваивание `<key> = <value>` на строку):
   `KeyPath: DotSyntax`, `Key: string`, `Value: PropertyValueSyntax`, `ValueText: string`,
   `KeyTokens: SyntaxToken[]`, `EqualsToken: SyntaxToken`, `ValueTokens: SyntaxToken[]`,
   `Tokens: SyntaxToken[]`.
3. **`ClauseDeclaration of ClauseSyntax`** с позиционным `ClauseKind` (никаких нетипизированных
   строковых свалок `ArgsText`):
   - `NamespaceClause of name: string` (`namespace <DottedName>`)
   - `ScopeClause of scope: LayoutScopeSyntax` (`scope …`)
   - `UseProviderClause of provider: ProviderBindingSyntax` (`use provider …`)
   - `UsePresetClause of target: string` (`use <id>` — пресет или шаблон)
   - `UseClause of kind: string * target: string` (`use template <id>`, `use <вид> <id>`)
   - `FromClause of origin: SourceOriginSyntax` (`from view|sql|xlsx …` — разделяет единый
     `SourceOriginSyntax` с шапкой `source = Origin(…)`)
   - `DefaultPortClause of direction: PortDirection * portName: string` (`default input|output <port>`)
   - `DirectiveClause of keyword: string * args: string[]` (`rows`, `layout`, `catalog`, `entry`)
4. **`PortDeclaration of PortDeclarationSyntax`** (внутри `ports`): `Role: PortDeclRole`
   (`PortInput | PortOutput | PortParam`), `PortShape`, `PortName`, `ValueType`, `DefaultValue`,
   `ColumnBinding`.
5. **`FlowLinkDeclaration of FlowLinkSyntax`** (рёбра `<from> [<out>] -> [<in>] <to>`).
6. **`GridRowDeclaration` и `TableRowDeclaration`** (строки сетки `[a:2] []` и строки таблиц
   `| a | b |`).

Сейчас: в дереве также есть `ImportDeclaration` (заголовок `import <kind> from <namespace>
[as <alias>]`), `CardReference`, `EndBlock` и `BlankLine`.

Узел `DashSpecAstNode.Line` остаётся для комментариев (trivia) и синтаксически незавершённых строк
при живом редактировании в Studio (graceful recovery, как `IncompleteMemberSyntax` в Roslyn).

## Единый конвейер: парс → граф → семантический IR / мутация → печать

- Модульные компиляторы читают готовые типизированные узлы из дерева (`DashSpecSurfaceSyntax.parse`)
  без пересборки токенов (`flattenTokens` / `blockReader`) и без вырезания `substring` по `Span`.
- Генерация и структурное редактирование (`dsc generate types`, `DashSpecAstPrinter`) работают по
  загруженному в память AST (`synthesizeTypesUnit`, `mergeTypeIntoUnit`, `print`), без склейки строк
  и без повторного чтения файлов с диска.
- Один проход лексера и построения `ParseTree`; модульные парсеры проецируют доменный IR напрямую из
  типизированных узлов `DashSpecAstNode`.

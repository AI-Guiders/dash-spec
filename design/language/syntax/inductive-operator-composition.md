---
type: ADR
schema_version: 2
title: "Индуктивная композиция операторов (OperatorAtom и Operator.Composite / Circumfix) в лексере и синтаксическом дереве"
description: >-
  Любой составной оператор языка — индуктивная композиция неделимых операторных атомов: лексер
  сворачивает смежные атомы единым правилом, а токены и AST несут типизированное значение
  `Operator`.
status: accepted
implementation: >-
  Реализован в DashSpec.Modeling.Parse: алгебраические типы OperatorAtom и Operator
  (Atom | Composite | Circumfix) объявлены в Lexing/TokenKind.fs; лексер
  (Lexing/DashSpecLexer.fs, readComposedOperator) применяет OperatorAtom.tryOfChar →
  Operator.tryCompose → Operator.tryToTokenKind (.. = Dot + Dot, -> = Minus + Greater,
  --> = Minus + (Minus + Greater), [] = LBracket + RBracket); свойство `Operator: Operator option`
  есть у Token (Lexing/Token.fs) и SyntaxToken (Syntax/SyntaxToken.fs), у операторных узлов AST —
  члены Operator (Syntax/DashSpecAstNodes.fs). `Operator.format` применяется в лексере (текст
  составного токена и сообщение об ошибке), а DashSpecAstPrinter.print печатает тексты токенов
  (см. абзац «Изменено по коду» ниже). Сверх текста решения в коде есть декларативный реестр
  SubgrammarRegistry (src/DashSpec.Modeling.Core/SubgrammarRegistry.fs) и его ресурс
  stdlib/subgrammars/operators.ds (виды atom / composite / circumfix). Тест — «Inductive
  Operator.Composite composes flow arrows, range dots, and empty grid cells from OperatorAtom»
  (tests/DashSpec.Modeling.Parse.Tests/FlowSurfaceSyntaxTests.fs).
language: ru-RU
tags: [dashspec, adr, syntax]

dod:
  domain: language
  object: syntax
  decision: inductive-operator-composition

boundaries:
  why: >-
    В AST уже были первоклассные операторные структуры (`DotSyntax`, `FlowEndpointSyntax`,
    `PropertyValueSyntax`), но в лексере (`DashSpecLexer`) и токенах (`TokenKind` / `SyntaxToken`)
    составные операторы (`..`, `->`, `-->`, `[]`) распознавались разрозненными императивными
    проверками символов (`if text.[i + 1] = '.'`, `if text.[i + 1] = ']'`, цикл
    `while text.[j] = '-'`) и не имели общего алгебраического представления. Между тем любой
    составной оператор языка — индуктивная композиция неделимых операторных атомов: `->` есть
    композиция `-` и `>`; `-->` — композиция `-` и `->`; `..` — композиция `.` и `.`; `[]` —
    композиция `[` и `]`; `[ … ]`, `( … )`, `{ … }` — обрамляющие операторы `Operator.Circumfix`.
  when: >-
    Применяется к распознаванию операторов в лексере и к представлению операторов в токенах,
    синтаксическом дереве и печати AST.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Lexing/TokenKind.fs
      - src/DashSpec.Modeling.Parse/Lexing/Token.fs
      - src/DashSpec.Modeling.Parse/Lexing/DashSpecLexer.fs
      - src/DashSpec.Modeling.Parse/Syntax/SyntaxToken.fs
      - src/DashSpec.Modeling.Parse/Syntax/DashSpecAstPrinter.fs
      - src/DashSpec.Modeling.Core/SubgrammarRegistry.fs
    exclude: []

decision:
  what: >-
    В `DashSpec.Modeling.Parse.Lexing` вводятся алгебраический тип `OperatorAtom` и рекурсивный
    `Operator` (`Atom | Composite | Circumfix`). Единое правило композиции в лексере: `DashSpecLexer`
    распознаёт атомарный `OperatorAtom` через `OperatorAtom.tryOfChar` и сворачивает смежные
    операторные атомы функцией `Operator.tryCompose : Operator -> OperatorAtom -> Operator option`,
    после чего `Operator.tryToTokenKind` отображает валидный `Operator` в `TokenKind`; составные
    операторы строятся единой алгебраической композицией `Operator.Composite` без ручного разбора
    подстрок. `Operator` присутствует в `SyntaxToken` и AST: каждый операторный `SyntaxToken` несёт
    типизированное значение `Operator: Operator option`, а `Operator.format` восстанавливает текст
    оператора из операторного дерева (лексер берёт из него текст составного токена; печать AST в
    `DashSpecAstPrinter` идёт по текстам токенов).
  trade_off: ""

alternatives: []

invariants:
  - id: operator.composite-is-atom-composition
    rule: >-
      Каждый составной оператор (`..`, `->`, `-->`, `[]`) строится как `Operator.Composite` из
      атомов `OperatorAtom`; ручного разбора подстрок в лексере нет.
    enforcement: test
  - id: operator.single-compose-rule-in-lexer
    rule: >-
      Лексер распознаёт атом через `OperatorAtom.tryOfChar`, сворачивает смежные атомы функцией
      `Operator.tryCompose` и отображает результат в `TokenKind` через `Operator.tryToTokenKind`.
    enforcement: test
  - id: operator.typed-value-on-tokens
    rule: >-
      Каждый операторный `SyntaxToken` несёт `Operator: Operator option`; `Operator.format`
      восстанавливает текст оператора из операторного дерева (лексер берёт из него текст
      составного токена).
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/syntax/unified-graph-pipeline-and-typed-ast
    kind: complements
  - target: language/construct/pluggable-compiler-microkernel-and-value-types
    kind: extends
  - target: language/construct/hierarchy-three-tiers
    kind: complements
  - target: language/syntax/typed-clause-and-block-keywords
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Lexing/TokenKind.fs
        member: Operator.tryCompose
      role: enforces
      invariants: [operator.single-compose-rule-in-lexer]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Lexing/TokenKind.fs
        member: Operator.tryToTokenKind
      role: enforces
      invariants: [operator.single-compose-rule-in-lexer]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Lexing/TokenKind.fs
        member: Operator.format
      role: enforces
      invariants: [operator.typed-value-on-tokens]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Lexing/DashSpecLexer.fs
        member: DashSpecLexer
      role: enforces
      invariants: [operator.single-compose-rule-in-lexer]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Lexing/Token.fs
        member: Token.Operator
      role: enforces
      invariants: [operator.typed-value-on-tokens]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/SyntaxToken.fs
        member: SyntaxToken.Operator
      role: enforces
      invariants: [operator.typed-value-on-tokens]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/DashSpecAstPrinter.fs
        member: DashSpecAstPrinter
      role: subject
      invariants: [operator.typed-value-on-tokens]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/FlowSurfaceSyntaxTests.fs
        member: Inductive Operator.Composite composes flow arrows, range dots, and empty grid cells from OperatorAtom
      role: enforces
      invariants:
        - operator.composite-is-atom-composition
        - operator.single-compose-rule-in-lexer
---

## Типы (`DashSpec.Modeling.Parse.Lexing`)

```fsharp
[<RequireQualifiedAccess>]
type OperatorAtom =
    | At | Bang | Eq | Dot | Slash | Comma | Colon | Minus | Greater
    | LBrace | RBrace | LBracket | RBracket | LParen | RParen

[<RequireQualifiedAccess>]
type Operator =
    | Atom of OperatorAtom
    | Composite of left: Operator * right: Operator
    | Circumfix of openOp: Operator * closeOp: Operator
```

## Примеры композиции

| Оператор | Композиция |
|----------|------------|
| `->` | `Operator.Composite(Atom Minus, Atom Greater)` |
| `-->` | `Operator.Composite(Atom Minus, Composite(Atom Minus, Atom Greater))` |
| `..` | `Operator.Composite(Atom Dot, Atom Dot)` |
| `[]` | `Operator.Composite(Atom LBracket, Atom RBracket)` |
| `[ … ]`, `( … )`, `{ … }` | обрамляющие операторы `Operator.Circumfix` |

**Изменено по коду (отдельного решения нет).** Было: `Operator.format` сериализует операторное
дерево обратно в текст на границе печати (`DashSpecAstPrinter`). Стало: `Operator.format`
применяет лексер — текст составного токена `Value` и сообщение «Unexpected operator» в
`readComposedOperator` (`src/DashSpec.Modeling.Parse/Lexing/DashSpecLexer.fs`); печать AST
`DashSpecAstPrinter.print` (`src/DashSpec.Modeling.Parse/Syntax/DashSpecAstPrinter.fs`) идёт по
текстам токенов `SyntaxToken.Text` и `Operator.format` не вызывает.

## Манифест операторов

В коде есть декларативный реестр операторов `SubgrammarRegistry`
(`src/DashSpec.Modeling.Core/SubgrammarRegistry.fs`), читающий встроенный ресурс
`stdlib/subgrammars/operators.ds`: id, синтаксис, композиция, вид (`atom` / `composite` /
`circumfix`) и области действия. В решении манифест не упоминался.

Полная симметрия между `DashSpec.Modeling.Parse` и обобщённым ядром `LanguageWorkbench.Modeling.Parse`
(`GUIDERS-FSHARP-ADR-0011` — решение репозитория платформы Guiders).

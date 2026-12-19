---
type: ADR
schema_version: 2
title: "Authored surface для выведенных типов — эмит через AST, статус не различается"
description: >-
  Выведенные типы строк эмитируются в обычный types-юнит через AST-принтер и после первой эмиссии
  становятся авторскими: система типов не различает сгенерированное и рукописное.
status: accepted
implementation: >-
  Реализовано: `DashSpecAstPrinter` (`synthesizeTypesUnit`, `mergeTypeIntoUnit`, `print`) в
  src/DashSpec.Modeling.Parse/Syntax/DashSpecAstPrinter.fs; команда
  `dsc generate types <corpus-dir> [--namespace <ns>]` (ключ `--module <id>` разбирается, но
  в usage не показан; id по умолчанию `inferred_types`) — src/DashSpec.Cli/Program.cs →
  `TypedRowsCompiler.GenerateTypesUnit`
  (src/DashSpec.Execution.Compilation/TypedRows/TypedRowsCompiler.cs): существующий тип
  обновляется в том types-юните, где он объявлен (поиск по имени), новый идёт в
  `types/<name>.ds` относительно корня проекта (`*.dsproj`), пространство имён по умолчанию —
  `<root_namespace>.Types`; закон round-trip при записи проверяет
  `TypedRowsCompiler.FlushTypesUnitAst`. `baseNameForEffect` — в модуле `TypeInference`
  (src/DashSpec.Modeling.Parse/DataFlow/TypeInference.fs). Тесты: «AST printer synthesizes,
  merges member changes in place, and round-trips»
  (tests/DashSpec.Modeling.Parse.Tests/TypeInferenceTests.fs) и
  `GenerateTypesUnit_updates_existing_type_in_place_regardless_of_file_location`
  (tests/DashSpec.Execution.Compilation.Tests/ManagedViewsEmitterTests.cs). Файл
  samples/ai-landscape/types/ai_landscape.types.ds есть; что он получен командой, по дереву не
  проверить, сквозной прогон на корпусе тестом не закрыт. Не внедрено: шаг 1 матчинга (графовая
  привязка «узел ↔ блок») отдельным механизмом не найден; шаг 2 (структурный двойник) выполняется
  при выводе типов — в `applyStep` и `resolveCompositeSources` модуля `TypeInference` через
  `TypeCatalog.rowTypesStructurallyEqual`; шаг 3 — поиск по имени в `GenerateTypesUnit`;
  `DashSpecAstPrinter.roundTripHolds` определён, но вызовов в src и tests нет. Отличия от
  исходной формулировки — абзац «Изменено по коду (отдельного решения нет)» в разделе
  «Регенерация».
language: ru-RU
tags: [dashspec, adr, row-types, type-inference, ast]

dod:
  domain: data
  object: row-types
  decision: authored-surface-for-inferred-types

boundaries:
  why: >-
    Вывод типов портов (`data/transform/port-type-inference`) дал синтезированные типы
    (`ModelByReleasedRow`, join-merge `ModelJoinOrgRow`), которые живут только в IR —
    `DashflowModule.InferredRowTypes` и manifest managed views. Автор не видит их как типы языка:
    чтобы носить человеческое имя (вместо безликих коллизионных суффиксов), он вынужден
    транскрибировать поля руками. При этом для обратного направления уже есть всё, кроме принтера:
    AST (`DashSpec.Modeling.Parse.Syntax`) — Roslyn-style typed tree, токены несут текст
    (`SyntaxToken.Text`), блоки и линии — surface-гранулярность; `DashSpecConceptGraph` +
    `DashSpecSerializeRules` (CodeCenter) — граф концептов из AST и сериализационные правила с
    round-trip законом; правило предпочтения двойника — рукописный structural twin каталога
    предпочитается синтезу, mismatch — compile error. Чего нет: проекции AST → text (оба
    сериализатора работают text → text: `serializePreserve` возвращает исходник, `serializeFormat`
    гоняет `DashSpecBlockFormatter` по тексту) и синтеза IR → AST для types-юнитов.
  when: >-
    Применяется к выведенным типам, которые нужно показать автору как типы языка. Не входит в
    решение: маркер `type X: Generated` и provenance-якорки в языке, auto-overwrite файла после
    эмиссии.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Syntax/DashSpecAstPrinter.fs
      - src/DashSpec.Execution.Compilation/TypedRows/TypedRowsCompiler.cs
      - src/DashSpec.Cli/Program.cs
      - src/DashSpec.Modeling.Parse/DataFlow/TypeInference.fs
      - tests/DashSpec.Modeling.Parse.Tests/TypeInferenceTests.fs
      - tests/DashSpec.Execution.Compilation.Tests/ManagedViewsEmitterTests.cs
    exclude: []

decision:
  what: >-
    Система типов **не различает** generated/authoring: компилятор предпочитает авторский тип по
    структурному равенству — этого достаточно. Эмит создаёт types-юнит; после первой эмиссии файл
    авторский: переименования, порядок блоков, комментарии принадлежат автору; в языке не
    появляется ни маркера `type X: Generated`, ни provenance-якорей. Эмит — AST-поддерево, а не
    текст: `RowTypeDef` (IR) → синтез AST-узлов types-юнита → AstPrinter → текст. Принтер
    однозначен по построению (токены несут текст), canonical layout — существующий
    `DashSpecBlockFormatter`, инвариант — round-trip закон. Синтезатор строит types-юнит с блоками
    `type <Name> … end type`, полями с опциональностью и типами из `RowFieldDef`;
    квалифицированные имена (`r.name`) отдельной обработки не требуют. Регенерация — сопоставление
    кандидата из IR с блоками существующего файла в три шага (таблица ниже), все — из .ds-графа,
    без маркеров, с точечным CRUD членов. Ни один шаг не совпал — новый блок добавляется под
    выведенным именем; блок, который ни от чего не зависит и не матчится ни одним шагом,
    остаётся как есть; если он ещё аннотирован портом — штатная compile-диагностика mismatch. Циклов
    нет: emitted-файл участвует в compile как обычный types-юнит через импорты. Имена — без
    коллизионной арифметики: `baseNameForEffect` для Projection учитывает by-колонку
    (`Model + domain → ModelByDomainRow`), суффиксы `2/3` остаются последним рубежом.
  trade_off: >-
    AstPrinter — новая поверхность: любая новая синтаксическая конструкция обязана печататься
    (стоимость растёт с языком); до реализации принтера допустимо печатать по токенам только
    types-юнитов. Rename + shape-change одновременно даёт дублирующий блок — автор разрешает
    вручную, генератор не угадывает.

alternatives:
  - id: structural-twin-matching-only
    option: >-
      Сопоставление кандидата с блоками файла только по структурному равенству (наивный двойник).
    why: >-
      Не работает для CRUD членов: при совпадении структуры 1-в-1 дельта полей пуста — нечего
      патчить, а после изменения состава полей переименованный автором тип перестаёт быть
      структурно идентичным кандидату — матчинг падает в «двойника нет» и плодит дубликат рядом с
      авторским блоком.

invariants:
  - id: authored-types.no-generated-status
    rule: >-
      Система типов не различает generated/authoring; в языке нет маркера `type X: Generated` и
      provenance-якорей.
    enforcement: manual
  - id: authored-types.emit-through-ast
    rule: >-
      Эмит идёт по цепочке `RowTypeDef` (IR) → синтез AST-узлов types-юнита → AstPrinter → текст;
      компилятор с текстом не работает.
    enforcement: manual
  - id: authored-types.printer-round-trip
    rule: >-
      Round-trip закон: распечатанное дерево обязано репарситься в эквивалентный outline, иначе это
      баг принтера.
    enforcement: test
  - id: authored-types.merge-never-overwrites
    rule: >-
      Файл после эмиссии правится только merge-дельтой членов; auto-overwrite нет.
    enforcement: test
  - id: authored-types.match-in-three-steps
    rule: >-
      Сопоставление кандидата с блоками файла идёт в три шага — графовая привязка, структурный
      двойник, выведенное имя; ни один не совпал — новый блок под выведенным именем.
    enforcement: manual
  - id: authored-types.names-by-by-column
    rule: >-
      `baseNameForEffect` для Projection учитывает by-колонку (`Model + domain → ModelByDomainRow`);
      суффиксы `2/3` — последний рубеж, а не норма именования.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/transform/port-type-inference
    kind: extends

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/DashSpecAstPrinter.fs
        member: DashSpecAstPrinter.synthesizeTypesUnit
      role: enforces
      invariants: [authored-types.emit-through-ast]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/DashSpecAstPrinter.fs
        member: DashSpecAstPrinter.mergeTypeIntoUnit
      role: enforces
      invariants: [authored-types.merge-never-overwrites]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/DashSpecAstPrinter.fs
        member: DashSpecAstPrinter.roundTripHolds
      role: enforces
      invariants: [authored-types.printer-round-trip]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/TypedRows/TypedRowsCompiler.cs
        member: TypedRowsCompiler.GenerateTypesUnit
      role: enforces
      invariants:
        - authored-types.merge-never-overwrites
        - authored-types.match-in-three-steps
    - anchor:
        family: code
        file: src/DashSpec.Cli/Program.cs
        member: Generate
      role: subject
      invariants: [authored-types.emit-through-ast]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/TypeInference.fs
        member: TypeInference.baseNameForEffect
      role: enforces
      invariants: [authored-types.names-by-by-column]
    - anchor:
        family: code
        file: src/DashSpec.CodeCenter/DashSpecSerializeRules.fs
        member: DashSpecSerializeRules.serializePreserve
      role: subject
      invariants: [authored-types.emit-through-ast]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Formatting/DashSpecBlockFormatter.fs
        member: DashSpecBlockFormatter
      role: subject
      invariants: [authored-types.emit-through-ast]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/TypeInferenceTests.fs
        member: AST printer synthesizes, merges member changes in place, and round-trips
      role: enforces
      invariants:
        - authored-types.printer-round-trip
        - authored-types.merge-never-overwrites
---

## Пайплайн эмита

```text
RowTypeDef (IR)  →  синтез AST-узлов types-юнита  →  AstPrinter  →  текст
```

## Регенерация — матчинг в три шага, точечный CRUD членов

| Шаг | Критерий | Действие |
|---|---|---|
| 1. Графовая привязка | порт цепочки (`output rows: DomainStatRow`) или карточка, читающая этот узел flow, уже ссылается на тип — связка «узел ↔ блок» известна из AST | точечный CRUD членов блока на месте: поля добавляются/удаляются, авторское имя и комментарии сохраняются |
| 2. Структурный двойник | структура кандидата совпала 1-в-1 с существующим блоком — автор переименовал тип, поля ещё не менялись | авторский блок переиспользуется (дельта полей = 0, дубликат не рождается) |
| 3. Выведенное имя | автор тип не переименовывал, но поменял поля во flow | блок `type ModelByDomainRow` находится по имени и патчится на членах |

**Изменено по коду (отдельного решения нет).** Было: матчинг в три шага — графовая привязка «узел ↔
блок» (шаг 1), структурный двойник (шаг 2), поиск по выведенному имени (шаг 3). Стало: шаг 1 отдельным
механизмом в коде не найден; шаг 2 выполняется при выводе типов — структурно равный рукописный или уже
синтезированный тип переиспользуется вместо нового имени (`TypeInference.applyStep`,
`TypeInference.resolveCompositeSources`, `TypeCatalog.rowTypesStructurallyEqual`); шаг 3 — поиск по
имени в `TypedRowsCompiler.GenerateTypesUnit`: существующий тип обновляется в том types-юните, где он
объявлен, новый идёт в `types/<name>.ds`.

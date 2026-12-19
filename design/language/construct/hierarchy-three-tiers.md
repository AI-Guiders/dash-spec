---
type: ADR
schema_version: 2
title: "Иерархия конструктов — три уровня (ObjectConstruct → CollectionConstruct → MatrixConstruct) с единственными точками входа"
description: >-
  Многоформенность языка раскладывается в три уровня — атрибуты объекта, набор однотипных объектов,
  плоскость слотов, — и каждый уровень имеет ровно одну точку входа; уровень N строится только
  поверх уровня N−1.
status: accepted
implementation: >-
  Реализовано. Уровень 1 — `Construct.normalizeObjectTableCells` (src/DashSpec.Modeling.Parse/Construct.fs);
  потребители делегируют ему: `Construct.fromAstBlock`, `BlockGrammar.applySchemaTableRows`,
  `PropertyBlockParser.projectPropertiesFromAst`. Уровень 2 — `Construct.Declaration<'Row>` и входы
  `Construct.apply` / `projectAst` / `projectAstWithLines` / `applyTableRows` / `createTableConsumer`;
  четыре формы `TableForm | BlockForm | DottedForm | LineForm`. Уровень 3 — AST-проекция доски, сетки и
  строк таблицы в `LayoutProjector` (`projectBoardFromAst`, `projectGridFromAst`,
  `projectTableRowsToLayoutRows`, `expandCardRoleTokens`;
  src/DashSpec.Modeling.Parse/Layout/LayoutProjector.fs), `LayoutBoardEntry`
  (src/DashSpec.Modeling.Parse/Layout/LayoutTypes.fs), `Slot` / `SlotContainer`
  (src/DashSpec.Modeling.Parse/Layout/SlotPlane.fs) и `SlotPlaneBuilder.Build`
  (src/DashSpec.Execution.Runtime/SlotPlaneBuilder.cs); отдельных потоковых парсеров раскладок в
  дереве нет. Строчную поверхность типа строки в `projectAstWithLines` передаёт `TypeProjector`
  (src/DashSpec.Modeling.Parse/Types/TypeProjector.fs). Тесты: пять поверхностей раскладки,
  табличная запись блока свойств и разворот `@filters` / `@primary` —
  `SlotPlaneBuilderTests.Layout_supports_all_five_universal_surface_forms_and_named_card_presets_with_role_tokens`;
  строки доски в скобках — `LayoutProjectorTests` (tests/DashSpec.Modeling.Parse.Tests/LayoutModuleParserTests.fs);
  формы конструкта `commands` (таблица в импортированном юните, блок) — `CommandAliasesParserTests`;
  dotted-формы в теле этого теста нет. Тестов, которые ссылаются на `Construct` напрямую, в `tests` нет.
language: ru-RU
tags: [dashspec, adr, construct]

dod:
  domain: language
  object: construct
  decision: hierarchy-three-tiers

boundaries:
  why: >-
    Многоформенность табличных конструктов (`ConstructForm`: `TableForm | BlockForm | LineForm |
    DottedForm`) введена решением language/construct/multi-form-constructs, парсеры переведены на
    типизированное AST (language/syntax/unified-graph-pipeline-and-typed-ast), `UnitGrammar` и
    `ConstructForm` стали контейнерной грамматикой
    (language/construct/pluggable-compiler-microkernel-and-value-types). После этого одна и та же
    идея «объект можно записать несколькими поверхностями» стала независимо появляться в разных
    местах. Свойства блока (`diagram`, `presentation`, `legend`, `inspect`, `limits`, `chrome`,
    `place`): `PropertyBlockParser` и `BlockGrammar` принимали только `key = value`, табличную запись
    добавляли отдельным кодом. Поля типа строки (`type <Name>`): три раздельные ветки создания
    `RowFieldDef`, каждая со своим разбором `optional`/`type`/`format`/`label`. Раскладки (`module
    layout`, `card … layout`, `wide`/`mid`/`narrow`, `group`/`nest`, `vstack`/`hstack`): пять
    эквивалентных поверхностей (скобочные строки, pipe-таблица, голые строки-слоты, `key = value` со
    списком, инлайн-стеки через `:`), из-за чего правила реализовывались дважды — в AST-проекции и в
    потоковом парсере. Каждое новое место заводило свой нормализатор — тот класс дублирования, который
    для юнитов уже убран: две реализации одного правила расходятся молча, потому что тесты покрывают
    одну из них.
  when: >-
    Применяется к любому месту языка, где объект или набор объектов записывается несколькими
    поверхностями: свойства блока, поля типа строки, декларации конструкта, раскладки слотов. Уровень
    N строится только поверх уровня N−1; пересекаться уровням запрещено.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Construct.fs
      - src/DashSpec.Modeling.Parse/BlockGrammar.fs
      - src/DashSpec.Modeling.Parse/PropertyBlockParser.fs
      - src/DashSpec.Modeling.Parse/Layout/LayoutProjector.fs
      - src/DashSpec.Modeling.Parse/Layout/LayoutTypes.fs
      - src/DashSpec.Modeling.Parse/Layout/SlotPlane.fs
      - src/DashSpec.Modeling.Parse/Types/TypeProjector.fs
      - src/DashSpec.Execution.Runtime/SlotPlaneBuilder.cs
      - tests/DashSpec.Core.Tests/CommandAliasesParserTests.cs
      - tests/DashSpec.Core.Tests/SlotPlaneBuilderTests.cs
      - tests/DashSpec.Modeling.Parse.Tests/LayoutModuleParserTests.fs
    exclude: []

decision:
  what: >-
    Многоформенность языка раскладывается в три уровня, и каждый уровень имеет ровно одну точку
    входа. Уровень 3, `MatrixConstruct`, — рекурсивная 2D-плоскость слотов `Rows × Columns`: ячейка —
    имя слота с весом (`name:4`) или пустая (`[]`), вложенная плоскость выражается данными (`Slot.Inner
    : SlotContainer option`); вход — AST-проекция доски (`LayoutProjector`) и `SlotPlaneBuilder`.
    Уровень 2, `CollectionConstruct<'Row>`, — набор однотипных объектов: один `Declaration<'Row>`
    (`Name`, `Vocabulary`, `CellsToRow`, `ConstructRow`) описывает конструкт, все поверхности
    (`TableForm | BlockForm | DottedForm | LineForm`) нормализуются в карту атрибутов и проходят
    `UsedVocabulary → CellsToRow → ConstructRow`; вход — `Construct.Declaration<'Row>` с
    `Construct.apply` / `projectAst` / `projectAstWithLines` / `applyTableRows`. Уровень 1,
    `ObjectConstruct`, — атрибуты одного объекта: единственный нормализатор «таблица одной записи →
    список пар `key * value`» с вертикальной и горизонтальной раскладкой
    (`Construct.normalizeObjectTableCells`); потребители уровня 1 делегируют, а не повторяют разбор.
    Плагин может принести свой юнит или конструкт, объявив `Declaration<'Row>`, и автоматически
    получить все поверхности, которые ядро уже умеет.
  trade_off: >-
    Лишний слой нормализации на горячем пути парсинга (несколько лишних списков пар на блок);
    измеренной проблемы нет, профиль не снимался. Уровень 2 не умеет сам угадывать смысл ячеек:
    `CellsToRow` доменный, поэтому новая форма поверхности требует, чтобы домен выразил её в словаре
    `Vocabulary`.

alternatives: []

invariants:
  - id: construct-tiers.declaration-not-surface-parser
    rule: >-
      Новый многоформенный конструкт добавляет `Declaration<'Row>`, а не новый парсер поверхности;
      все его формы нормализуются в одну карту атрибутов.
    enforcement: test
  - id: construct-tiers.property-table-for-free
    rule: >-
      Новый блок свойств получает табличную запись бесплатно через `SchemaProperties` и уровень 1;
      отдельный код разбора таблицы в блоке — дефект.
    enforcement: test
  - id: construct-tiers.single-layout-normalizer
    rule: >-
      Новая раскладка описывается через `LayoutBoardEntry` / `SlotContainer`; второй параллельный
      парсер раскладок — дефект.
    enforcement: test
  - id: construct-tiers.shared-normalization
    rule: >-
      Одна и та же поверхность не даёт разных результатов в разных местах: нормализация уровней
      1–3 общая, доменными остаются только `CellsToRow` / `ConstructRow` и имена слотов; неизвестный
      ключ — `DashSpecUnknownPropertyException` из одной проверки `Vocabulary`, а не из каждой ветки.
    enforcement: manual
  - id: construct-tiers.role-tokens-expanded-at-entry
    rule: >-
      Роль (`@filters`, `@primary`) существует только на входе уровня 3 и не протекает в
      `SlotPlane`.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/construct/multi-form-constructs
    kind: complements
  - target: language/syntax/unified-graph-pipeline-and-typed-ast
    kind: complements
  - target: language/construct/pluggable-compiler-microkernel-and-value-types
    kind: complements
  - target: presentation/layout/assembled-slot-plane
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Construct.fs
        member: Construct.normalizeObjectTableCells
      role: enforces
      invariants:
        - construct-tiers.shared-normalization
        - construct-tiers.property-table-for-free
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Construct.fs
        member: Construct.projectAstWithLines
      role: enforces
      invariants: [construct-tiers.declaration-not-surface-parser]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/BlockGrammar.fs
        member: BlockGrammar.applySchemaTableRows
      role: enforces
      invariants: [construct-tiers.property-table-for-free]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/PropertyBlockParser.fs
        member: PropertyBlockParser.projectPropertiesFromAst
      role: enforces
      invariants: [construct-tiers.property-table-for-free]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutProjector.fs
        member: LayoutProjector.projectBoardFromAst
      role: enforces
      invariants: [construct-tiers.single-layout-normalizer]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutProjector.fs
        member: LayoutProjector.expandCardRoleTokens
      role: enforces
      invariants: [construct-tiers.role-tokens-expanded-at-entry]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/SlotPlaneBuilder.cs
        member: SlotPlaneBuilder.Build
      role: enforces
      invariants:
        - construct-tiers.single-layout-normalizer
        - construct-tiers.role-tokens-expanded-at-entry
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/LayoutModuleParserTests.fs
        member: LayoutProjectorTests
      role: enforces
      invariants: [construct-tiers.single-layout-normalizer]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CommandAliasesParserTests.cs
        member: Parse_commands_block_supports_table_block_dotted_and_imported_commands_unit
      role: enforces
      invariants: [construct-tiers.declaration-not-surface-parser]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SlotPlaneBuilderTests.cs
        member: Layout_supports_all_five_universal_surface_forms_and_named_card_presets_with_role_tokens
      role: enforces
      invariants:
        - construct-tiers.single-layout-normalizer
        - construct-tiers.property-table-for-free
        - construct-tiers.role-tokens-expanded-at-entry
---

## Три уровня

```text
Tier 3  MatrixConstruct   — рекурсивная 2D-плоскость слотов
        Rows × Columns, ячейка = имя слота [:вес] | [] (пустая ячейка)
        Slot.Inner : SlotContainer option — вложенная плоскость
        вход: LayoutProjector (AST-проекция board) / SlotPlaneBuilder

Tier 2  CollectionConstruct<'Row> — набор однотипных объектов
        вход: Construct.Declaration<'Row> + Construct.apply / projectAst / projectAstWithLines / applyTableRows
        формы: TableForm | BlockForm | DottedForm | LineForm

Tier 1  ObjectConstruct — атрибуты одного объекта
        вход: Construct.normalizeObjectTableCells
        формы: key = value; таблица | key | value | (вертикальная); таблица | k1 | k2 | / | v1 | v2 | (горизонтальная запись)
```

## Уровень 1 — `ObjectConstruct`

Единственный нормализатор «таблица одной записи → список пар `key * value`». Распознаёт две
раскладки таблицы:

- **вертикальная** — шапка `| key | value |` (в первой колонке `key` / `property` / `prop` / `name` /
  `field`, во второй `value` / `val`), далее по паре на строку;
- **горизонтальная** — ровно две строки, где первая — имена ключей, вторая — значения; шапка
  распознаётся либо по длине больше 2, либо по тому, что все ячейки первой строки входят в известный
  словарь ключей (`isKnownKey`).

Строки без распознанной шапки читаются как вертикальная таблица: каждая строка из не менее чем двух
ячеек даёт пару (первая ячейка, вторая ячейка).

Потребители уровня 1 делегируют, а не повторяют разбор: `Construct.fromAstBlock`,
`BlockGrammar.applySchemaTableRows`, `PropertyBlockParser.projectPropertiesFromAst`.

## Уровень 2 — `CollectionConstruct<'Row>`

Все поверхности нормализуются в карту атрибутов:

- `TableForm` — многострочная таблица; каждая строка превращается в карту уровня 1;
- `BlockForm` — дочерние блоки `<kind> <id> … end <kind>`; тело каждого блока читается уровнем 1,
  поэтому внутри блока одинаково работают и `key = value`, и таблица;
- `DottedForm` — `<id>.<prop> = <value>`, группировка по `<id>`;
- `LineForm` — позиционные строки (`TypeFieldDeclaration`, `PortDeclaration`,
  `name = optional type`), нормализуемые в ту же карту.

Точки входа: `Construct.apply`, `Construct.projectAst`, `Construct.projectAstWithLines` (с
необязательным проектором строчной формы), `Construct.applyTableRows`,
`Construct.createTableConsumer`.

`projectAstWithLines` существует затем, чтобы доменный парсер мог добавить свою строчную поверхность
без заведения второй ветки разбора: парсер типа строки (`TypeProjector`) передаёт туда один
`tryProjectFieldLine`, а не три `match`-ветки.

## Уровень 3 — `MatrixConstruct`

Плоскость слотов рекурсивна: контейнер `Rows × Columns`, ячейка — либо имя слота с весом (`name:4`),
либо пустая (`[]`), либо ссылка на вложенный контейнер. Пять поверхностей записи нормализуются в одни
и те же `LayoutBoardEntry` до того, как их увидит сборщик:

`[ a b ]` · `| a | b |` · голые строки `a b` · `hstack = [ a, b ]` / `vstack = [ c ]` · `hstack: a b`

Рекурсия выражается данными, а не кодом: `Slot.Inner : SlotContainer option`;
`vstack`/`hstack`/`group`/`nest`/`wide`/`mid`/`narrow` — синтаксис, а не отдельные рантайм-примитивы.

Ролевые токены (`@filters`, `@primary`) — тоже уровень 3: они разворачиваются в конкретные имена
слотов до раскладки (`LayoutProjector.expandCardRoleTokens`), поэтому дальше по конвейеру роль уже
не встречается.

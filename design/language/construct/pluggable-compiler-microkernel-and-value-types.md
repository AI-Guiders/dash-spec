---
type: ADR
schema_version: 2
title: "Плагинное микроядро компилятора, единая контейнерная грамматика (UnitGrammar / ConstructForm), доменные ValueTypes и самодостаточные правила"
description: >-
  Ядро компилятора фиксирует только универсальный каркас языка, а виды юнитов, формы
  конструктов, типизированные значения и правила оформления вынесены в открытые реестры и
  манифесты, подключаемые вертикалями и плагинами.
status: accepted
implementation: >-
  По оригиналу реализовано: UnitGrammar (ContainerView + UnitEnvelope), UnitProjector (открытый
  реестр UnitPluginDescriptor) + stdlib/units/units.ds, ConstructForm (TableForm | BlockForm |
  DottedForm | LineForm) + TableRowKind + BlockGrammar.TableConstruct, индуктивный DotSyntax,
  FlowEndpointSyntax (FlowEndpointTarget + PortSelectorSyntax), PropertyValueSyntax с
  валидированными ValueTypes (HexColorValue, TimeShiftValue, IanaZoneValue, RelativeDayValue,
  DateBoundValue, DateRangeValue), многострочные списки [ … ], самодостаточный
  DashSpecRuleDescriptor со специфичными классами исключений + stdlib/rules/rules.ds + плагинные
  чекеры (AddRuleChecker, AddUnitKind), удалены 8 мёртвых *ParseBridge.cs и UnitSource.blankHeader.
  Проверено при переезде: перечисленное найдено в src/DashSpec.Modeling.Parse и
  src/DashSpec.Modeling.Core, файлов *ParseBridge.cs в дереве нет. Расхождения: метода
  `AddUnitKind` в `IDashSpecContributorRegistry` нет — интерфейс реестра содержит только
  `EmbeddedUnits`; `UnitSource.blankHeader` всё ещё определён
  (src/DashSpec.Modeling.Parse/Document/UnitSource.fs), вызовов в src не найдено;
  `TableRowKind` объявлен в Syntax/TableSyntaxTypes.fs.
language: ru-RU
tags: [dashspec, adr, language, compiler, microkernel, ast, unit-grammar, value-types, rules]

dod:
  domain: language
  object: construct
  decision: pluggable-compiler-microkernel-and-value-types

boundaries:
  why: >-
    После перевода компилятора на единое синтаксическое дерево
    (`language/syntax/unified-graph-pipeline-and-typed-ast`) в архитектуре оставались четыре
    рудимента до-AST эпохи. 1) Разделение «грамматики модулей» и «грамматики блоков» и зоопарк
    `*ModuleParser`: модули верхнего уровня (`module <kind> <id>`) и вложенные блоки
    (`<block> [<id>] … end <block>`) обрабатывались разными механизмами при изоморфной
    контейнерной структуре; в `DashSpec.Execution.Core/Parsing` жили 8 промежуточных файлов
    `*ParseBridge.cs`, перекидывающих статические делегаты внутри одной сборки, а
    `UnitSource.readUnit` затирал строки `namespace` и `import` пробелами (`blankHeader`).
    2) Половинчатость мультиформных конструкций (`Construct`): `Construct.fs` обрабатывал только
    сырые строки таблиц (`string list`), блочные и строчные формы тех же объектов (`links`,
    `when`, `filters`) разбирались отдельным кодом, а `TableRowSyntax` хранил безликий
    `string[]`. 3) Нетипизированные правые части присваиваний и концы стрелок: квалифицированные
    имена с точкой (`a.b.c`), правые части `key = value` (цвета `#rgb`, таймзоны `UTC+3` /
    `Europe/Moscow`, сдвиги `-7d`, диапазоны `-7d..today`, вызовы `color(...)`, списки `[...]`)
    и концы потоковых стрелок (`producer [out] -> [in] consumer`) хранились в AST как плоские
    строки. 4) Разрозненная валидация и плоский `DashSpecParseException`: все ошибки парсинга
    бросались одним классом `DashSpecParseException(string)` без привязки к правилу
    (`DashSpecRule`), а виды модулей и правила перечислялись в захардкоженных `switch`/`match` по
    всему компилятору.
  when: >-
    Применяется к ядру компилятора: лексер и поверхностное дерево, представление контейнеров,
    проекция юнитов, операторы AST, правила и чекеры. Компилятор строится по тому же принципу
    микроядра, что и рендер-пайплайн.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Lexing/DashSpecLexer.fs
      - src/DashSpec.Modeling.Parse/Syntax/DashSpecSurfaceSyntax.fs
      - src/DashSpec.Modeling.Parse/UnitGrammar.fs
      - src/DashSpec.Modeling.Parse/Document/UnitProjector.fs
      - src/DashSpec.Modeling.Core/stdlib/units/units.ds
      - src/DashSpec.Modeling.Parse/Construct.fs
      - src/DashSpec.Modeling.Parse/BlockGrammar.fs
      - src/DashSpec.Modeling.Parse/Syntax/TableSyntaxTypes.fs
      - src/DashSpec.Modeling.Parse/Syntax/DotSyntax.fs
      - src/DashSpec.Modeling.Parse/Syntax/SurfaceValueSyntax.fs
      - src/DashSpec.Modeling.Core/ValueTypes.fs
      - src/DashSpec.Modeling.Core/DashSpecRules.fs
      - src/DashSpec.Modeling.Core/stdlib/rules/rules.ds
      - src/DashSpec.Modeling.Parse/Syntax/DashSpecRuleChecks.fs
      - src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
      - tests/DashSpec.Modeling.Parse.Tests/DashSpecRuleChecksTests.fs
      - tests/DashSpec.Modeling.Parse.Tests/FlowSurfaceSyntaxTests.fs
    exclude: []

decision:
  what: >-
    1) Фиксированный каркас ядра — открытый плагинный словарь. Лексер и поверхностное дерево
    (`DashSpecLexer` + `DashSpecSurfaceSyntax`) фиксируют только универсальный каркас языка
    (пунктуация `=`, `.`, `..`, `->`, `|`, `[ ]`, `( )`, `{ }`, контейнеры `module` и
    `block .. end`). `UnitGrammar` даёт единое представление `ContainerView` (`Properties`,
    `Clauses`, `Blocks`, `GridRows`, `TableRows`, `FlowLinks`, `TypeFields`, `Ports`, `Body`) для
    любого контейнера — юнита `ModuleDeclaration` и блока `BlockDeclaration` — и
    `unwrapOptionalBlock` для разворачивания одноимённых внутренних блоков. Декларативный манифест
    юнитов `stdlib/units/units.ds` (`| unit | import_as | role |`, `EmbeddedResource`) задаёт
    допустимые виды юнитов, их ключевые слова импорта во множественном числе (`import transforms`,
    `import layouts`, …) и фазу сборки (`declaration | consumer | root`). `UnitProjector` — чистое
    микроядро над `UnitGrammar`, не зависящее от конкретных доменов: каждая вертикаль (`Types`,
    `Flow`, `Layout`, `Presentation`, `Transform`, `Palette`, `Tooltip`, `Catalog`, `Host`,
    `Diagram`, `Section`, `Dashboard` и внешние плагины через `IDashSpecContributorRegistry`) сама
    регистрирует свой `UnitPluginDescriptor`. 2) Изоморфизм форм (`ConstructForm`: `TableForm |
    BlockForm | LineForm`): все три формы нормализуются в единую карту атрибутов и проходят через
    один и тот же `Declaration<'Row>` (`Vocabulary` → `CellsToRow` → `ConstructRow`); в
    `BlockGrammar` удалён строковый буфер `TableRowRows`, введён потоковый
    `TableConstruct of Construct.TableConsumer`; узел AST `TableRowSyntax` несёт доменный
    `Kind: TableRowKind`. 3) Первоклассные операторы AST и доменные `ValueTypes`: индуктивный
    оператор точки `DotSyntax`; типизированная стрелочная грамматика — каждый конец
    `FlowLinkSyntax` (`Source -> Target`) типизирован как `FlowEndpointSyntax`, где
    `FlowEndpointTarget` — закрытый DU; валидированные доменные `ValueTypes`
    (`DashSpec.Modeling.Core/ValueTypes.fs`) в `PropertyValueSyntax`, включая многострочные
    списки; единообразие `=` в декларациях трансформаций (`stdlib/transforms/**/*.ds`): параметры
    записываются стандартным присваиванием `param <name> = <kind>` (аналогично
    `const <name> = <color>` в палитрах). 4) Самодостаточные правила: каждое правило в
    `DashSpecRules` оформлено как `DashSpecRuleDescriptor` (`Id`, `Rule`, `Code`, `Severity`,
    `Title`, `CreateException`), а `DashSpecParseException` требует обязательный `descriptor`
    (без `option`); введены специфичные подклассы исключений по категориям правил; активные
    чекеры и их уровни серьёзности декларируются во встроенном манифесте
    `stdlib/rules/rules.ds` (`| checker | severity |`), а плагины регистрируют собственные
    чекеры через `IDashSpecContributorRegistry.AddRuleChecker` и
    `DashSpecRuleChecks.registerChecker`.
  trade_off: ""

alternatives: []

invariants:
  - id: compiler-kernel.lexer-fixes-universal-frame-only
    rule: >-
      Лексер и поверхностное дерево фиксируют только универсальный каркас языка; доменные виды
      юнитов задаются манифестом `stdlib/units/units.ds` и регистрируются вертикалями.
    enforcement: manual
  - id: compiler-kernel.one-container-view
    rule: >-
      `UnitGrammar` даёт единое `ContainerView` для юнита и блока; `UnitProjector` не зависит от
      конкретных доменов.
    enforcement: manual
  - id: compiler-kernel.construct-forms-isomorphic
    rule: >-
      Три формы конструкта (`TableForm | BlockForm | LineForm`) нормализуются в единую карту
      атрибутов и проходят через один и тот же `Declaration<'Row>`.
    enforcement: manual
  - id: compiler-kernel.ast-values-strongly-typed
    rule: >-
      `DotSyntax`, `PropertyValueSyntax` с валидированными `ValueTypes`, `FlowEndpointSyntax`,
      `TableRowKind` и `ConstructForm` — строгие алгебраические типы F#; плоских строк в этих
      местах AST нет.
    enforcement: manual
  - id: compiler-kernel.exception-requires-rule-descriptor
    rule: >-
      `DashSpecParseException` требует обязательный `DashSpecRuleDescriptor`.
    enforcement: manual
  - id: compiler-kernel.checkers-declared-and-pluggable
    rule: >-
      Активные чекеры и уровни серьёзности декларируются в `stdlib/rules/rules.ds`; плагины
      регистрируют собственные чекеры через `AddRuleChecker` и
      `DashSpecRuleChecks.registerChecker`.
    enforcement: manual
  - id: compiler-kernel.no-relex-no-blanked-headers
    rule: >-
      Нет повторного лексинга и затирания шапок пробелами; все модульные юниты проецируются
      напрямую из единого AST.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/syntax/unified-graph-pipeline-and-typed-ast
    kind: extends
  - target: presentation/card/fold-chrome
    kind: complements
  - target: language/construct/multi-form-constructs
    kind: complements
  - target: data/row-types/authored-surface-for-inferred-types
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Lexing/DashSpecLexer.fs
        member: DashSpecLexer
      role: enforces
      invariants: [compiler-kernel.lexer-fixes-universal-frame-only]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/stdlib/units/units.ds
        member: unit
      role: subject
      invariants: [compiler-kernel.lexer-fixes-universal-frame-only]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/UnitGrammar.fs
        member: UnitGrammar.view
      role: enforces
      invariants: [compiler-kernel.one-container-view]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/UnitProjector.fs
        member: UnitProjector
      role: enforces
      invariants: [compiler-kernel.one-container-view]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/UnitProjector.fs
        member: UnitPluginDescriptor
      role: subject
      invariants: [compiler-kernel.one-container-view]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Construct.fs
        member: ConstructForm
      role: enforces
      invariants: [compiler-kernel.construct-forms-isomorphic]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/BlockGrammar.fs
        member: TableConstruct
      role: enforces
      invariants: [compiler-kernel.construct-forms-isomorphic]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/TableSyntaxTypes.fs
        member: TableRowKind
      role: enforces
      invariants: [compiler-kernel.ast-values-strongly-typed]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/DotSyntax.fs
        member: DotSyntax
      role: enforces
      invariants: [compiler-kernel.ast-values-strongly-typed]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/SurfaceValueSyntax.fs
        member: FlowEndpointSyntax
      role: enforces
      invariants: [compiler-kernel.ast-values-strongly-typed]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/ValueTypes.fs
        member: HexColorValue
      role: enforces
      invariants: [compiler-kernel.ast-values-strongly-typed]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/DashSpecRules.fs
        member: DashSpecRuleDescriptor
      role: enforces
      invariants: [compiler-kernel.exception-requires-rule-descriptor]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/stdlib/rules/rules.ds
        member: checker
      role: subject
      invariants: [compiler-kernel.checkers-declared-and-pluggable]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/DashSpecRuleChecks.fs
        member: registerChecker
      role: enforces
      invariants: [compiler-kernel.checkers-declared-and-pluggable]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
        member: IDashSpecContributorRegistry.AddRuleChecker
      role: enforces
      invariants: [compiler-kernel.checkers-declared-and-pluggable]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DashSpecRuleChecksTests.fs
        member: "extra end block is DS001"
      role: subject
      invariants: [compiler-kernel.checkers-declared-and-pluggable]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/FlowSurfaceSyntaxTests.fs
        member: "flow links parse into FlowLinkDeclaration nodes and project FlowLinkDef"
      role: subject
      invariants: [compiler-kernel.ast-values-strongly-typed]
---

## Типы (F#)

```fsharp
type ConstructForm =
    | TableForm of rows: string[][]
    | BlockForm of headerBindings: (string * string) seq * properties: seq<KeyValuePair<string, string>>
    | LineForm  of bindings: (string * string) seq
```

- **Индуктивный оператор точки:** `DotSyntax = Ident of name: string | Member of target: DotSyntax * memberName: string` (`.Root`, `.MemberName`, `.Segments`, `.IsQualified`, `.Text`).
- **Стрелочная грамматика:** `FlowEndpointSyntax = { Target: FlowEndpointTarget; Path: DotSyntax; Port: PortSelectorSyntax option }`; `FlowEndpointTarget` — закрытый DU: `ImplicitDiagram`, `ReportAnchor`, `PageAnchor`, `CardAnchor`, `CardSlot`, `DashboardChrome`, `SectionChrome`, `CardChrome`, `HostTarget`, `PhaseTarget`, `FilterNode`, `Node`.
- **Доменные `ValueTypes` в `PropertyValueSyntax`:** `HexColorValue` (`#rgb` / `#rrggbb` с нормализацией и байтами `R, G, B`), `TimeShiftValue` (`UTC`, `UTC±hh:mm` с проверкой диапазона `±14:00` и `TotalMinutes`), `IanaZoneValue` (валидированный IANA идентификатор), `RelativeDayValue` (`-Nd`), `DateBoundValue` (`Today | Relative | Calendar`), `DateRangeValue` (`From..To`), плюс `Boolean`, `Integer`, `Decimal`, `StringLiteral`, `Member of DotSyntax`, `Range`, `Call`, `BracketList` (включая многострочные списки `[\n … \n]`), `CommaList`, `Aliased`.
- **`TableRowKind`:** `Header`, `Separator`, `Filter of FilterRowSyntax`, `Link of LinkRowSyntax`, `When of WhenRowSyntax`, `Click of ClickRowSyntax`, `Column of ColumnRowSyntax`, `Generic`.
- **Подклассы исключений по категориям правил:** `DashSpecBlockBalanceException`, `DashSpecUnclosedTokenException`, `DashSpecUnexpectedTokenException`, `DashSpecUnitHeaderException`, `DashSpecUnexpectedStatementException`, `DashSpecDuplicateDeclarationException`, `DashSpecMissingMemberException`, `DashSpecUnknownPropertyException`, `DashSpecInvalidValueException`, `DashSpecTableStructureException`, `DashSpecScopeMismatchException`, `DashSpecUnresolvedReferenceException`, `DashSpecTypeMismatchException`.

## Вертикали `UnitProjector`

`Types`, `Flow`, `Layout`, `Presentation`, `Transform`, `Palette`, `Tooltip`, `Catalog`, `Host`, `Diagram`, `Section`, `Dashboard` и внешние плагины через `IDashSpecContributorRegistry`.

---
type: ADR
schema_version: 2
title: "Блок диаграммы читается по дереву разбора, а не по токенам"
description: >-
  Свойства блока `diagram <вид>` проецируются из типизированного дерева, чтение значений по токенам для
  этого блока прекращается. Первым следствием становится свойство-список в скобках, которым язык уже
  пишет цвета.
status: draft
implementation: >-
  Реализовано: `DiagramParser` вырезает тело блока по смещениям токенов (`BlockSyntax.takeBlockSource`),
  разбирает его единым синтаксическим парсером (`DashSpecSurfaceSyntax.parse`) и проецирует свойства из
  дерева (`PropertyBlockParser.projectPropertiesFromAst`); в `PropertySchemas` есть тип `BracketList`,
  чтен токенов для него не используется (`MemberGrammar.readTypedValue` на `BracketList` падает). Вид
  `table` остаётся на дороге по токенам (`TableDiagramParser.parseWithColumns`). Все пять инвариантов
  закреплены тестами `tests/DashSpec.Modeling.Parse.Tests/DiagramBlockTests.fs`, включая сверку с чтеном
  токенов по корпусу.
  Исправлено 2026-12-21: неизвестное свойство блока (`x_format` у `line`) читалось текстом токенов
  через пробел (`date . short`), тогда как чтен токенов читал его скаляром (`date.short`) — нарушение
  инварианта `diagram-block.same-properties-as-before`; на оси такая дата выходила как
  `14aAe . 012orA`. Теперь точечное имя склеивается через точку
  (`PropertyBlockParser.extensionValueText`). Сверка по корпусу этого не видела: она вырезала блок
  без закрывающей строки, принимала слово вида в правой части `ключ = значение` (`fill = area`) за
  начало блока и считала отказ обеих дорог совпадением. Теперь блок вырезается целиком, начало
  блока — слово вида в начале своей строки, а отказ обеих дорог от целого блока попадает в
  расхождения. Тесты: `an unknown property keeps a dotted name as one word`
  (`DiagramBlockTests.fs`), `Line_axis_dates_use_the_dotted_format_written_in_the_block`
  (`ChartAxisFormatFromSpecTests`).
language: ru-RU
tags: [dashspec, adr, dash, language, parse]

dod:
  domain: language
  object: block-grammar
  decision: diagram-block-from-tree

boundaries:
  why: >-
    Свойства блока диаграммы читает старая дорога: `PropertyBlockParser.parse` передаёт читатель токенов
    в `BlockGrammar.parseKeywordContainer`, а значения собирают чтены токенов — вплоть до склейки текста
    обратно с догадками о пробелах (`TokenReader.ReadRestOfLine`). Поэтому список в скобках, которым язык
    уже пишет цвета (`colors = [blue, green]`), в блоке диаграммы невозможен: чтен ждёт одно значение и
    падает на запятой. Дорога по дереву (`PropertyBlockParser.projectPropertiesFromAst`,
    language/syntax/unified-graph-pipeline-and-typed-ast) уже читает `host`, `layout place` и потоки, и список в скобках в ней уже есть —
    `PropertyValueSyntax.BracketList`.
  when: >-
    Применяется к каждому блоку `diagram <вид> … end <вид>` внутри карточки, включая диаграмму по пресету.
    Не применяется в этом шаге к блоку колонок вида `table` (`columns`, `formats`) и к остальным блокам
    карточки (`presentation`, `series`, `legend`, `chrome`, `layout`, фильтры): они переезжают на дерево
    следующими шагами.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Diagram/DiagramParser.fs
      - src/DashSpec.Modeling.Parse/PropertyBlockParser.fs
      - src/DashSpec.Modeling.Parse/PropertySchemas.fs
      - src/DashSpec.Modeling.Parse/BlockSyntax.fs
      - tests/DashSpec.Modeling.Parse.Tests/DiagramBlockTests.fs
    exclude:
      - src/DashSpec.Modeling.Parse/Diagram/TableDiagramParser.fs
      - src/DashSpec.Modeling.Parse/Lexing/TokenReader.fs
      - src/DashSpec.Modeling.Parse/Layout/**

decision:
  what: >-
    Тело блока диаграммы вырезается из исходного текста точно, по смещениям токенов: от текущей позиции
    читателя до строки `end <вид>` (или до закрывающей скобки), после чего читатель стоит за концом блока.
    Так же уже режется тело подсказки (`TokenReaderTooltip.readBodySource`). Вырезанный текст
    разбирается единым синтаксическим парсером (`DashSpecSurfaceSyntax.parse`) в дерево с открывателем
    `diagram <вид>`; свойства и таблицы проецируются из узлов дерева
    (`PropertyBlockParser.projectPropertiesFromAst`). Ошибка внутри блока сохраняет правило и сообщение,
    а её смещение переносится в исходный текст. В схему свойств добавляется тип `BracketList` — список в
    скобках, как цвета; хранится он текстом `a, b`, как и список через запятую. `DiagramParser` больше не
    вызывает дорогу по токенам (`PropertyBlockParser.parse`, `BlockGrammar.parseKeywordContainer`) для
    видов, кроме `table`. Строка с несколькими `ключ = значение` в блоке — ошибка с подсказкой разнести
    их по строкам: дерево держит одно свойство в строке (language/syntax/unified-graph-pipeline-and-typed-ast), чтен принимал и склеенную.
  trade_off: >-
    Текст блока разбирается дважды: читатель находит конец блока, затем парсер разбирает тело. Цена
    исчезает, когда карточка целиком начнёт проецироваться из дерева и вырезка станет не нужна. Вид
    `table` на время остаётся на своей дороге. Склеенная строка свойств, которую принимал чтен, больше
    не читается; в спецификациях репозитория её нет, она встречалась только в литералах тестов.

alternatives:
  - id: add-bracket-reader-to-token-reader
    option: Научить чтен токенов читать список в скобках, блок оставить на старой дороге.
    why: >-
      Достраивает дорогу, которую проект покидает; список в скобках в дереве уже есть, вторая его
      реализация была бы копией.
  - id: move-the-whole-card-now
    option: Перевести на дерево карточку целиком.
    why: >-
      Верное место назначения, но один шаг такой ширины затрагивает привязки, раскладку, фильтры и позиции
      ошибок по всем отчётам. По правилу «сначала один, потом пакетно» блок диаграммы идёт первым.
  - id: render-tokens-to-text
    option: Собрать текст блока из токенов, как делает `LayoutProjector.renderTokensToText`, и разобрать его.
    why: >-
      Склейка текста с догадками о пробелах — та же проблема, из-за которой дорога по токенам уходит.
      Вырезка исходного текста точна и сохраняет комментарии.

invariants:
  - id: diagram-block.same-properties-as-before
    rule: >-
      Каждый блок диаграммы в корпусе (примеры, stdlib, фикстуры тестов) читается по дереву так же, как его
      читает чтен токенов: тот же вид, те же свойства и псевдонимы `as`, та же ошибка. Обе дороги сверяются
      в одном тесте, пока чтен жив — остальные блоки карточки читаются по нему.
    enforcement: test
  - id: diagram-block.error-points-into-source
    rule: >-
      Ошибка внутри блока диаграммы несёт то же правило и сообщение, а её смещение указывает в исходный
      текст туда, где блок и находится.
    enforcement: test
  - id: diagram-block.read-from-tree-only
    rule: >-
      `DiagramParser` для видов, кроме `table`, не вызывает чтение значений по токенам:
      `PropertyBlockParser.parse`, `BlockGrammar.parseKeywordContainer`, `MemberGrammar.readTypedValue`.
    enforcement: test
  - id: diagram-block.bracket-list
    rule: >-
      Свойство типа «список в скобках» принимает `[a, b]` и хранит `a, b`; без скобок — ошибка со словом
      «скобках»; список в скобках у скалярного свойства — ошибка.
    enforcement: test
  - id: diagram-block.one-property-per-line
    rule: >-
      Строка блока диаграммы с несколькими `ключ = значение` — ошибка, которая называет строку и просит
      разнести свойства по строкам.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
implementation_after:
  - language/syntax/unified-graph-pipeline-and-typed-ast
related:
  - target: language/document/module-kinds-by-plugins
    kind: extends
  - target: plugins/input/input-module
    kind: complements
  - target: language/construct/multi-form-constructs
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Diagram/DiagramParser.fs
        member: DiagramParser.parseAfterKindIdent
      role: enforces
      invariants: [diagram-block.read-from-tree-only, diagram-block.error-points-into-source]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/PropertyBlockParser.fs
        member: PropertyBlockParser.projectPropertiesFromAst
      role: enforces
      invariants: [diagram-block.bracket-list]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DiagramBlockTests.fs
        member: DiagramBlockTests
      role: enforces
      invariants: [diagram-block.same-properties-as-before, diagram-block.read-from-tree-only, diagram-block.bracket-list]
---

## Три точки схождения

```text
уровень                  что                                       где сходятся формы
──────────────────────────────────────────────────────────────────────────────────────────────
сущности со словарём     фильтры, команды, типы, колонки table     Construct (language/construct/multi-form-constructs):
                                                                   таблица = блок = точки = строка
значения свойств         списки, диапазоны, `as`                   PropertyValueSyntax — дерево (language/syntax/unified-graph-pipeline-and-typed-ast)
блоки свойств            diagram, presentation, legend, chrome    PropertyBlockParser.projectPropertiesFromAst

Блок диаграммы лежит на третьем уровне, список в скобках — на втором, и в дереве он уже есть.
Этот ADR переводит блок с токенов на его собственную точку схождения; четвёртой точки не появляется.
```

## Пример

Свойство объявлено списком в скобках (в примере — у семейства `form`, свойство `target`):

```text
diagram form
  target = [pie, donut, doughnut]
end form
        → Properties["target"] = "pie, donut, doughnut"

diagram form
  target = pie, donut
end form
        → Property 'target' in diagram form block requires a list in brackets: [a, b].
```

## Путь блока

```text
до:   CardParser ──читатель──► DiagramParser ──► вид
                                   │
                                   ▼
                   PropertyBlockParser.parse (читатель токенов)
                                   │
                                   ▼
                   BlockGrammar.parseKeywordContainer ──► MemberGrammar.readTypedValue
                                   │
                                   ▼
                   ReadScalarValue · ReadCommaSeparatedValues · ReadRestOfLine (склейка текста)

после: CardParser ──читатель──► DiagramParser ──► вид
                                   │
                                   │  1. конец блока: точный исходный текст от позиции читателя
                                   │     до `end <вид>` (смещения токенов), читатель — за концом блока
                                   ▼
                   DashSpecSurfaceSyntax.parse "diagram <вид> … end <вид>"
                                   │
                                   ▼
                   дерево: BlockDeclaration.Members
                                   │
                                   ▼
                   PropertyBlockParser.projectPropertiesFromAst
                                   │
                                   ▼
                   свойства (вид, `as`, пресет); ошибка — то же правило, смещение в исходный текст

вид `table` (блок колонок) и остальные блоки карточки — следующий шаг; когда карточка целиком
читается из дерева, вырезка текста исчезает.
```

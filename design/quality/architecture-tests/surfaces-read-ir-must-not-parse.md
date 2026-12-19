---
type: ADR
schema_version: 2
title: "Surfaces read the F# IR; they must not parse"
description: >-
  Барьер «поверхность не разбирает текст сама» сохраняется по смыслу и уточняется по форме:
  поверхностям запрещены точки разбора и компиляции F#, а чтение типов IR из
  `DashSpec.Modeling.Parse` разрешено — это единый источник модели.
status: accepted
implementation: >-
  Реализовано тестом `LayerDependencyTests.Host_must_not_parse_or_compile_dashspec` (NetArchTest).
  На момент переезда список запрещённых точек в тесте — `DashSpec.Modeling.Parse.UnitProjector`,
  `.Lexing`, `.Syntax`, `.Document.DashSpecCompiler`, `.Document.DashboardComposer`,
  `.Document.DashboardParser`, `.Document.DocumentProjector`, `.Document.TabParser`,
  `.Catalog.CatalogParser`: это не тот набор, что записан в решении (`DocumentModuleParser` больше
  нет; добавлены `UnitProjector`, `DocumentProjector`, `CatalogParser`). Второй тест
  `Modeling_Parse_must_have_zero_ModuleParser_types_and_UI_layers_must_not_reference_parsers`
  распространяет правило на `DashSpec.Surface.Blazor`, `DashSpec.Presentation`, `DashSpec.Viz` и
  сборку фильтров, запрещая типы `*Parser` / `*Projector`. C#-копия модели (`DashSpec.Core/Model`,
  51 тип) и `tools/gen-model-aliases.py` в дереве отсутствуют.
language: ru-RU
tags: [dashspec, adr, architecture-tests]

dod:
  domain: quality
  object: architecture-tests
  decision: surfaces-read-ir-must-not-parse

boundaries:
  why: >-
    `quality/architecture-tests/build-guards` (§3) запрещает зависимость веб-поверхности от
    F#-парсера тестом `Types.InAssembly(Host).ShouldNot().HaveDependencyOn("DashSpec.Modeling.Parse")`.
    Барьер ставился, когда разбор языка существовал и на C#, и на F#, а `Modeling.Parse` читался как
    «второй парсер». Смысл барьера — «поверхность не разбирает текст сама», и он верный. Но после
    `compiler/modeling-execution/split-fsharp` (M4–M8) единственный разбор — F#, и IR живёт в том же
    проекте `DashSpec.Modeling.Parse`: `Document.DashboardDocument`, `Card.CardDefinition`,
    `Layout.PlacementDefinition` и т. д. Формулировка барьера запрещает не разбор, а чтение IR — то
    есть ровно то, к чему ведёт миграция (модель — только F#, C# — исполнение). Цена текущей
    формулировки: поверхность вынуждена держать C#-копию модели (`DashSpec.Core/Model`, 51 тип)
    только чтобы не «задеть» барьер — тот самый второй источник истины, который решение о
    разделении объявляет временным.
  when: >-
    Применяется к сборкам поверхностей: на момент решения — `DashSpec.Host`; правило подлежит
    распространению на `DashSpec.Surface.Blazor`, когда поверхность начнёт читать IR напрямую. Не
    входит: разрешать поверхностям вызывать `Tokenize`, `parse`, `compile` напрямую; переносить IR из
    `Modeling.Parse` в отдельную сборку `Modeling.Model` (вариант без изменения барьера — возможный
    follow-up, но не обязательное условие; см. карту миграции
    `compiler/modeling-execution/split-fsharp`).
  where:
    include:
      - tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
    exclude: []

decision:
  what: >-
    Барьер сохраняется по смыслу и уточняется по форме: было «поверхность не ссылается на
    `DashSpec.Modeling.Parse`» — стало «поверхность не вызывает точки разбора и компиляции F#».
    Запрещённые точки: `DashSpec.Modeling.Parse.Lexing`, `Document.DashSpecCompiler`,
    `Document.DashboardComposer`, `Document.DashboardParser`, `Document.DocumentModuleParser`,
    `Document.TabParser`, `Syntax`. Разрешено читать типы IR (`DashSpec.Modeling.Parse.Document`,
    `.Card`, `.Layout`, `.Filter`, `.Diagram`, `.DataSource`, `.DataFlow`, `.Catalog`, `.Host`,
    `.Tooltip`, `.Palette`, `.Presentation`, `.Types`, `.Import`) — это SSOT модели. Разбор и
    компиляция по-прежнему доступны поверхностям только через фасады `DashSpec.Execution.Core`
    (`Execution.Parsing.DashSpecParser`) и `DashSpec.Execution.Compilation` (`IReportCompiler`) —
    через конвейер платформы, а не напрямую. Правило остаётся проверяемым сборкой (NetArchTest), но
    проверяет поведение, а не сборку; новые точки разбора, добавленные в `Modeling.Parse`, должны
    попадать в запрещённый список — правило обслуживания теста.
  trade_off: ""

alternatives:
  - id: surfaces-call-parse-directly
    option: Разрешить поверхностям вызывать `Tokenize`, `parse`, `compile` напрямую.
    why: >-
      ломает смысл барьера — поверхность не разбирает текст сама.
  - id: separate-model-assembly
    option: Перенести IR из `Modeling.Parse` в отдельную сборку `Modeling.Model`, не меняя барьер.
    why: >-
      не обязательное условие: отдельная сборка — возможный follow-up, см. карту миграции.

invariants:
  - id: surface-ir.no-parse-or-compile-from-surfaces
    rule: >-
      Поверхности не вызывают точки разбора и компиляции F# (`Modeling.Parse.Lexing`, `.Syntax`,
      компилятор и парсеры документа и вкладки; новые точки разбора добавляются в запрещённый
      список).
    enforcement: test
  - id: surface-ir.ir-types-are-readable
    rule: >-
      Типы IR из `Modeling.Parse` (Document, Card, Layout, Filter, Diagram, DataSource, DataFlow,
      Catalog, Host, Tooltip, Palette, Presentation, Types, Import) — SSOT модели; поверхности
      читают их напрямую, C#-копия модели не нужна.
    enforcement: manual
  - id: surface-ir.parse-only-through-platform-facades
    rule: >-
      Разбор и компиляция доступны поверхностям только через фасады `DashSpec.Execution.Core`
      (`Execution.Parsing.DashSpecParser`) и `DashSpec.Execution.Compilation` (`IReportCompiler`).
    enforcement: manual
  - id: surface-ir.forbidden-list-maintained
    rule: >-
      Новые точки разбора, добавленные в `Modeling.Parse`, попадают в запрещённый список теста.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: compiler/modeling-execution/split-fsharp
    kind: extends
  - target: quality/architecture-tests/build-guards
    kind: extends
  - target: host/surface-blazor/separation-and-contract-testing
    kind: complements
  - target: language/document/one-language
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
        member: Host_must_not_parse_or_compile_dashspec
      role: enforces
      invariants: [surface-ir.no-parse-or-compile-from-surfaces]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
        member: Modeling_Parse_must_have_zero_ModuleParser_types_and_UI_layers_must_not_reference_parsers
      role: enforces
      invariants:
        - surface-ir.no-parse-or-compile-from-surfaces
        - surface-ir.forbidden-list-maintained
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
        member: Surface_Blazor_must_not_reference_Host
      role: subject
      invariants: [surface-ir.ir-types-are-readable]
---

## Было / стало

| Было | Стало |
|------|-------|
| Поверхность не ссылается на `DashSpec.Modeling.Parse` | Поверхность не вызывает **точки разбора и компиляции** F# |

## Запрещённые точки разбора и компиляции

```text
DashSpec.Modeling.Parse.Lexing
DashSpec.Modeling.Parse.Document.DashSpecCompiler
DashSpec.Modeling.Parse.Document.DashboardComposer
DashSpec.Modeling.Parse.Document.DashboardParser
DashSpec.Modeling.Parse.Document.DocumentModuleParser
DashSpec.Modeling.Parse.Document.TabParser
DashSpec.Modeling.Parse.Syntax
```

## Разрешено: читать типы IR

`DashSpec.Modeling.Parse.Document`, `.Card`, `.Layout`, `.Filter`, `.Diagram`, `.DataSource`,
`.DataFlow`, `.Catalog`, `.Host`, `.Tooltip`, `.Palette`, `.Presentation`, `.Types`, `.Import` —
это SSOT модели.

Остальные барьеры `quality/architecture-tests/build-guards` — без изменений. Карта миграции
модели: [model-migration-map](../../model-migration-map.md).

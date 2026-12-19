---
type: ADR
schema_version: 2
title: "Property-based testing — парсеры и грамматики как исполняемые законы"
description: >-
  Property-based testing принимается как форма конформанса для чистых кусков DashSpec — парсеров, рендеров,
  нормализаций, десугара; инфраструктура — FsCheck 3.6.0.
status: draft
implementation: >-
  Не внедрено: решение предложено (draft). В репозитории есть только инфраструктура — пины FsCheck 3.6.0 и
  FsCheck.Xunit 3.6.0 в `Directory.Packages.props` и ссылки в `DashSpec.Core.Tests` — и один набор свойств,
  `PlacementVariantsPlanningTests` (пять `[Property]`-тестов раскладки, не грамматик). Свойств парсеров
  (totality, round-trip, whitespace-инвариантность, десугар) в `tests` нет: FsCheck подключён только к
  `DashSpec.Core.Tests`, а `DashSpec.Modeling.Parse.Tests`, `DashSpec.Modeling.Core.Tests` и
  `DashSpec.Modeling.Language.Adapters.DashSpec.Tests` его не используют. Round-trip диагностик сделан
  вручную фиксированным примером (`DiagnosticsTests.Round_trip_preserves_legacy_diagnostic_fields`). Карта
  старта — в теле документа.
language: ru-RU
tags: [dashspec, adr, quality]

dod:
  domain: quality
  object: block-grammar
  decision: property-based-testing

boundaries:
  why: >-
    Ядро DashSpec — семейство F#-парсеров (`DashSpec.Modeling.Parse`: `BlockGrammar`, `BlockSyntax`,
    `AccessorGrammar`, Alias/Card-парсеры) плюс нормализации и рендеры. Тесты — фиксированные примеры
    (`[<Fact>]`); round-trip-проверки начаты руками (`Round_trip_preserves_legacy_diagnostic_fields` в
    Modeling.Core.Tests), но каждый кейс придуман человеком. Для парсеров это самая дорогая форма
    тестирования: примеры покрывают грамматику точечно, а её края (пустые ячейки, пробелы, спецсимволы,
    вложенность) не вообразишь по одному. Грамматика, у которой свойства зелёные на тысячах случайных
    документов, защищена лучше, чем сотней придуманных примеров. Прецедент в федерации: миграция
    `guiders-fsharp/Ide.Session` на FsCheck 3.6.0 поймала реальный баг (UTF8-коллизию суррогатов в ключах
    артефактов) первым прогоном — юниты с фиксированными примерами её не видели в принципе.
  when: >-
    Применяется к чистым кускам DashSpec: парсеры, рендеры, нормализации, десугар. Не мигрирует: E2E,
    интеграции с рендер-стеком, golden-файлы, execution-тесты с IO.
  where:
    include:
      - Directory.Packages.props
      - tests/DashSpec.Core.Tests/DashSpec.Core.Tests.csproj
      - tests/DashSpec.Core.Tests/PlacementVariantsPlanningTests.cs
      - tests/DashSpec.Modeling.Core.Tests/DiagnosticsTests.fs
      - tests/DashSpec.Modeling.Parse.Tests/DashSpec.Modeling.Parse.Tests.fsproj
      - tests/DashSpec.Modeling.Language.Adapters.DashSpec.Tests/DashSpec.Modeling.Language.Adapters.DashSpec.Tests.fsproj
      - src/DashSpec.Modeling.Parse/BlockGrammar.fs
      - src/DashSpec.Modeling.Parse/AccessorGrammar.fs
      - src/DashSpec.Modeling.Parse/BlockSyntax.fs
    exclude: []

decision:
  what: >-
    Принять PBT как форму конформанса для чистых кусков DashSpec: парсеры, рендеры, нормализации, десугар.
    Инфраструктура — FsCheck 3.6.0 (`FsCheck.FSharp`), CPM-пин в корне. Канонические свойства парсеров (в
    порядке внедрения): Totality — `∀ input: Document.IsSome ∨ Diagnostics ≠ []`, парсер не бросает;
    Round-trip — `parse(render doc) = doc` на сгенерированных документах, `render(parse text)`
    идемпотентна; Whitespace-инвариантность — пробелы вокруг ячеек не меняют семантический результат;
    Десугар ≡ блочная форма — таблица и её десугаренная запись дают одну семантику (метаморфный оракул двух
    представлений). Юнит-примеры удаляются только когда свойство покрывает их; регрессии фиксированных
    багов остаются примерами. Дисциплина генераторов и именования (аксиома в имени свойства) — как в
    GUIDERS-FSHARP-ADR-0010: свой репо-пин и свой список свойств, механика общая.
  trade_off: >-
    Цена: генераторы надо читать и поддерживать при смене грамматики. Генератор валидного DashSpec-документа —
    инвестиция один раз, питает все свойства парсеров.

alternatives: []

invariants:
  - id: pbt.parsers-are-total
    rule: >-
      Totality: для любого входа `Document.IsSome ∨ Diagnostics ≠ []` — парсер не бросает.
    enforcement: manual
  - id: pbt.round-trip-on-generated-documents
    rule: >-
      Round-trip: `parse(render doc) = doc` на сгенерированных документах; `render(parse text)` идемпотентна.
    enforcement: manual
  - id: pbt.whitespace-invariance
    rule: >-
      Пробелы вокруг ячеек не меняют семантический результат.
    enforcement: manual
  - id: pbt.desugar-equals-block-form
    rule: >-
      Таблица и её десугаренная запись дают одну семантику (метаморфный оракул двух представлений).
    enforcement: manual
  - id: pbt.only-pure-pieces
    rule: >-
      PBT применяется только к чистым кускам; E2E, интеграции с рендер-стеком, golden-файлы и
      execution-тесты с IO не мигрируют.
    enforcement: manual
  - id: pbt.unit-examples-removed-only-when-covered
    rule: >-
      Юнит-пример удаляется только когда свойство покрывает его; регрессии фиксированных багов остаются
      примерами.
    enforcement: manual
  - id: pbt.fscheck-central-pin
    rule: >-
      Инфраструктура — FsCheck 3.6.0 (`FsCheck.FSharp`) с центральным пином версии в корне репозитория.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related: []

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: Directory.Packages.props
        member: FsCheck
      role: enforces
      invariants: [pbt.fscheck-central-pin]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/PlacementVariantsPlanningTests.cs
        member: Span_scaling_is_monotonic_in_the_declared_span
      role: enforces
      invariants: [pbt.fscheck-central-pin]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Core.Tests/DiagnosticsTests.fs
        member: Round_trip_preserves_legacy_diagnostic_fields
      role: subject
      invariants: [pbt.round-trip-on-generated-documents]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/BlockGrammar.fs
        member: BlockGrammar
      role: subject
      invariants: [pbt.parsers-are-total]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/AccessorGrammar.fs
        member: AccessorGrammar
      role: subject
      invariants: [pbt.parsers-are-total]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/BlockSyntax.fs
        member: BlockSyntax
      role: subject
      invariants: [pbt.round-trip-on-generated-documents]
---

## Карта старта

| Проект | Свойства |
|---|---|
| DashSpec.Modeling.Parse.Tests | totality + round-trip грамматик блоков/аксессоров |
| DashSpec.Modeling.Core.Tests | round-trip диагностик (начато руками — достроить генератором) |
| DashSpec.Modeling.Language.Adapters.DashSpec.Tests | адаптер: диагностика не бросает, номера строк согласованы |

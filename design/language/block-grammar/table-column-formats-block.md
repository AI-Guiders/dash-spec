---
type: ADR
schema_version: 2
title: "Table column formats — `formats` block"
description: >-
  Пресеты отображения по колонкам drill-таблицы задаются вложенным блоком `formats` внутри
  `table` (`column = preset`); парсер сворачивает блок в одно свойство `column_formats`.
status: accepted
implementation: >-
  Реализовано: `TableDiagramParser` разбирает вложенный блок `formats` через
  `BlockGrammar.ChildKeywordMerge` и сериализует его в свойство `column_formats`
  (`BlockGrammar.serializeColumnFormatMap`); инлайн-форма `column_formats = …` отвергается
  ошибкой разбора (тесты `Parse_table_diagram_formats_block_serializes_column_formats` и
  `Parse_table_diagram_rejects_inline_column_formats` в `DemoSpecsSyntaxTests.cs`). Той же дорогой
  читается таблица колонок с `size` и выравниванием
  (`TableDiagramParser.parseWithColumns`, language/block-grammar/table-columns-pipe-table).
  Lint «ключи `formats` ⊆ `columns`» в коде не найден.
language: ru-RU
tags: [dashspec, adr, language]

dod:
  domain: language
  object: block-grammar
  decision: table-column-formats-block

boundaries:
  why: >-
    Drill-таблицам нужны пресеты отображения по колонкам (`datetime.short`, `date.short`, …) —
    тот же словарь, что `x_format` / `y_format` у heatmap (`language/diagram/column-as`).
    Инлайн `column_formats = col:preset` не поддерживается
    (`language/block-grammar/block-and-member-grammar`).
  when: >-
    Применяется к блоку `table` в diagram. Не меняет исполнение: `TablePayloadBuilder` /
    `ColumnFormatMap` остаются как есть — блок существует только на уровне авторского
    синтаксиса.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Diagram/TableDiagramParser.fs
      - src/DashSpec.Modeling.Parse/BlockGrammar.fs
      - src/DashSpec.Modeling.Parse/MemberGrammar.fs
      - src/DashSpec.Execution.Runtime/TablePayloadBuilder.cs
      - src/DashSpec.Execution.Runtime/ColumnFormatMap.cs
      - tests/DashSpec.Core.Tests/DemoSpecsSyntaxTests.cs
    exclude: []

decision:
  what: >-
    Канонический синтаксис — вложенный блок `formats` внутри `table`; каждая строка
    `column = preset`, где preset — идентификатор из того же набора, что `LabelFormat` и
    форматы осей: `datetime.short`, `datetime.iso`, `date.short`, `date.iso`, `time.short`,
    `user.short`, `raw`, `system` или report defaults через существующую резолюцию. Парсер
    нормализует блок `formats` в одно свойство diagram `column_formats`
    (`bucket_start_utc:datetime.short, other:date.short`); `TablePayloadBuilder` /
    `ColumnFormatMap` не меняются — блок только авторский. Lint (будущее): ключи `formats`
    составляют подмножество списка `columns`.
  trade_off: >-
    Структурированный блок не попадает в IR: он сворачивается в плоскую строку
    `column_formats`, зато `TablePayloadBuilder` / `ColumnFormatMap` и Host не меняются.

alternatives:
  - id: inline-column-formats-property
    option: >-
      Инлайн-свойство `column_formats = col:preset` на уровне `table`.
    why: >-
      Не поддерживается грамматикой блоков и членов
      (`language/block-grammar/block-and-member-grammar`).

invariants:
  - id: table-formats.nested-block-canonical
    rule: >-
      Пресеты по колонкам задаются только вложенным блоком `formats` (`column = preset`);
      инлайн `column_formats = col:preset` не поддерживается.
    enforcement: test
  - id: table-formats.normalized-into-column-formats
    rule: >-
      Парсер нормализует блок `formats` в одно свойство diagram `column_formats`
      (`col:preset, other:preset`); `TablePayloadBuilder` / `ColumnFormatMap` не меняются.
    enforcement: test
  - id: table-formats.presets-from-label-format-vocabulary
    rule: >-
      Preset — идентификатор из набора `LabelFormat` и форматов осей либо report defaults через
      существующую резолюцию.
    enforcement: manual
  - id: table-formats.keys-subset-of-columns
    rule: >-
      Ключи `formats` составляют подмножество списка `columns` (lint — будущая проверка).
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/diagram/column-as
    kind: complements
  - target: presentation/card/cell-drill-tabular-payload
    kind: complements
  - target: compiler/modeling-execution/split-fsharp
    kind: complements
  - target: language/block-grammar/block-and-member-grammar
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Diagram/TableDiagramParser.fs
        member: TableDiagramParser
      role: enforces
      invariants:
        - table-formats.nested-block-canonical
        - table-formats.normalized-into-column-formats
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/BlockGrammar.fs
        member: BlockGrammar.ChildKeywordMerge
      role: enforces
      invariants: [table-formats.nested-block-canonical]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/BlockGrammar.fs
        member: BlockGrammar.serializeColumnFormatMap
      role: enforces
      invariants: [table-formats.normalized-into-column-formats]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/MemberGrammar.fs
        member: MemberGrammar
      role: subject
      invariants: [table-formats.presets-from-label-format-vocabulary]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/PropertySchemas.fs
        member: PropertySchemas
      role: subject
      invariants: [table-formats.presets-from-label-format-vocabulary]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/TablePayloadBuilder.cs
        member: TablePayloadBuilder
      role: subject
      invariants: [table-formats.normalized-into-column-formats]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ColumnFormatMap.cs
        member: ColumnFormatMap
      role: subject
      invariants: [table-formats.normalized-into-column-formats]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DemoSpecsSyntaxTests.cs
        member: Parse_table_diagram_formats_block_serializes_column_formats
      role: enforces
      invariants: [table-formats.normalized-into-column-formats]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DemoSpecsSyntaxTests.cs
        member: Parse_table_diagram_rejects_inline_column_formats
      role: enforces
      invariants: [table-formats.nested-block-canonical]
---

## Канонический синтаксис (внутри `table`)

```text
table
  columns = host_name, user_sam, bucket_start_utc
  formats
    bucket_start_utc = datetime.short
    peak_bucket_start_utc = datetime.short
  end formats
  sort = host_name ASC, user_sam ASC
end table
```

- **`formats`** — вложенный блок; каждая строка `column = preset` (preset = идентификатор из
  того же набора, что `LabelFormat` и форматы осей).
- **Presets** — `datetime.short`, `datetime.iso`, `date.short`, `date.iso`, `time.short`,
  `user.short`, `raw`, `system` или report defaults через существующую резолюцию.

## IR / Execution

Парсер **нормализует** блок `formats` в одно свойство diagram:

| Key | Value |
|-----|-------|
| `column_formats` | `bucket_start_utc:datetime.short, other:date.short` |

`TablePayloadBuilder` / `ColumnFormatMap` не меняются — блок только авторский.

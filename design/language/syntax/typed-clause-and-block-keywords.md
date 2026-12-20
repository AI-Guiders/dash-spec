---
type: ADR
schema_version: 2
title: "Строго типизированные AST и доменные свойства таблиц"
description: >-
  Директива `use <preset>` и блочные ключевые слова — явные кейсы размеченных объединений, а не
  строки; для размера, выравнивания и сортировки таблиц введены доменные типы.
status: accepted
implementation: >-
  Внедрено: `ClauseKind.UsePresetClause` объявлен в
  `src/DashSpec.Modeling.Parse/Syntax/SurfaceValueSyntax.fs`; DU `DashSpecBlockKeyword`,
  `DashSpecKeyword` — в `Syntax/DashSpecBlockKeyword.fs`; `TableColumnSize`, `TableColumnAlign`,
  `TableSortDirection` — в `Syntax/TableSyntaxTypes.fs`. Кейсы `When`, `Table`, `Columns` строит
  `DashSpecBlockKeyword.tryOfName`, `ImportBlock` — `DashSpecSurfaceSyntax` (заголовок `import`),
  `Entry` читает каталогный парсер (`CatalogParser.fs`). `Other of name: string` остаётся для
  `bindings`, `phrases`, `command`, `hotkey`, `hotkeys` и имён видов диаграмм. Тестов на эти кейсы
  не найдено.
language: ru-RU
tags: [dashspec, adr, language, syntax]

dod:
  domain: language
  object: syntax
  decision: typed-clause-and-block-keywords

boundaries:
  why: >-
    Строковая типизация в AST: директива наследования пресетов `use <preset>` и блочные ключевые
    слова (`when`, `table`, `columns`, `entry`, `import`) обрабатывались строковыми сравнениями
    (`DirectiveClause("use", …)`, `DashSpecBlockKeyword.Other`) вместо явных кейсов F#
    Discriminated Unions.
  when: >-
    Применяется к типизации AST и свойств таблиц.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Syntax/SurfaceValueSyntax.fs
      - src/DashSpec.Modeling.Parse/Syntax/DashSpecBlockKeyword.fs
      - src/DashSpec.Modeling.Parse/Syntax/TableSyntaxTypes.fs
    exclude: []

decision:
  what: >-
    В AST строковые фолбэки заменены явными кейсами DU:
    `ClauseKind.UsePresetClause of target: string`, `DashSpecBlockKeyword.When | Table |
    Columns | Entry | ImportBlock`, `DashSpecKeyword.Use`; для таблиц введены доменные DU
    `TableColumnSize = Content | Header | Cells | Fill`,
    `TableColumnAlign = Left | Center | Right | Justify`, `TableSortDirection = Asc | Desc`.
  trade_off: >-
    Часть директив (`DirectiveClause`, `UseClause`) остаётся строковой: полностью типизировать их дороже, чем даёт выигрыш.

alternatives: []

invariants:
  - id: language-plugin.typed-ast-no-string-fallback
    rule: >-
      `use <preset>` и блочные ключевые слова `when`, `table`, `columns`, `entry`, `import` —
      явные кейсы DU; сопоставление идёт по DU без сравнения сырых строк.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/syntax/unified-graph-pipeline-and-typed-ast
    kind: complements
  - target: language/construct/pluggable-compiler-microkernel-and-value-types
    kind: complements
  - target: language/construct/hierarchy-three-tiers
    kind: complements
  - target: compiler/stdlib/presentation-presets
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/SurfaceValueSyntax.fs
        member: UsePresetClause
      role: enforces
      invariants: [language-plugin.typed-ast-no-string-fallback]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/DashSpecBlockKeyword.fs
        member: DashSpecBlockKeyword
      role: enforces
      invariants: [language-plugin.typed-ast-no-string-fallback]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/TableSyntaxTypes.fs
        member: TableColumnSize
      role: enforces
      invariants: [language-plugin.typed-ast-no-string-fallback]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/TableSyntaxTypes.fs
        member: TableColumnAlign
      role: enforces
      invariants: [language-plugin.typed-ast-no-string-fallback]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/TableSyntaxTypes.fs
        member: TableSortDirection
      role: enforces
      invariants: [language-plugin.typed-ast-no-string-fallback]
---

## Строгая типизация AST и доменных свойств таблиц

Строковые фолбэки заменены на явные кейсы DU (сейчас `ClauseKind` объявлен в
`Syntax/SurfaceValueSyntax.fs`, `DashSpecBlockKeyword` и `DashSpecKeyword` — в
`Syntax/DashSpecBlockKeyword.fs`):

- `ClauseKind.UsePresetClause of target: string`
- `DashSpecBlockKeyword.When | Table | Columns | Entry | ImportBlock`
- `DashSpecKeyword.Use`

Доменные DU для размера и выравнивания таблиц и столбцов (`Syntax/TableSyntaxTypes.fs`):

- `TableColumnSize = Content | Header | Cells | Fill`
- `TableColumnAlign = Left | Center | Right | Justify`
- `TableSortDirection = Asc | Desc`

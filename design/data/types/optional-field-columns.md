---
type: ADR
schema_version: 2
title: "optional — про значение, а не про колонку: тип строки называет колонки, которые источник возвращает"
description: >-
  Признак optional у поля типа строки означает, что значения может не быть. Он не означает, что
  колонки может не быть в источнике: везде, где запрос строится по типу, каждое поле типа считается
  существующей колонкой. Поэтому тип, указанный у источника, перечисляет колонки, которые этот
  источник возвращает, а источники с разным набором колонок описываются разными типами.
status: draft
implementation: >-
  Правило записывает движок как он есть; код движка не меняется, и прощение отсутствующей
  optional-колонки при чтении результата остаётся. Отчёты, где один тип описывает источники с
  разным набором колонок, приводятся к правилу правкой типов, а не движка. Проверка типа по
  реальным колонкам источника не внедрена: движок не читает схему источника. Условие фильтра по
  optional-полю уже проверено тестом (tests/DashSpec.Core.Tests/QueryCompilerTests.cs); прямых
  тестов пока нет на остальные инварианты — добавляются при внедрении.
language: ru-RU
tags: [dashspec, adr, data, types, language]

dod:
  domain: data
  object: types
  decision: optional-field-columns

boundaries:
  why: >-
    В решении о системе типов optional — единственный способ сказать, что значения может не быть
    (data/types/dashflow-type-system). Про колонку источника там ничего нет, а код движка
    понимает optional по-разному. При чтении результата колонки может не быть: для optional-поля
    читатель подставляет пустое значение (SqlRowMaterializer.cs:24-27). Везде, где текст запроса
    строится по типу, каждое поле считается существующей колонкой: условие фильтра строится, если
    поле есть в типе (QueryCompiler.cs:807-832), список колонок генерируемого представления
    собирается из всех полей типа (ManagedViews.fs:74-83). Отчёт, описывающий одним типом
    несколько источников с разным набором колонок, работает, пока отсутствующую колонку никто не
    называет, и падает на ошибке СУБД при первом обращении к ней — например, при выборе значения
    фильтра. Сообщение об ошибке при этом не объясняет, откуда взялась колонка
    (presentation/card/missing-column-hint).
  when: >-
    Применяется к типам строк, указанным у источников и портов потока, и ко всему, что строит по
    типу текст запроса. На генерацию CLR-типов не влияет: свойства скомпилированного типа nullable
    независимо от optional (data/row-types/compiled-by-dsc). На вывод типов влияет как часть
    структуры типа: optional входит в структурное равенство (TypeCatalog.fs:48-56), которым
    сверяются объявленный и выведенный типы и стороны объединения
    (data/transform/port-type-inference). Совместимость портов проверяется по имени типа
    (TypeCatalog.fs:200-204).
  where:
    include:
      - src/DashSpec.Modeling.Core/TypeSystem.fs
      - src/DashSpec.Modeling.Core/TypeCatalog.fs
      - src/DashSpec.Abstractions/Data/Acquisition/SqlRowMaterializer.cs
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - src/DashSpec.Modeling.Parse/DataFlow/ManagedViews.fs
      - src/DashSpec.Modeling.Parse/DataFlow/TypeInference.fs
      - src/DashSpec.Execution.Compilation/TypedRows/TypedRowsCompiler.cs
      - tests/DashSpec.Core.Tests/QueryCompilerTests.cs
    exclude: []

decision:
  what: >-
    1. optional у поля типа строки означает, что значения может не быть. Пустые значения у
    колонки, которую источник возвращает, описываются optional.
    2. Поле типа — это колонка, которую запрос имеет право назвать. Тип, указанный у источника,
    перечисляет колонки, которые этот источник возвращает. Источники, возвращающие разный набор
    колонок, описываются разными типами, даже если их колонки почти совпадают.
    3. «Колонки может не быть» не является частью языка. Читатель результата подставляет пустое
    значение для отсутствующей optional-колонки, но на это нельзя полагаться при построении
    запроса: фильтр, список выборки и генерируемое представление называют каждое поле типа.
    4. Движок не читает схему источника, поэтому проверить тип по реальным колонкам при разборе
    он не может. О несовпадении сообщает СУБД, а оформление ошибки называет фильтр, который
    попросил колонку (presentation/card/missing-column-hint).
  trade_off: >-
    Общий тип для нескольких похожих источников короче и позволяет подключать их к одному порту.
    С правилом автор заводит тип под каждый набор колонок и переименовывает тип в источнике и в
    преобразованиях цепочки; после смены типов сборку типов пересобирают при публикации
    (data/row-types/compiled-by-dsc). Несоответствие типа и источника находится только при
    исполнении запроса, а не при разборе отчёта.

alternatives:
  - id: optional-field-columns.optional-means-absent-column
    option: >-
      Считать, что optional означает «колонки может не быть», и научить фильтры и генератор
      представлений обходить такую колонку.
    why: >-
      Движок не знает, есть ли колонка в источнике: пропускать фильтр по всем optional-полям
      значит терять фильтры там, где колонка есть. Это противоречит системе типов, где optional —
      про значение.
  - id: optional-field-columns.check-type-against-source-schema
    option: >-
      Проверять тип по реальным колонкам источника при разборе отчёта.
    why: >-
      Требует соединения с источником во время разбора и чтения схемы; такого механизма в движке
      нет. Может стать отдельным решением.
  - id: optional-field-columns.keep-the-rule-unsaid
    option: Оставить правило невысказанным — код остаётся как есть.
    why: >-
      Автор отчёта не знает, где граница: общий тип с optional-полями выглядит законно и
      расходится с движком молча.

invariants:
  - id: optional-field.optional-is-part-of-type-structure
    rule: >-
      Признак optional входит в структурное равенство типов: типы, отличающиеся только признаком
      у одного поля, не равны.
    enforcement: test
  - id: optional-field.compiled-type-ignores-optional
    rule: >-
      Скомпилированный CLR-тип объявляет все свойства nullable независимо от optional.
    enforcement: test
  - id: optional-field.absent-column-is-empty-when-reading
    rule: >-
      При чтении результата колонка, которой нет в результате, даёт пустое значение для
      optional-поля и ошибку для обязательного.
    enforcement: test
  - id: optional-field.query-names-every-field
    rule: >-
      Фильтр строит условие по полю типа независимо от optional; список колонок генерируемого
      представления содержит все примитивные поля типа независимо от optional.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
implementation_after: []
related:
  - target: data/types/dashflow-type-system
    kind: extends
  - target: data/row-types/compiled-by-dsc
    kind: complements
  - target: data/transform/port-type-inference
    kind: complements
  - target: data/views/managed-views
    kind: complements
  - target: presentation/card/missing-column-hint
    kind: complements
  - target: presentation/filter/filters-as-flow-nodes
    kind: constrains

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/TypeCatalog.fs
        member: TypeCatalog.rowTypesStructurallyEqual
      role: enforces
      invariants:
        - optional-field.optional-is-part-of-type-structure
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/TypedRows/TypedRowsCompiler.cs
        member: TypedRowsCompiler.ClrType
      role: enforces
      invariants:
        - optional-field.compiled-type-ignores-optional
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Data/Acquisition/SqlRowMaterializer.cs
        member: SqlRowMaterializer.ResolveColumnOrdinals
      role: enforces
      invariants:
        - optional-field.absent-column-is-empty-when-reading
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/QueryCompiler.cs
        member: QueryCompiler.AppendBoundFilters
      role: enforces
      invariants:
        - optional-field.query-names-every-field
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/ManagedViews.fs
        member: ManagedViews.columnList
      role: enforces
      invariants:
        - optional-field.query-names-every-field
---

## Где что читает optional

| Место | Как понимает optional |
|---|---|
| `TypeProjector.fs:169` | разбор модификатора поля; переносится в тип как есть |
| `TypeCatalog.fs:48-56` | часть структуры типа: входит в структурное равенство |
| `TypeCatalog.fs:200-204` | не смотрит: порты совместимы по имени типа |
| `TypeInference.fs:414-419` | через структурное равенство: объявленный тип сверяется с выведенным |
| `TypedRowsCompiler.cs:618` | не смотрит: все свойства nullable |
| `RowTypeSchemaBridge.fs:31` | переносится в схему строки как есть |
| `SqlRowMaterializer.cs:24-27` | колонки может не быть: подставляется пустое значение |
| `QueryCompiler.cs:690-706`, `:807-832` | колонка есть: поле попадает в список выборки и в условие фильтра |
| `ManagedViews.fs:74-83`, `:266-274` | колонка есть: поле попадает в список `SELECT` представления |
| `ResolutionLint.cs:354-370` | колонка есть: колонка диаграммы ищется по всем полям типа |

## Пример

Один источник возвращает день, категорию и пик. Другой — то же и ещё момент пика и учётную запись.
Общий тип со словами «а вдруг этих колонок нет» не пишется: у каждого источника свой тип.

```ds
type PeakByCategoryRow
  optional date day
  optional string category
  optional decimal peak
end type

type PeakMomentByCategoryRow
  optional date day
  optional string category
  optional decimal peak
  optional datetime peak_at
  optional string account
end type
```

Здесь `optional` у каждой строки означает одно: значение в этой колонке бывает пустым.

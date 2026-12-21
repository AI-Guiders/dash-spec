---
type: ADR
schema_version: 2
title: "optional — только про пустое значение: тип строки называет колонки, которые источник возвращает"
description: >-
  У признака optional у поля типа строки один смысл: значение может быть пустым. Читатель
  результата требует каждую колонку, названную типом, независимо от признака. Понятия «колонки
  может не быть» нет ни в языке, ни в движке.
status: draft
implementation: >-
  В движке внедрено: читатель результата требует каждую колонку схемы запроса, а схема запроса
  называет поля типа из списка выборки (SqlRowMaterializer.ResolveColumnOrdinals,
  QueryCompiler.ResultSchema; тесты SqlRowMaterializerTests, CardQueryRowSchemaTests). Не переведён
  образец в samples/demo: семь источников описаны одним типом FixtureRow из 25 полей, а
  представления возвращают по 4–6 колонок — такие карточки теперь останавливаются на чтении
  результата.
language: ru-RU
tags: [dashspec, adr, data, types, language]
dod:
  domain: data
  object: types
  decision: optional-field-columns

boundaries:
  why: >-
    В решении о системе типов optional — способ сказать, что значения может не быть
    (data/types/dashflow-type-system). Про колонку источника там ничего нет: типы строк строятся
    по базе, и представление с типом описывают один и тот же набор колонок, поэтому второго
    смысла у признака не бывает. Тем не менее читатель результата был научен прощать
    отсутствующую колонку у optional-поля, семь строк в одном файле, без решения и без теста.
    Остальной движок об этом не узнал: условие фильтра, список выборки и список колонок
    генерируемого представления по-прежнему называют каждое поле типа (QueryCompiler.cs:807-832,
    ManagedViews.fs:74-83). Отчёт, где один тип описывает источники с разным набором колонок,
    читается, пока отсутствующую колонку никто не называет, и падает на ошибке СУБД при первом
    обращении к ней — например, при выборе значения фильтра.
  when: >-
    Применяется к чтению результата запроса по схеме типа строки и к типам, указанным у
    источников и портов потока. Не относится к пустым значениям: читатель не проверяет, что
    обязательное поле не пусто, и скомпилированный CLR-тип объявляет все свойства nullable
    (data/row-types/compiled-by-dsc); это отдельные вопросы. Движок не читает схему источника,
    поэтому соответствие типа и источника проверяется при чтении результата, а не при разборе
    отчёта.
  where:
    include:
      - src/DashSpec.Abstractions/Data/Acquisition/SqlRowMaterializer.cs
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - tests/DashSpec.Core.Tests/SqlRowMaterializerTests.cs
      - tests/DashSpec.Core.Tests/CardQueryRowSchemaTests.cs
      - samples/demo/demo-rows.ds
      - samples/demo/flows/demo-report.ds
    exclude: []

decision:
  what: >-
    1. optional у поля типа строки означает одно: значение может быть пустым.
    2. Каждое поле типа строки — колонка, которую запрос имеет право назвать. Тип, указанный у
    источника, называет только колонки, которые этот источник возвращает.
    3. Запрос карточки выбирает нужные карточке колонки, и схема, с которой читатель читает результат,
    называет ровно их: поля типа из списка выборки, при `*` — весь тип.
    4. Читатель результата требует каждую колонку схемы независимо от optional. Колонки нет в
    результате — ошибка, называющая колонку и тип; признак на ошибку не влияет.
    5. Понятия «колонки может не быть» в языке и в движке нет. Источники с разным набором
    колонок описываются разными типами.
  trade_off: >-
    Несколько похожих источников получают по типу каждый, даже если их колонки почти совпадают;
    общий тип для них не пишется. Движок не читает схему источника, поэтому лишнее поле в типе
    находится при чтении результата, а не при разборе отчёта.

alternatives:
  - id: optional-field-columns.tolerate-absent-optional-column
    option: >-
      Читатель подставляет пустое значение вместо отсутствующей колонки optional-поля.
    why: >-
      У признака появляются два смысла, и движок отвечает на вопрос «есть ли колонка»
      по-разному: читатель — «может не быть», построитель запроса — «есть». Пропустить условие
      фильтра по optional-полю нельзя: там, где колонка есть, фильтр потеряется. Оставить
      условие тоже нельзя: там, где колонки нет, ошибку даёт СУБД. Узнать, какой из случаев
      перед ним, движку неоткуда.
  - id: optional-field-columns.check-the-type-against-the-source
    option: >-
      Проверять тип по реальным колонкам источника при разборе отчёта.
    why: >-
      Находит лишнее поле раньше чтения результата, но требует соединения с источником во время
      разбора и чтения схемы; такого механизма в движке нет. Может стать отдельным решением.

invariants:
  - id: optional-field.absent-column-is-an-error
    rule: >-
      Колонки, названной схемой запроса, нет в результате — ошибка для любого поля, обязательного
      и optional. Сообщение называет колонку и тип.
    enforcement: test
  - id: optional-field.query-schema-names-selected-columns
    rule: >-
      Схема запроса карточки называет поля типа из списка выборки запроса и никакие другие; список
      `*` даёт весь тип.
    enforcement: test
  - id: optional-field.null-value-is-an-empty-cell
    rule: >-
      Пустое значение в колонке читается пустой ячейкой для любого поля, обязательного и
      optional.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
implementation_after: []
related:
  - target: data/types/dashflow-type-system
    kind: extends
  - target: data/row-types/batch-analyzers
    kind: extends
  - target: data/row-types/compiled-by-dsc
    kind: complements
  - target: data/transform/port-type-inference
    kind: complements
  - target: presentation/card/missing-column-hint
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Data/Acquisition/SqlRowMaterializer.cs
        member: SqlRowMaterializer.ResolveColumnOrdinals
      role: enforces
      invariants:
        - optional-field.absent-column-is-an-error
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Data/Acquisition/SqlRowMaterializer.cs
        member: SqlRowMaterializer.ReadRow
      role: enforces
      invariants:
        - optional-field.null-value-is-an-empty-cell
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/QueryCompiler.cs
        member: QueryCompiler.ResultSchema
      role: enforces
      invariants:
        - optional-field.query-schema-names-selected-columns
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardQueryRowSchemaTests.cs
        member: CardQueryRowSchemaTests
      role: enforces
      invariants:
        - optional-field.query-schema-names-selected-columns
        - optional-field.absent-column-is-an-error
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SqlRowMaterializerTests.cs
        member: SqlRowMaterializerTests
      role: enforces
      invariants:
        - optional-field.absent-column-is-an-error
        - optional-field.null-value-is-an-empty-cell
---

## Где что читает optional

| Место | Что делает с признаком |
|---|---|
| `TypeProjector.fs:55-62`, `:146-172` | Разбирает модификатор поля, переносит в тип как есть |
| `TypeCatalog.fs:48-56` | Часть структуры типа: входит в структурное равенство |
| `TypeCatalog.fs:200-204` | Не смотрит: порты совместимы по имени типа |
| `RowTypeSchemaBridge.fs:21-36` | Переносится в схему строки как есть |
| `SqlRowMaterializer.ResolveColumnOrdinals`, `ReadRow` | Не смотрит при поиске колонки: требует каждую колонку схемы; пустое значение даёт пустую ячейку |
| `QueryCompiler.ResultSchema` | Не смотрит: схема запроса — поля типа из списка выборки |
| `QueryCompiler.cs:669-714`, `:773-844`, `:866-883` | Не смотрит: поле типа — колонка, которую запрос имеет право назвать |
| `ManagedViews.fs:74-83` | Не смотрит: все примитивные поля попадают в список выборки представления |
| `TypedRowsCompiler.cs:618-629` | Не смотрит: все свойства nullable |

## Пример

Один источник возвращает день, категорию и пик. Другой — то же и ещё момент пика и учётную
запись. У каждого свой тип; поля в обоих optional, потому что значения бывают пустыми.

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

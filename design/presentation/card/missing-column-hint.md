---
type: ADR
schema_version: 2
title: "Ошибка «нет такой колонки» называет фильтр, который попросил колонку"
description: >-
  Когда СУБД отклоняет запрос карточки из-за отсутствующей колонки, коннектор узнаёт ошибку по
  коду и заменяет её типом движка с именем колонки, а оформитель ошибки называет фильтр, через
  который колонка попала в запрос, и говорит, как поле объявлено в типе строки. Сообщение
  объясняет, откуда взялась колонка, и остаётся прежним, когда объяснять нечего.
status: draft
implementation: >-
  Не внедрено. Сейчас сообщение об ошибке карточки содержит текст СУБД с префиксом
  (RenderErrorFormatter.cs:15-30), а коннекторы отдают исключение СУБД как есть
  (SqlServerConnector.cs:37, PostgresConnector.cs:37). Тестового проекта у коннекторов нет:
  разбор текста сообщения вынесен в тип ошибки и проверяется тестом, проверка кода ошибки в
  коннекторе — несколько строк и проверяется на живом источнике.
language: ru-RU
tags: [dashspec, adr, presentation, card, filter]

dod:
  domain: presentation
  object: card
  decision: missing-column-hint

boundaries:
  why: >-
    Когда СУБД отклоняет запрос карточки из-за отсутствующей колонки, зритель видит текст СУБД с
    префиксом: «Card 'peak_by_category', row type 'PeakByCategoryRow', source
    'example.v_peak_heatmap_by_category': Invalid column name 'account'.» Откуда колонка взялась,
    сообщение не говорит, и автор ищет причину не там. Движок знает ответ в момент ошибки:
    колонку попросил фильтр, привязанный к карточке, а поле объявлено optional в типе строки, хотя
    источник его не возвращает (data/types/optional-field-columns). Ошибку оформляют три места
    (CardRenderService.cs:508, DashboardRefreshCoordinator.cs:249 и :360), и в первом из них уже
    есть документ, определения фильтров и эффективная карточка.
  when: >-
    Применяется к ошибке исполнения запроса карточки, когда СУБД сообщает, что колонки нет: SQL
    Server — ошибка 207 (learn.microsoft.com, MSSQLSERVER_207), PostgreSQL — SQLSTATE 42703
    undefined_column (postgresql.org, Appendix A). Не применяется к другим ошибкам запроса и к
    случаю, когда результат не содержит колонки, нужной обязательному полю: там читатель сам
    называет колонку и тип (SqlRowMaterializer.cs:39-51). Когда оформитель вызван без документа,
    сообщение остаётся как было.
  where:
    include:
      - connectors/DashSpec.Connector.SqlServer/SqlServerConnector.cs
      - connectors/DashSpec.Connector.Postgres/PostgresConnector.cs
      - src/DashSpec.Abstractions/Data/Acquisition/DashSpecMissingColumnException.cs
      - src/DashSpec.Execution.Runtime/RenderErrorFormatter.cs
      - src/DashSpec.Surface.Blazor/Services/Rendering/CardRenderService.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/DashboardRefreshCoordinator.cs
      - tests/DashSpec.Core.Tests/RenderErrorFormatterTests.cs
    exclude:
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs

decision:
  what: >-
    1. Коннектор узнаёт ошибку «нет такой колонки» по коду, а не по тексту: SQL Server — номер
    207, PostgreSQL — SQLSTATE 42703. Он заменяет исключение СУБД типом движка
    DashSpecMissingColumnException, внутри которого остаются исходное исключение и имя колонки.
    Имя колонки извлекается из текста сообщения СУБД; если извлечь его не удалось, имя пустое.
    Другие ошибки запроса коннектор не трогает.
    2. Оформитель ошибки (RenderErrorFormatter) не знает о СУБД. Получив ошибку движка с именем
    колонки, он ищет среди фильтров, привязанных к карточке (включая раскрытый bind dashboard и
    локальные фильтры), фильтры, чья колонка совпадает с именем, и добавляет к сообщению
    объяснение: через какие фильтры колонка попала в запрос, как поле объявлено в типе строки и
    что сделать. Без имени колонки, без совпавшего фильтра или без документа сообщение остаётся
    как было.
    3. Объяснение различает два случая. Поле объявлено optional: в типе строки оно optional, но
    источник его не возвращает — завести для источника тип без этого поля или снять привязку
    фильтра с карточки. Поле обязательное: тип строки объявляет колонку, а источник её не
    возвращает — привести тип или источник в соответствие.
    4. Оформитель ошибки получает документ и определения фильтров необязательными аргументами;
    все три места передачи ошибки передают их.
    5. Объяснение — не диагноз. Ошибка 207 возникает и по другим причинам: опечатка в имени,
    другой регистр при чувствительной к регистру сортировке, псевдоним в другой части запроса.
    Поэтому текст говорит, через что колонка попала в запрос, а не в чём причина.
  trade_off: >-
    Имя колонки извлекается из текста сообщения СУБД, потому что ни один из коннекторов не отдаёт
    его отдельным полем. Распознаются английские тексты сообщений; при локализованном тексте
    ошибка узнаётся по коду, но имя остаётся пустым и объяснение не добавляется. Текст сообщения
    PostgreSQL в документации не приведён: образец для него взят из практики и закрепляется
    тестом на фиксированном сообщении. Коннекторы — плагины: правило добавляет каждому
    SQL-коннектору несколько строк, и новый SQL-коннектор должен повторить их сам.

alternatives:
  - id: missing-column-hint.parse-the-message-in-the-formatter
    option: >-
      Оставить коннекторы как есть и разбирать текст сообщения СУБД в оформителе ошибки.
    why: >-
      Оформитель начинает знать тексты всех СУБД, а тексты локализуются. Документация PostgreSQL
      прямо советует узнавать ошибку по коду (postgresql.org, Appendix A).
  - id: missing-column-hint.leave-the-message-as-is
    option: Ничего не менять.
    why: >-
      Автор отчёта не видит, откуда взялась колонка, и ищет причину не там.
  - id: missing-column-hint.check-the-type-at-parse-time
    option: >-
      Проверять тип строки по реальным колонкам источника при разборе отчёта.
    why: >-
      Ловит ошибку раньше и точнее, но требует соединения с источником во время разбора; это
      отдельное решение (data/types/optional-field-columns).
  - id: missing-column-hint.skip-the-filter-silently
    option: >-
      Пропускать условие фильтра по колонке, которой источник не возвращает.
    why: >-
      Узнав об отсутствии колонки только после ошибки СУБД, движок не знает, нужно ли было
      фильтровать; тихий пропуск показывает данные без наложенного фильтра.

invariants:
  - id: missing-column-hint.connector-recognises-by-code
    rule: >-
      SQL-коннектор заменяет ошибку «нет такой колонки» на DashSpecMissingColumnException по коду
      ошибки: SQL Server — 207, PostgreSQL — 42703. Другие ошибки запроса проходят без
      изменений.
    enforcement: manual
  - id: missing-column-hint.column-name-is-read-from-the-message
    rule: >-
      Имя колонки читается из текста сообщения по образцам «Invalid column name '…'.» и
      «column "…" does not exist»; если образец не найден, имя пустое.
    enforcement: test
  - id: missing-column-hint.names-the-filter-and-the-field
    rule: >-
      Если колонка из ошибки совпадает с колонкой фильтра, привязанного к карточке, сообщение
      называет каждый такой фильтр, поле, тип строки и объявлено ли поле optional.
    enforcement: test
  - id: missing-column-hint.required-field-has-its-own-wording
    rule: >-
      Для поля, объявленного в типе без optional, сообщение говорит, что тип объявляет колонку, а
      источник её не возвращает.
    enforcement: test
  - id: missing-column-hint.silent-when-nothing-to-explain
    rule: >-
      Без имени колонки, без совпавшего фильтра, без документа, при другой ошибке запроса и когда
      колонку просит не фильтр, сообщение совпадает с прежним.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
implementation_after: []
related:
  - target: data/types/optional-field-columns
    kind: complements
  - target: language/card/bind-only-filters
    kind: complements
  - target: presentation/filter/filters-as-flow-nodes
    kind: complements

code_correspondence:
  anchors: []
---

## Пример

Карточка привязана к фильтру учётной записи через `bind dashboard`; в типе строки поле `account`
объявлено optional, а представление его не возвращает. Зритель выбирает значение фильтра.

Сейчас:

```text
Card 'peak_by_category', row type 'PeakByCategoryRow', source 'example.v_peak_heatmap_by_category': Invalid column name 'account'.
```

По решению — к этому тексту добавляется одна строка:

```text
Column 'account' reached the query through filter 'account' ("Account"). Row type 'PeakByCategoryRow' declares it optional, but the source does not return it. Give this source a row type without 'account', or unbind the filter from the card.
```

Если поле в типе обязательное, вторая строка другая:

```text
Column 'account' reached the query through filter 'account' ("Account"). Row type 'PeakByCategoryRow' declares it, but the source does not return it. Align the row type with the source, or unbind the filter from the card.
```

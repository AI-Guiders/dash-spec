---
type: ADR
schema_version: 2
title: "SQLite landing zone — мульти-источник через локальную файл-БД"
description: >-
  Файловые источники (csv, xlsx, json) нормализуются на сборке отчёта в таблицы локальной
  SQLite-базы и входят через существующую db-first модель — коннектор, провайдер и row type — без
  новых понятий в языке.
status: draft
implementation: >-
  Запланировано, в коде ничего нет. Проверено на момент переезда: в connectors/ лежат только
  SqlServer, Postgres и WitDb; команды `ingest` в dsc нет (есть `validate`, `build types|bundle|views`,
  `generate types`, `doc` — src/DashSpec.Cli/Program.cs); `SqlDialectParser.parse` значение `sqlite`
  отвергает, бэкенда sqlite нет (папка Dialects), `ManagedViewsEmitter` умеет DDL только tsql и
  postgres; грамматика при этом ожидает `sqlite` среди значений `sqldialect`
  (src/DashSpec.Modeling.Parse/Syntax/GrammarGraphTransitions.fs). План исходника: 1) SQLite-коннектор
  — read-only провайдер (query + provider infer), регистрация в динамической загрузке; 2) dsc
  ingest: csv/xlsx → таблицы landing-файла, атомарная подмена файла, --dialect для типов колонок;
  3) диалект sqlite в эмиттере ManagedViews (flat VIEW only); 4) демо на csv + xlsx-источниках
  end-to-end. Существующее для сравнения: `datasource xlsx file …` читается через SQL Server
  OPENROWSET и требует `sqldialect = tsql` (data/sql-dialect/datasource-and-dialect).
language: ru-RU
tags: [dashspec, adr, connectors, sqlite]

dod:
  domain: data
  object: connectors
  decision: sqlite-landing-zone

boundaries:
  why: >-
    Источники DashSpec сегодня — SQL Server, Postgres, Xlsx-файл. Файловый мир (csv/xlsx/json)
    входит в модель неровно: Xlsx живёт отдельным kind'ом, csv — никак. При этом весь compile- и
    read-пайплайн уже db-first: карточки читают таблицы и вьюхи, композитные источники компонуются
    server-side (`data/transform/db-transforms-full-coverage` §1), managed views публикуют
    детерминированный DDL (`data/views/managed-views`). SQLite живёт одним файлом и даёт
    возможность не строить мосты «движок ↔ формат», а нормализовать вход: любой файл превращается
    в таблицу в локальной файл-БД ещё на сборке отчёта.
  when: >-
    Применяется к подключению файловых источников (csv, xlsx, json) к отчёту через локальную
    файл-БД — в том числе для отчётов без сервера БД (демо, онбординг новых пользователей).
  where:
    include:
      - connectors/**
      - src/DashSpec.Cli/Program.cs
      - src/DashSpec.Modeling.Parse/DataFlow/ManagedViews.fs
    exclude: []

decision:
  what: >-
    Новая команда `dsc ingest <файл…> --into <report>.sqlite`: csv/xlsx/json конвертируются в
    таблицы SQLite-файла силами самого приложения. Landing-файл — build-артефакт, а не источник:
    лежит в проекте рядом со спекой, как сборки `DashSpec.TypedRows.<unit_id>.dll`
    (`data/row-types/compiled-by-dsc`) и `views/*.sql` (`data/views/managed-views`). Источник `.ds`
    объявляет `from table <name>` / provider `sqlite` — компилятор не различает, чем является
    таблица: файлом, сервером или landing-зоной. Запись — только на сборке, один писатель на
    build-шаге; при просмотре отчёта записи в БД нет, соединение открывается `Mode=ReadOnly`;
    свежесть данных = пересборка файла: билд пишет в новый файл и подменяет его атомарно (rename),
    читатели продолжают видеть цельный предыдущий файл до подмены. Коннектор — обычный
    динамический плагин, грузится как SqlServer/Postgres из `connectors/`; парсеры форматов
    (csv/xlsx/json) — тело ingest-команды коннектора; типы колонок маппятся в собственную динамику
    SQLite, контрактом схемы остаётся row type из `.ds` — его проверяет compile (RowTypeAnalyzer),
    расхождение landing-таблицы со спекой ловится при компиляции, а не на зрителе. Диалект sqlite в
    эмиттере: `dsc build views --dialect sqlite` — `CREATE VIEW` без параметров (iTVF в SQLite
    нет), параметризованные цепочки остаются на плоских VIEW, фильтры едут outer WHERE (predicate
    pushdown) — для landing-файла это штатный путь, не деградация; composite SQL работает как есть:
    композит компонуется внутри одной БД.
  trade_off: >-
    Данные верны на момент сборки: живых запросов к файлу нет. Парсеры форматов — поверхность
    коннектора: каждый новый формат означает код парсинга и маппинга типов.

alternatives: []

invariants:
  - id: landing-zone.write-only-on-build
    rule: >-
      Запись в landing-БД выполняет один писатель и только на build-шаге; при просмотре отчёта
      записи нет — соединение открывается `Mode=ReadOnly`.
    enforcement: manual
  - id: landing-zone.atomic-file-swap
    rule: >-
      Билд пишет в новый файл и подменяет его атомарно (rename); читатели видят цельный предыдущий
      файл до подмены.
    enforcement: manual
  - id: landing-zone.row-type-is-schema-contract
    rule: >-
      Контракт схемы — row type из `.ds`; расхождение landing-таблицы со спекой ловится при
      компиляции, а не на зрителе.
    enforcement: manual
  - id: landing-zone.connector-is-ordinary-plugin
    rule: >-
      SQLite-коннектор грузится как SqlServer/Postgres из `connectors/`; парсеры форматов — тело
      ingest-команды коннектора.
    enforcement: manual
  - id: landing-zone.landing-file-is-build-artifact
    rule: >-
      Landing-файл — обычный артефакт сборки, как `DashSpec.TypedRows.dll` и `views/*.sql`;
      компилятор не различает, чем является таблица.
    enforcement: manual
  - id: landing-zone.sqlite-dialect-flat-views
    rule: >-
      `dsc build views --dialect sqlite` эмитит `CREATE VIEW` без параметров; параметризованные
      цепочки остаются на плоских VIEW, фильтры едут outer WHERE.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/syntax/single-unit-file-type
    kind: complements
  - target: data/row-types/compiled-by-dsc
    kind: complements
  - target: data/views/managed-views
    kind: complements
  - target: data/transform/db-transforms-full-coverage
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/ManagedViews.fs
        member: ManagedViews
      role: subject
      invariants: [landing-zone.sqlite-dialect-flat-views]
    - anchor:
        family: code
        file: src/DashSpec.Cli/Program.cs
        member: BuildViews
      role: subject
      invariants: [landing-zone.sqlite-dialect-flat-views]
---

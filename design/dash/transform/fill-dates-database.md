---
type: ADR
schema_version: 2
title: "Transform `fill_dates` на стороне БД — отложено"
description: >-
  Database-вариант `fill_dates` с рядом дат в SQL; отложен до появления CTE-хука в
  диалектных бэкендах и до реальной нагрузки, где runtime-достройка дорога.
status: draft
implementation: "deferred — кода нет, решение не принято"
language: ru-RU
tags: [dashspec, adr, dashflow, transform, database]

dod:
  domain: dash
  object: transform
  decision: fill-dates-database

boundaries:
  why: >-
    Runtime-вариант (`dash/transform/fill-dates`) читает весь батч и умножает его на число
    дат. На больших выборках ряд дат дешевле построить в запросе (`LEFT JOIN` на спайн
    дат), как ADR-0125 перечисляет «date-spine» среди узлов, которые пока заставляют
    писать view вручную.
  when: >-
    Рассматривается, когда появится выборка, где runtime-достройка заметно дорога, и когда
    диалектные бэкенды получат средство строить подзапрос или CTE перед основным
    `SELECT`. Пока не применяется.
  where:
    include:
      - src/DashSpec.Abstractions/Query/ISqlDialectBackend.cs
      - src/DashSpec.Execution.Compilation/Dialects/**
      - src/DashSpec.Modeling.Parse/DataFlow/FilterFlowHoisting.fs
      - src/DashSpec.Modeling.Parse/stdlib/transforms/database/**

decision:
  what: >-
    Объявить второе исполнение `fill_dates` с `locality = database`: `QueryCompiler` строит
    ряд дат периода и присоединяет к нему данные `LEFT JOIN`. Для автора `.ds` ничего не
    меняется: тот же шаг, те же параметры. Ряд дат строится в каждом диалекте по-своему
    (рекурсивный CTE в T-SQL, `generate_series` в Postgres, рекурсивный CTE в SQLite),
    поэтому нужен новый метод в `ISqlDialectBackend` или отдельный хук сборки `FROM`.
  trade_off: >-
    Меньше строк через соединение и меньше работы в рантайме, но три диалектные
    реализации, новый контракт бэкенда и зависимость от порядка с `to_zone`: узел
    `database` стоит до перевода в зону отчёта и считает календарные дни в UTC, поэтому
    границы периода по краям могут расходиться с runtime-версией.

alternatives:
  - id: keep-runtime-only
    option: Остаться на runtime-варианте и не строить database-узел.
    why: >-
      Допустимо, пока нагрузка небольшая; решение отложено, а не отклонено.
  - id: calendar-table
    option: Завести календарную таблицу в схеме и присоединять её во view.
    why: >-
      Календарь живёт в БД вне `.ds`, а период и шаг известны только отчёту.

invariants:
  - id: fill-dates-db.same-surface
    rule: >-
      Автор пишет один и тот же шаг `fill_dates` независимо от места исполнения; смена
      локальности не меняет `.ds`.
    enforcement: manual
  - id: fill-dates-db.parity-with-runtime
    rule: >-
      На одинаковых данных database- и runtime-исполнения дают одинаковый набор строк
      после перевода в зону отчёта.
    enforcement: test

supersedes: []
superseded_by: []
depends_on:
  - dash/transform/fill-dates
related:
  - target: dash/transform/fill-dates
    kind: extends
  - target: design/DASHSPEC-ADR-0125-dashspec-managed-views
    kind: complements

code_correspondence:
  anchors: []
---

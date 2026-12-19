---
type: ADR
schema_version: 2
title: "SSOT проводки фильтров клика"
description: >-
  Одна декларация — один источник правды: бинд клика сам задаёт область оверлея, а бинд на
  несуществующий фильтр — ошибка при загрузке, а не тихий пустой drill.
status: accepted
implementation: "реализовано; оба правила закрыты тестами (см. code_correspondence)"
language: ru-RU
tags: [dashspec, adr, filter]

dod:
  domain: presentation
  object: filter
  decision: click-wiring-ssot

boundaries:
  why: >-
    Фильтр клика (`set app_name=y` в `on click`) доходил до SQL через две независимые декларации —
    определение фильтра и привязку фильтра к слоту в data flow, — и обе проваливались молча. Бинд
    на несуществующий фильтр оверлей пропускал: drill без фильтра и без заголовка, ни одной
    ошибки (кейс `vendor_name` на вкладке «Пользователи»). Фильтр без строчки в data flow не
    попадал в WHERE: drill показывал неотфильтрованные тоталы, а заголовок заполнялся и маскировал
    баг (кейс `app_name` там же). Два тихих провала в подсистеме фильтров за одну сессию.
  when: >-
    Применяется к биндам `set` и `drill` обработчиков клика. Data flow остаётся источником правды
    для сессионных фильтров (тулбар), а не для кликовых. Строчка
    `app_name -> [app_name] users` в спеке остаётся допустимой (сессионная семантика), но больше
    не является обязательным условием для кликового drill.
  where:
    include:
      - src/DashSpec.Execution.Runtime/ClickBindingAnalyzer.cs
      - src/DashSpec.Execution.Runtime/CardCellDrillOverlay.cs
      - src/DashSpec.Execution.Compilation/QueryCompiler.cs
      - tests/DashSpec.Core.Tests/CardClickBehaviourTests.cs
      - tests/DashSpec.Core.Tests/QueryCompilerTests.cs
    exclude: []

decision:
  what: >-
    Бинд клика — собственная область оверлея: оверлей применяется к запросу слота, если фильтр
    есть в его строчном типе, независимо от привязки в data flow (`CardCellDrillOverlay.FilterNames`
    и объединение в `QueryCompiler.AppendBoundFilters`). Неизвестный бинд — ошибка парса:
    `ClickBindingAnalyzer` (фаза валидации документа) требует, чтобы каждый бинд `set` / `drill`
    ссылался на объявленный фильтр, — громко, на загрузке, а не тихо на рендере.
  trade_off: >-
    Порядок типизации сохраняется и делится на три контракта: строчный тип — контракт формы,
    бинд клика — контракт области оверлея, data flow — контракт сессионных фильтров. Защита от
    неверной формы остаётся прежней — скип по строчному типу: фильтр, чьей колонки нет в типе
    строки слота, к его запросу не применяется.

alternatives: []

invariants:
  - id: click-wiring.bind-is-overlay-scope
    rule: >-
      Оверлей клика применяется к запросу слота, когда его фильтр есть в строчном типе слота, —
      с привязкой в data flow или без неё.
    enforcement: test
  - id: click-wiring.unknown-bind-fails-load
    rule: >-
      Каждый бинд `set` / `drill` ссылается на объявленный фильтр; неизвестный бинд падает на
      валидации при загрузке документа.
    enforcement: test
  - id: click-wiring.session-filters-stay-in-flow
    rule: >-
      Data flow остаётся источником правды для сессионных фильтров; решение меняет только кликовые.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/filter/click-set-target-scope
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ClickBindingAnalyzer.cs
        member: ClickBindingAnalyzer.Validate
      role: enforces
      invariants: [click-wiring.unknown-bind-fails-load]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardCellDrillOverlay.cs
        member: CardCellDrillOverlay.FilterNames
      role: enforces
      invariants: [click-wiring.bind-is-overlay-scope]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/QueryCompiler.cs
        member: QueryCompiler.AppendBoundFilters
      role: enforces
      invariants: [click-wiring.bind-is-overlay-scope]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardClickBehaviourTests.cs
        member: Parse_on_click_unknown_bind_filter_fails_validation_loudly
      role: enforces
      invariants: [click-wiring.unknown-bind-fails-load]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/QueryCompilerTests.cs
        member: Compile_overlay_applies_even_without_flow_binding
      role: enforces
      invariants: [click-wiring.bind-is-overlay-scope]
---

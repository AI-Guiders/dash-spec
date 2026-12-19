---
type: ADR
schema_version: 2
title: "Default flow wiring — компилятор синтезирует линейные дуги карточек"
description: >-
  Линейная проводка карточки синтезируется компилятором по однозначному правилу; `data flow`
  остаётся сахаром для нелинейных случаев, а неоднозначность — парс-ошибка, не угадывание.
status: accepted
implementation: >-
  Реализовано: `ReportScopeDataFlowApplicator.synthesizeDefaultWiring`
  (src/DashSpec.Modeling.Parse/Document); тесты `DefaultFlowWiringTests` — карточка без
  flow-блока получает дефолтную дугу, несколько источников — громко, явный report flow сильнее
  синтеза, карточка без проводки и без подключённого flow — громко. Расхождение: линт «явный
  `data flow`, совпадающий с синтезируемым, — избыточный» в коде не найден.
language: ru-RU
tags: [dashspec, adr, data, dataflow, dashflow, sugar]

dod:
  domain: data
  object: dataflow
  decision: default-flow-wiring

boundaries:
  why: >-
    Карточка обязана объявлять проводку данных явно (`CardParser`: «Card requires data flow
    wiring, report/page data flow, or use <card-preset>»). На живом корпусе отчётов четыре
    карточки в overview — четыре `data flow`-блока, и все четыре — одна и та же линейная дуга
    `src [rows] -> [rows] <slot>`. Автор (человек или агент) пишет руками то, что компилятор
    выводит из уже декларированного за один шаг: источник известен (скоуп потока), слот известен
    (`view`/`diagram ref`), типы строки известны (каталог типов,
    `language/document/import-namespaces`). Для фильтров та же болезнь уже решена
    (`presentation/filter/filters-as-flow-nodes`): рёбра графа синтезирует компилятор. Здесь та
    же механика, ещё проще — нет каскадов, нет доменов, нет reduce-инстансов.
  when: >-
    Применяется к карточке без своего `data flow` и без унаследованного карточного пресета.
    Ветвления остаются явными по определению: group_by-ветки
    (`data/transform/group-by-branch`, `[raw]`/`[grouped]`), мульти-портовые слоты, drill-цели,
    карточки с несколькими источниками. Явный `data flow` полностью отключает синтез для этой
    карточки.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Document/ReportScopeDataFlowApplicator.fs
      - src/DashSpec.Modeling.Parse/Card/CardParser.fs
      - tests/DashSpec.Modeling.Parse.Tests/DefaultFlowWiringTests.fs
    exclude: []

decision:
  what: >-
    Линейная проводка карточки синтезируется компилятором; `data flow` — сахар для нелинейных
    случаев. SSOT не меняется: граф потока остаётся единственной моделью в IR; синтез — фаза
    компиляции (как `FilterFlowSynthesis`), дефолтная дуга материализуется в тот же граф, и
    отдельной «неявной» модели не возникает. Правило синтеза однозначное: дуга
    `[rows] -> [rows] card.<id>.<slot>` синтезируется, когда одновременно карточка не объявляет
    свой `data flow` и не наследует карточный пресет; в скоупе потока ровно один источник
    (report flow или подключённый `use flow`); у карточки ровно один diagram-слот без
    payload-строк; тип строки источника совместим со входом слота. Неоднозначность — loud, не
    угадывание: два источника, два слота, switch-слот с payload, несовпадение типов —
    парс-ошибка «declare data flow» с перечислением того, что именно неоднозначно; компилятор не
    подбирает источник по колонкам и не ранжирует кандидатов. Явный flow всегда сильнее:
    заявленный `data flow` полностью отключает синтез для этой карточки (никаких «дефолт плюс
    довесок»). Линейная карточка становится `card / diagram ref / view` — без блока flow.
    Диагностика неоднозначности называет всех кандидатов (источники, слоты) — это не подсказка к
    угадыванию, а материал для явного объявления.
  trade_off: ""

alternatives:
  - id: keep-explicit-wiring
    option: Оставить как есть.
    why: >-
      Цена — постоянный бойлерплейт на каждый линейный случай; для агентов синтаксис рёбер —
      лишний класс ошибок (порядок портов, алиасы, квалификаторы).
  - id: smart-source-matching
    option: Умный подбор источника (по совпадению колонок, по именам).
    why: >-
      Магия в духе Metabase (`data/transform/group-by-branch`); тихие совпадения хуже
      loud-ошибки.
  - id: wiring-presets
    option: Пресеты проводки (`use wiring <preset>`).
    why: >-
      Меньше покрытия, ещё одна сущность; правило синтеза проще и покрывает тот же массовый
      случай.

invariants:
  - id: default-flow.single-unambiguous-rule
    rule: >-
      Дуга `[rows] -> [rows] card.<id>.<slot>` синтезируется, когда у карточки нет своего
      `data flow` и пресета, в скоупе ровно один источник, ровно один diagram-слот без
      payload-строк и тип строки источника совместим со входом слота.
    enforcement: test
  - id: default-flow.ambiguity-is-loud
    rule: >-
      Два источника, два слота, switch-слот с payload или несовпадение типов — парс-ошибка с
      перечислением кандидатов; компилятор не угадывает.
    enforcement: test
  - id: default-flow.explicit-flow-wins
    rule: >-
      Заявленный `data flow` полностью отключает синтез для этой карточки.
    enforcement: test
  - id: default-flow.graph-stays-single-model
    rule: >-
      Дефолтная дуга материализуется в тот же граф потока; отдельной «неявной» модели в IR нет.
    enforcement: manual
  - id: default-flow.redundant-flow-lint
    rule: >-
      Явный `data flow`, совпадающий с синтезируемым, помечается как избыточный.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/filter/filters-as-flow-nodes
    kind: extends
  - target: data/transform/group-by-branch
    kind: complements
  - target: language/document/import-namespaces
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportScopeDataFlowApplicator.fs
        member: synthesizeDefaultWiring
      role: enforces
      invariants:
        - default-flow.single-unambiguous-rule
        - default-flow.explicit-flow-wins
        - default-flow.graph-stays-single-model
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardParser.fs
        member: CardParser
      role: subject
      invariants: [default-flow.ambiguity-is-loud]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DefaultFlowWiringTests.fs
        member: "card without any flow block synthesizes the default arc"
      role: enforces
      invariants: [default-flow.single-unambiguous-rule]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DefaultFlowWiringTests.fs
        member: "several sources stay loud - no guessing"
      role: enforces
      invariants: [default-flow.ambiguity-is-loud]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DefaultFlowWiringTests.fs
        member: "explicit report data flow wins over synthesis"
      role: enforces
      invariants: [default-flow.explicit-flow-wins]
---

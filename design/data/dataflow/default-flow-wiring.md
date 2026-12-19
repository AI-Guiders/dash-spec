---
type: ADR
schema_version: 2
title: "Default flow wiring — компилятор синтезирует линейные дуги карточек"
description: >-
  Линейная проводка карточки синтезируется компилятором по однозначному правилу; `data flow`
  остаётся сахаром для нелинейных случаев, а неоднозначность — парс-ошибка, не угадывание.
status: accepted
implementation: >-
  Реализовано: `ReportScopeDataFlowApplicator.synthesizeDefaultWiring` (private,
  src/DashSpec.Modeling.Parse/Document/ReportScopeDataFlowApplicator.fs) — кандидат: нет пресета
  (`use <card-preset>`), нет входа потока на карточке и на единственном слоте, на слоте нет источника данных карточного пресета и payload-строк; ровно один источник в подключённом потоке → вход слота
  `(NodeId = id источника, PortName = DefaultOutputPort источника или его OutputPort)`; иначе
  (ноль или несколько источников) — `DashSpecParseException` «default flow wiring is ambiguous — the
  connected flow has N sources (…)» со списком источников; слот кандидата без проводки — ошибка
  `validateCards` «no module data flow (report/page/card data flow -> card.<id>.<slot>)». Тесты —
  tests/DashSpec.Modeling.Parse.Tests/DefaultFlowWiringTests.fs: `card without any flow block
  synthesizes the default arc`, `several sources stay loud - no guessing`, `explicit report data flow
  wins over synthesis`, `card without wiring and without a connected flow stays loud` (последние два
  проверяют только отказ, без текста ошибки). Отличие от текста решения — см. «Изменено по коду»
  ниже: совместимость типа строки источника со входом слота код не проверяет, два слота и слот с
  payload дают общую ошибку «no module data flow», а не перечень кандидатов. Линт «явный `data flow`,
  совпадающий с синтезируемым, — избыточный» в коде не найден (поиск «redundant» / «избыточн» по
  src/DashSpec.Modeling.Parse, Modeling.Core, Execution.Runtime, Execution.Compilation — пусто);
  правило `default-flow.redundant-flow-lint` не внедрено.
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
    отдельной «неявной» модели не возникает. Правило синтеза однозначное: вход слота
    синтезируется, когда одновременно карточка не объявляет свою проводку (нет входа потока на
    карточке и на слоте, нет источника данных карточного пресета на слоте) и не наследует карточный пресет; в подключённом
    потоке ровно один источник; у карточки ровно один diagram-слот без payload-строк. Вход
    синтезируется как `(id источника, default output порт источника)` — порт по умолчанию или
    единственный output. Неоднозначность — loud, не угадывание: ноль или несколько источников —
    парс-ошибка «declare data flow explicitly» с перечислением источников; карточка вне условий
    (два слота, слот с payload без входов) без явной проводки — парс-ошибка «no module data flow» на
    каждый непроводенный слот; компилятор не подбирает источник по колонкам и не ранжирует
    кандидатов. Явный flow всегда сильнее: заявленный `data flow` (report, page или карточки)
    проводит слот до синтеза, и такой слот синтезом не трогается (никаких «дефолт плюс довесок»).
    Линейная карточка обходится без блока flow. Диагностика нескольких источников называет
    всех кандидатов-источники — это не подсказка к угадыванию, а материал для явного объявления.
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
      Вход слота синтезируется, когда у карточки нет своей проводки и пресета, в подключённом потоке
      ровно один источник и ровно один diagram-слот без payload-строк и без источника данных карточного пресета; вход —
      `(id источника, default output порт источника либо его единственный output)`.
    enforcement: test
  - id: default-flow.ambiguity-is-loud
    rule: >-
      Ноль или несколько источников — парс-ошибка с перечислением источников («declare data flow
      explicitly»); карточка вне условий без явной проводки — парс-ошибка «no module data flow» на
      каждый слот; компилятор не угадывает.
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

## Правило синтеза

**Изменено по коду (отдельного решения нет).** Было: дуга `[rows] -> [rows] card.<id>.<slot>`
синтезируется только при совместимости типа строки источника со входом слота, а несовпадение типов,
два слота и switch-слот с payload — парс-ошибка «declare data flow» с перечислением кандидатов.
Стало: `ReportScopeDataFlowApplicator.synthesizeDefaultWiring`
(src/DashSpec.Modeling.Parse/Document/ReportScopeDataFlowApplicator.fs) проверяет только условия
кандидата (нет пресета, нет входа потока на карточке и слоте, один слот без payload-строк и без
источника данных карточного пресета) и число источников; тип строки не проверяет, порт берёт из `DefaultOutputPort` /
`OutputPort` источника. Ноль или несколько источников — ошибка «default flow wiring is ambiguous —
the connected flow has N sources (…)» со списком источников. Карточка с двумя слотами или со слотом,
где payload без входов, кандидатом не становится и получает от `validateCards` общую ошибку
«no module data flow» на каждый непроводенный слот — без перечня кандидатов.

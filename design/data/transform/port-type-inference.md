---
type: ADR
schema_version: 2
title: "Transform port type inference — компилятор выводит типы портов трансформеров из входных рёбер и алгебры шагов"
description: >-
  Язык `.ds` остаётся строго и статически типизированным: `source` явно декларирует входной row-type, а типы
  портов и промежуточные `RowTypeDef` стандартных трансформеров выводятся компилятором по правилам
  реляционной алгебры.
status: accepted
implementation: >-
  Ядро реализовано: модуль `TypeInference` (src/DashSpec.Modeling.Parse/DataFlow/TypeInference.fs) —
  `inferScope` (обход трансформеров в топологическом порядке), `applyStep`, `resolveCompositeSources`
  (тип композитного источника), `baseNameForEffect`; контракт — `TransformTypeEffect` в
  `TransformDeclarations` (src/DashSpec.Modeling.Core), поле `type_effect` разбирает
  `TransformDeclarationParser` (нет поля — `opaque`); все объявленные в stdlib шаги поле несут. Вывод по
  шагам работает для `identity` и `projection` (`summarize`: поле `by` + колонка `value`); `extend`,
  `compose`, `require_equal` как эффекты шага не достигаются — таких шагов в словаре нет, шаг с таким
  эффектом ведёт себя как `opaque` (без явного типа выхода — DFLOW011); для композитных источников join
  объединяет поля сторон (конфликтующие имена правой стороны получают префикс `r.`), union требует
  структурного равенства (DFLOW013). Имена: `<Stem>SummaryRow` / `<Stem>By<By>Row`,
  `<Stem>ExtendedRow` / `<Stem><Col>Row`, `<Stem>OutRow`, `<L>Join<R>Row` / `<L>Union<R>Row`; коллизия —
  суффикс после `Row` (`…Row2`, `…Row3`). Диагностики: DFLOW010 (объявленный выход не совпал с
  выведенным), DFLOW011, DFLOW012 (вывод невозможен), DFLOW013. Тесты —
  tests/DashSpec.Modeling.Parse.Tests/TypeInferenceTests.fs. Не внедрены: контрактный тест stdlib
  «эффект ↔ фактический батч»; обязательность типа у листового источника проверяется только для сторон
  композита. Отличия от текста решения — абзацы «Изменено по коду» в теле.
language: ru-RU
tags: [dashspec, adr, data]

dod:
  domain: data
  object: transform
  decision: port-type-inference

boundaries:
  why: >-
    Сегодня каждый `transformer` в `module flow` обязан вручную объявлять блок `ports` с явными типами входа и
    выхода. Пока трансформ в цепочке был один (`to_zone` с `T_out = T_in`), дублирование имени типа трижды
    было терпимым шумом. С переходом к managed views (`data/views/managed-views`) и полному покрытию
    реляционной алгебры в `Std.Transformations.Database` (`summarize`, `order`, `window`, `join`, `union`;
    `data/transform/db-transforms-full-coverage`) цепочка внутри `module flow` становится многошаговым
    конвейером `source -> join -> summarize -> window -> to_zone`. Если на каждом промежуточном шаге
    требовать от автора (человека или агента) вручную объявлять отдельный `type Step1Row`, `type Step2Row`,
    `type Step3Row` в `module types` и прописывать `ports` у каждого узла, то автор вынужден руками
    пересчитывать схему промежуточных проекций, которую компилятор уже знает детерминированно из входного
    типа и параметров трансформации, а любое добавление колонки в `summarize` или `window` требует
    синхронной правки 2–3 промежуточных объявлений `type`. Ровно эту проблему для дуг карточек решило
    решение о потоке по умолчанию (`data/dataflow/default-flow-wiring`: «автор пишет руками то, что
    компилятор выводит из уже декларированного за один шаг»), а `dsc build types`
    (`data/row-types/compiled-by-dsc`) уже компилирует `RowTypeDef` из модели в CLR-классы `TypedRows.dll`.
  when: >-
    Применяется к узлам `transformer` в `module flow`: если блок `ports` опущен (или опущены типы потоков в
    `ports`), компилятор проходит по топологически отсортированному ДАГу потока от `source`-узлов и вычисляет
    `T_in` и `T_out` каждого шага по декларированному type-effect'у трансформа. Не выводится тип листового
    `source` (внешняя граница с БД — явно типизирован; тип композитного источника выводится —
    `data/transform/db-transforms-full-coverage`) и типы узлов с контрактом `opaque`. Добавление шестого
    комбинатора — отдельное ADR, не «походя».
  where:
    include:
      - src/DashSpec.Modeling.Parse/DataFlow/TypeInference.fs
      - src/DashSpec.Modeling.Parse/DataFlow/DataFlowProjector.fs
      - src/DashSpec.Modeling.Parse/DataFlow/TransformDeclarationParser.fs
      - src/DashSpec.Modeling.Core/TransformDeclarations.fs
      - src/DashSpec.Execution.Compilation/TypedRows/TypedRowsCompiler.cs
      - tests/DashSpec.Modeling.Parse.Tests/TypeInferenceTests.fs
    exclude: []

decision:
  what: >-
    Язык `.ds` остаётся строго и статически типизированным: листовые источники (`source`) явно декларируют
    входной `row-type` (тип композитного источника выводит компилятор), а типы портов и промежуточные
    `RowTypeDef` для стандартных трансформеров выводятся
    компилятором по правилам реляционной алгебры и материализуются в ту же модель типов
    (`data/row-types/compiled-by-dsc`). Type-effect — поле контракта словаря рядом с `Locality`; алгебра
    эффектов закрыта: пять комбинаторов (`identity`, `projection`, `extend`, `compose`, `require-equal`) плюс
    `opaque`; новый трансформ обязан декларировать один из них. Автор словаря отвечает за то, чтобы
    декларированный type-effect соответствовал фактическому поведению трансформа (рантайм-батч ↔ выведенный
    `RowTypeDef`) — проверяется контрактным тестом stdlib. Явный тип порта на трансформере не отключает
    вывод типов, а работает как строгий структурный верификатор: компилятор выводит `T_inferred` и
    проверяет структурное совпадение с объявленным типом; при расхождении — точная ошибка на этапе
    парсинга/typecheck, при совпадении порт привязывается к именованному типу.
  trade_off: >-
    В компиляторе графа (`DashSpec.Modeling.Parse` / `Core`) появляется фаза вывода типов перед генерацией
    `TypedRows.dll`; контракт stdlib обременяется полем type-effect. Выведенные имена нестабильны к изменению
    графа: вставка/удаление шага или смена параметров `by`/`as` порождает новые имена, старые классы из
    `TypedRows.dll` исчезаются — миграция выведенных имён не предусмотрена.

alternatives: []

invariants:
  - id: port-type-inference.source-explicitly-typed
    rule: >-
      Узел `source` обязан указывать тип строки (аннотация в заголовке `source <id>: RowType = …` или
      `output stream rows: RowType` в блоке `ports`) — это точка входа схемы в граф.
    enforcement: manual
  - id: port-type-inference.every-transform-declares-type-effect
    rule: >-
      Каждая декларация трансформа несёт type-effect — поле контракта рядом с `Locality`.
    enforcement: test
  - id: port-type-inference.closed-effect-algebra
    rule: >-
      Новый трансформ обязан декларировать один из пяти комбинаторов (`identity`, `projection`, `extend`,
      `compose`, `require-equal`) или `opaque`; шестой комбинатор — отдельное ADR.
    enforcement: manual
  - id: port-type-inference.identity-synthesizes-nothing
    rule: >-
      `identity` (`T -> T`): схема не меняется, повторно используется тот же `RowTypeDef`; имя типа не
      порождается.
    enforcement: test
  - id: port-type-inference.projection-keeps-and-adds
    rule: >-
      `projection` (`T -> T'`): поля `keep` переносятся со своими типами из `T`; поля `add` получают
      вычисленный тип (`agg(fn, value)`: `count` → `int`, `sum/avg/min/max` → тип `value`).
    enforcement: test
  - id: port-type-inference.extend-collision-is-error
    rule: >-
      `extend` (`T -> T ∪ col`): все поля `T` сохраняются, добавляется поле `add`; коллизия имён с `T` —
      ошибка компиляции.
    enforcement: manual
  - id: port-type-inference.compose-and-require-equal
    rule: >-
      Для композитного источника: join (`T_left, T_right -> T'`) собирает `T'` из полей обоих входов,
      одноимённые поля правой стороны получают префикс `r.`; union (`T, T -> T`) требует структурного
      совпадения сторон. Как эффекты шага трансформера `compose` и `require_equal` объявлены в алгебре,
      но в словаре таких шагов нет.
    enforcement: test
  - id: port-type-inference.opaque-disables-inference
    rule: >-
      `opaque`: вывод типов для узла отключается, трансформ требует явного `output stream rows: MyType`, и
      цепочка после него типизируется от этой явной точки.
    enforcement: manual
  - id: port-type-inference.declared-output-is-verifier
    rule: >-
      Явный `output stream rows: MyType` не отключает вывод: компилятор проверяет структурное совпадение
      `T_inferred` с объявленным типом; расхождение — точная ошибка, совпадение — привязка порта к
      именованному типу.
    enforcement: test
  - id: port-type-inference.human-readable-deterministic-names
    rule: >-
      Выведенный тип регистрируется на фазе компиляции графа детерминированным `RowTypeDef` в каталоге с
      человекочитаемым именем из материала type-effect'а.
    enforcement: test
  - id: port-type-inference.handwritten-twin-preferred
    rule: >-
      Если в `module types` уже есть тип, структурно совпадающий с `T_inferred`, компилятор привязывается к
      нему и новое имя не генерирует.
    enforcement: test
  - id: port-type-inference.default-ports-when-omitted
    rule: >-
      При опущенном блоке `ports` трансформер получает порты по умолчанию: вход `rows` (или явно
      указанный на входящем ребре целевой порт) и выход `rows`, оба — default; бинарных трансформеров в
      словаре нет (`join` / `union` — конструкторы источника,
      `data/transform/db-transforms-full-coverage`).
    enforcement: test
  - id: port-type-inference.synthesized-types-compile-like-handwritten
    rule: >-
      `dsc build types` компилирует синтезированные `RowTypeDef` в `TypedRows.dll` так же, как ручные
      `type`-блоки.
    enforcement: manual
  - id: port-type-inference.type-effect-matches-runtime
    rule: >-
      Декларированный type-effect соответствует фактическому поведению трансформа (рантайм-батч ↔
      выведенный `RowTypeDef`); проверяется контрактным тестом stdlib.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/document/import-namespaces
    kind: complements
  - target: data/dataflow/default-flow-wiring
    kind: complements
  - target: data/row-types/compiled-by-dsc
    kind: extends
  - target: data/views/managed-views
    kind: complements
  - target: data/transform/db-transforms-full-coverage
    kind: extends

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/TypeInference.fs
        member: TypeInference.inferScope
      role: subject
      invariants:
        - port-type-inference.source-explicitly-typed
        - port-type-inference.declared-output-is-verifier
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/DataFlowProjector.fs
        member: DataFlowProjector.applyDefaultPorts
      role: enforces
      invariants: [port-type-inference.default-ports-when-omitted]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/TypeInference.fs
        member: TypeInference.applyStep
      role: enforces
      invariants:
        - port-type-inference.identity-synthesizes-nothing
        - port-type-inference.projection-keeps-and-adds
        - port-type-inference.opaque-disables-inference
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/TypeInference.fs
        member: TypeInference.resolveCompositeSources
      role: enforces
      invariants: [port-type-inference.compose-and-require-equal]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/TypeInference.fs
        member: TypeInference.baseNameForEffect
      role: enforces
      invariants: [port-type-inference.human-readable-deterministic-names]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/TransformDeclarations.fs
        member: TransformTypeEffect
      role: enforces
      invariants: [port-type-inference.every-transform-declares-type-effect]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/TransformDeclarationParser.fs
        member: TransformDeclarationParser.parseDeclaration
      role: enforces
      invariants: [port-type-inference.every-transform-declares-type-effect]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/TypedRows/TypedRowsCompiler.cs
        member: TypedRowsCompiler.Compile
      role: enforces
      invariants: [port-type-inference.synthesized-types-compile-like-handwritten]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/TypeInferenceTests.fs
        member: identity chain synthesizes nothing and passes the source type through
      role: enforces
      invariants: [port-type-inference.identity-synthesizes-nothing]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/TypeInferenceTests.fs
        member: ports-less summarize synthesizes BaseByAppRow with by and value
      role: enforces
      invariants:
        - port-type-inference.projection-keeps-and-adds
        - port-type-inference.human-readable-deterministic-names
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/TypeInferenceTests.fs
        member: declared output matching the inferred type is kept with no diagnostics
      role: enforces
      invariants: [port-type-inference.declared-output-is-verifier]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/TypeInferenceTests.fs
        member: declared output that contradicts the inferred type reports DFLOW010
      role: enforces
      invariants: [port-type-inference.declared-output-is-verifier]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/TypeInferenceTests.fs
        member: re-parsing a flow over its own synthesized types reuses the twin, not a suffix
      role: enforces
      invariants: [port-type-inference.handwritten-twin-preferred]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/TypeInferenceTests.fs
        member: default ports make a ports-less transformer linkable
      role: enforces
      invariants: [port-type-inference.default-ports-when-omitted]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/TypeInferenceTests.fs
        member: declaration units carry the type_effect
      role: enforces
      invariants: [port-type-inference.every-transform-declares-type-effect]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/TypeInferenceTests.fs
        member: sum of a decimal column keeps the value column's primitive
      role: enforces
      invariants: [port-type-inference.projection-keeps-and-adds]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/TypeInferenceTests.fs
        member: two composite joins with identical shape share one synthesized type without suffix
      role: enforces
      invariants:
        - port-type-inference.compose-and-require-equal
        - port-type-inference.handwritten-twin-preferred
---

## До решения: ручные `ports` у каждого узла

Пример ниже — в синтаксисе на момент решения; действующая форма — см.
`data/transform/db-transforms-full-coverage`.

```ds
source daily_peak_raw {
  from view v_daily_peak_concurrent_heatmap
  ports
    output stream raw: CalendarDayHeatmapRow
  end ports
}

transformer daily_peak_tz {
  ports
    input stream raw: CalendarDayHeatmapRow
    output stream rows: CalendarDayHeatmapRow
  end ports
  transform use to_zone { zone = UTC+3 }
}

daily_peak_raw [raw] -> [raw] daily_peak_tz
```

## Алгебра type-effect'ов в контракте словаря (`Std.Transformations`)

Словарь трансформов — декларации stdlib. Тип-эффект — **поле контракта** рядом с `Locality`:

```
transform to_zone     type-effect: identity
transform order       type-effect: identity
transform sort        type-effect: identity
transform summarize   type-effect: projection { keep = by,  add = agg(fn, value) }
transform window      type-effect: extend     { add = as := fn(value) }
transform join        type-effect: compose    { left, right, optional = kind }
transform union       type-effect: require-equal
```

Сейчас в словаре объявлены: `to_zone`, `iana_to_timeshift`, `timeshift_to_iana`, `reduce`, `round`,
`sort`, `group`, `fill_dates`, `order` (`type_effect = identity`) и `summarize`
(`type_effect = projection`), src/DashSpec.Modeling.Parse/stdlib/transforms. Шагов `window`, `join`,
`union` в словаре нет: join и union — конструкторы источника
(data/transform/db-transforms-full-coverage). В объявлении пишется только имя эффекта
(`identity|projection|extend|compose|require_equal|opaque`); деталей `keep` / `add` в объявлении нет —
правила эффектов зашиты в вывод типов (`TypeInference.applyStep`).

Компилятор реализует только **пять комбинаторов** и прогоняет их по рёбрам:

| Type-effect | Сигнатура | Правило |
|---|---|---|
| `identity` | `T -> T` | Схема не меняется; повторно используется тот же `RowTypeDef`. Имя типа не порождается. |
| `projection` | `T -> T'` | Поля `keep` переносятся со своими типами из `T`; поля `add` получают вычисленный тип (`agg(fn, value)`: `count` → `int`, `sum/avg/min/max` → тип `value`). |
| `extend` | `T -> T ∪ col` | Все поля `T` сохраняются, добавляется поле `add` (`rank/row_number/running_count` → `int`, `running_sum/running_avg` → тип `value`). Коллизия имён с `T` — ошибка компиляции. |
| `compose` | `T_left, T_right -> T'` | `T'` собирается из полей обоих входов (для `left` правые поля `optional`, для `right` — левые, для `full` — обе стороны). Одноимённые неключевые поля без алиаса/проекции — громкая ошибка. |
| `require-equal` | `T, T -> T` | Требует структурного совпадения входов; `T_out = T_left`. |

Сейчас вывод по шагам выполняет `identity` и `projection`; шаг с эффектом `extend`, `compose` или
`require_equal` в словаре отсутствует, и такой шаг вывод останавливает — как `opaque`
(`TypeInference.applyStep`).

**Границы открытости.** Словарь трансформов расширяется внешне (stdlib-юниты, плагины), но алгебра эффектов
**закрыта**: новый трансформ обязан декларировать один из пяти комбинаторов (реляционная алгебра замкнута —
эти пять покрывают всё выразимое над строками). Если поведение не выражается комбинатором — контракт
декларирует `opaque`: вывод типов для этого узла отключается, трансформ требует явного
`output stream rows: MyType`, и цепочка после него типизируется дальше от этой явной точки.

## Синтез `RowTypeDef` для `dsc build types`: человекочитаемые детерминированные имена

- Выведенный тип не является «динамическим» или «анонимным в рантайме»: на фазе компиляции графа (после
  typecheck) компилятор регистрирует для каждого нового структурного типа детерминированный `RowTypeDef` в
  каталоге.
- **Имена генерируются человекочитаемыми, неотличимыми от рукописных** — из материала type-effect'а:

| Type-effect узла | Имя |
|---|---|
| `identity` | **не порождается** — шаг сквозной, используется тип входа |
| `projection` (summarize) | `<База>SummaryRow`, при уточнении ключей — `PeakByAppNameUsageDateRow` |
| `extend` (window) | `<База>RankedRow` / `<База>№ColRow` |
| `compose` (join) | `AJoinedBRow` |

**Изменено по коду (отдельного решения нет).** Было: имена `PeakByAppNameUsageDateRow` (ключи уточняются
списком), `<База>RankedRow` / `<База>№ColRow`, `AJoinedBRow`; коллизия — `PeakSummary2Row`. Стало
(`TypeInference.baseNameForEffect`, `TypeInference.resolveCompositeSources`): projection —
`<База>By<Колонка>Row` по единственному параметру `by` в PascalCase (`PeakByAppNameRow`; без `by` —
`<База>SummaryRow`); extend — `<База><Col>Row` по параметру `as` (`<База>ExtendedRow` без него);
композитный источник — `<L>Join<R>Row` / `<L>Union<R>Row`; прочее — `<База>OutRow`; коллизия — суффикс
после `Row` (`PeakSummaryRow`, `PeakSummaryRow2`, `PeakSummaryRow3`).

- **Предпочтение рукописного типа:** если в `module types` уже существует тип, структурно совпадающий с
  `T_inferred`, компилятор привязывается к нему и новое имя не генерирует.
- **Коллизии** разрешаются позиционным суффиксом (`PeakSummaryRow`, `PeakSummary2Row`), хэш — последний
  резерв.
- **Стабильность:** имя детерминировано от неизменного графа. Контракт первого класса — только явная
  аннотация `output stream rows: MyType`; выведенные имена предсказуемы, но источником истины остаётся
  компилятор.
- `dsc build types` (`data/row-types/compiled-by-dsc`) компилирует эти синтезированные `RowTypeDef` в
  `TypedRows.dll` точно так же, как и ручные `type`-блоки. Для рантайма и Blazor-рендера разницы между ручным
  и выведенным типом не существует.

## Дефолтные имена портов при опущенном `ports`

- Для трансформера при опущенном блоке `ports` действуют порты по умолчанию: вход `rows` (или явно
  указанный на входящем ребре целевой порт) и выход `rows`; оба объявлены default
  (`DataFlowProjector.applyDefaultPorts`, тест «default ports make a ports-less transformer linkable»).
- Бинарных трансформеров в словаре нет: `join` и `union` — конструкторы источника, портов не имеют.

**Изменено по коду (отдельного решения нет).** Было: вход по умолчанию называется `raw`; для бинарных
трансформеров (`join`, `union`) — входы `left` и `right`. Стало: вход по умолчанию — `rows` (или целевой
порт, явно указанный на ребре), бинарных трансформеров в словаре нет.

## Что даёт вывод типов (по тексту решения)

- Цепочка `source -> join -> summarize -> window -> to_zone` пишется без единого промежуточного `type StepNRow`
  и без дублирования `ports`, сохраняя 100% статическую типизацию и проверку имён колонок на этапе компиляции.
- Раньше компилятор верил на слово тому, что автор написал в `output stream rows: SomeType` у трансформера;
  теперь он знает алгебру самого шага и ловит несоответствие между параметрами трансформа (`by`, `value`,
  `as`) и выходным типом (`edge-typecheck` + `transform-typecheck`).
- Существующие спеки с явными `ports` продолжают работать и получают дополнительную проверку соответствия
  `T_inferred == T_declared`.
- Словарь самодокументируется: type-effect живёт в декларации трансформа рядом с `Locality`; компилятор знает
  только 5 комбинаторов + `opaque`, новые трансформы stdlib не требуют правок inference-кода.
- Агент может ссылаться на выведенные имена (`PeakSummaryRow`) в `rows_type` карточки, не открывая
  `module types`.

Сейчас: вывод по шагам выполняет `identity` и `projection`; шаг `window` не внедрён —
`data/transform/db-transforms-full-coverage`.

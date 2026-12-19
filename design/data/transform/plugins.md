---
type: ADR
schema_version: 2
title: "Dataflow transforms as plugins"
description: >-
  Шаги transform графа потоков — объявления словаря трансформов, а не зашитые в парсер имена:
  встроенные шаги — объявления stdlib с фиксированными id и исполнением в Execution.Runtime,
  параметры шага — только литералы, произвольных выражений и кода в спеке нет.
status: accepted
implementation: >-
  Реализовано частично. Словарь шагов — объявления stdlib `module transform <id>`
  (src/DashSpec.Modeling.Parse/stdlib/transforms/**.ds), реестр — `TransformDeclarations`
  (src/DashSpec.Modeling.Core/TransformDeclarations.fs: id, `locality`, `type_effect`, параметры,
  `requires_block`); шаг в спеке разбирает `TransformStepParser.projectStepFromAst`, неизвестный id —
  парс-ошибка «unknown transform '…' — declared: …». Объявлены: runtime — `to_zone`,
  `iana_to_timeshift`, `timeshift_to_iana`, `reduce`, `round`, `sort`, `group`, `fill_dates`;
  database — `order`, `summarize`. Встроенные runtime-шаги исполняет `DataFlowBatchExecutor.ApplyStep`
  (src/DashSpec.Execution.Runtime), zone-шаги — `ToZoneBatchTransform`; проверка параметров при
  разборе — `BuiltinScalarTransforms`. Идентификаторы — `BuiltinScalarTransformIds`. Параметры —
  литералы объявленных видов (ident | string | timeshift | iana). Не внедрены: контракт плагина на C#
  (`ITransformPlugin`, `IDataFlowTransform`, `TransformRegistry`, `TransformSignature`), загрузка
  transform-плагинов по manifest (`[[plugins.load]]` грузит коннекторы и плагины хоста), шаги
  `apply_filters`, `to_grain`, `project`, `join`. Типы зоны в коде — `TimeShiftValue` и
  `IanaZoneValue` (src/DashSpec.Modeling.Core/ValueTypes.fs).
language: ru-RU
tags: [dashspec, adr, transform]

dod:
  domain: data
  object: transform
  decision: plugins

boundaries:
  why: >-
    Dashflow нужны шаги transform (zone, grain, join, custom ETL). Растущий язык выражений внутри
    `.dashspec` превратил бы DSL в язык общего назначения — антицель. Коннекторы уже используют
    плагины + manifest (data/connectors/as-plugins): спека называет id; хост грузит dll из
    `connectors/` (или `[[plugins.load]]` в runtime TOML).
  when: >-
    Применяется к шагам transform графа потоков: встроенным шагам и плагинам продукта. Не покрывает:
    выполнение произвольного C# из строк спеки; transform-плагины, открывающие собственные
    SQL-соединения (нужен узел source + коннектор).
  where:
    include:
      - src/DashSpec.Execution.Runtime/BuiltinScalarTransformIds.cs
      - src/DashSpec.Execution.Runtime/ToZoneBatchTransform.cs
      - src/DashSpec.Modeling.Core/BuiltinScalarTransforms.fs
      - src/DashSpec.Modeling.Core/TransformDeclarations.fs
      - src/DashSpec.Modeling.Core/ValueTypes.fs
      - src/DashSpec.Modeling.Parse/stdlib/transforms/**
      - src/DashSpec.Execution.Runtime/DataFlowBatchExecutor.cs
      - src/DashSpec.Modeling.Parse/DataFlow/**
      - tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs
    exclude: []

decision:
  what: >-
    Трансформации — плагины по тому же образцу, что коннекторы: контракт плагина и registry в
    Abstractions, вызов на типизированных батчах строк в Execution.Runtime, необязательная dll в
    `transforms/` (или общей `plugins/`). Встроенные шаги (`to_zone`, `project`, `apply_filters`, …)
    — плагины с фиксированными id, а не специальные опкоды интерпретатора. Входы / выходы
    типизированы (data/types/dashflow-type-system): `in: rows UtilizationRow` →
    `out: rows UtilizationRowLocalized`; плагин не может обойти Modeling — проводка графа должна
    соответствовать `Signature` (или плагин объявляет общую сигнатуру + валидацию схемы при первом
    запуске; предпочтительна статическая сигнатура в manifest плагина). В спеке —
    `transform use <plugin_id>` для зарегистрированного transform; `transform use "<relative/path.dll>"`
    нежелателен, кроме dev (prod использует только id из manifest); параметры — plugin-defined
    (TOML-подобные key/value в блоке), никаких произвольных выражений — только литералы и ссылки на
    параметры отчёта / порты фильтров. Встроенные zone-шаги: `iana_to_timeshift`, `timeshift_to_iana`
    (lossy), `to_zone` (не принимает IANA — сначала `iana_to_timeshift`). Специального узла
    `semantic_time` нет — только `transform use to_zone` (или эквивалентный id). Сейчас словарь
    шагов — объявления stdlib `module transform <id>`
    (data/transform/port-type-inference), реестр — `TransformDeclarations` в Modeling.Core; контракт
    на C# и загрузка dll по manifest не внедрены.
  trade_off: >-
    Произвольная логика не попадает в спеку: разовая логика — это отдельная versioned dll, которую
    пишут разработчики платформы или продукта, а не автор отчёта; стабильная и общая логика —
    кандидат на promotion в SQL view или builtin transform.

alternatives: []

invariants:
  - id: transform-plugins.builtins-are-fixed-id-plugins
    rule: >-
      Встроенные шаги (`to_zone`, `summarize`, `order`, `group`, `sort`, `fill_dates`, …) — объявления
      словаря с фиксированными id, а не специальные опкоды интерпретатора.
    enforcement: manual
  - id: transform-plugins.ports-are-typed
    rule: >-
      Входы / выходы transform типизированы; проводка графа должна соответствовать сигнатуре портов
      плагина.
    enforcement: manual
  - id: transform-plugins.spec-has-no-expressions
    rule: >-
      Параметры transform — литералы и ссылки на параметры отчёта / порты фильтров; произвольных
      выражений и произвольного C# из строк спеки нет.
    enforcement: test
  - id: transform-plugins.to-zone-takes-timeshift-only
    rule: >-
      `to_zone` не принимает IANA-зону — сначала `iana_to_timeshift`; `timeshift_to_iana` — lossy.
    enforcement: test
  - id: transform-plugins.prod-uses-manifest-id-only
    rule: >-
      В prod — только id из manifest; путь к dll в спеке нежелателен, кроме dev.
    enforcement: manual
  - id: transform-plugins.no-own-sql-connections
    rule: >-
      Transform-плагины не открывают собственные SQL-соединения — используется узел source +
      коннектор.
    enforcement: manual
  - id: transform-plugins.no-semantic-time-node
    rule: >-
      Специального узла `semantic_time` нет — только `transform use to_zone` (или эквивалентный id).
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: data/connectors/as-plugins
    kind: complements
  - target: data/dataflow/data-plane
    kind: complements
  - target: data/types/dashflow-type-system
    kind: extends
  - target: data/types/plugins
    kind: complements
  - target: plugins/abstractions/sdk
    kind: complements
  - target: data/dataflow/cockpit-separation
    kind: complements
  - target: data/transform/port-type-inference
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/BuiltinScalarTransformIds.cs
        member: BuiltinScalarTransformIds
      role: enforces
      invariants:
        - transform-plugins.builtins-are-fixed-id-plugins
        - transform-plugins.no-semantic-time-node
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/BuiltinScalarTransforms.fs
        member: BuiltinScalarTransforms
      role: enforces
      invariants:
        - transform-plugins.builtins-are-fixed-id-plugins
        - transform-plugins.to-zone-takes-timeshift-only
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ToZoneBatchTransform.cs
        member: ToZoneBatchTransform
      role: enforces
      invariants: [transform-plugins.to-zone-takes-timeshift-only]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/ValueTypes.fs
        member: TimeShiftValue
      role: enforces
      invariants:
        - transform-plugins.to-zone-takes-timeshift-only
        - transform-plugins.spec-has-no-expressions
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/ValueTypes.fs
        member: IanaZoneValue
      role: enforces
      invariants: [transform-plugins.to-zone-takes-timeshift-only]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/DataFlow/TransformStepParser.fs
        member: TransformStepParser
      role: enforces
      invariants:
        - transform-plugins.spec-has-no-expressions
        - transform-plugins.prod-uses-manifest-id-only
        - transform-plugins.ports-are-typed
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs
        member: "to_zone rejects IANA zone literal"
      role: enforces
      invariants: [transform-plugins.to-zone-takes-timeshift-only]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs
        member: "to_zone accepts offset_minutes only"
      role: enforces
      invariants:
        - transform-plugins.to-zone-takes-timeshift-only
        - transform-plugins.spec-has-no-expressions
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs
        member: "iana_to_timeshift converts IANA zone to offset_minutes"
      role: enforces
      invariants: [transform-plugins.to-zone-takes-timeshift-only]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs
        member: "iana_to_timeshift rejects unknown zone ids"
      role: enforces
      invariants: [transform-plugins.spec-has-no-expressions]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/DataFlowModuleParserTests.fs
        member: "timeshift_to_iana resolves offset to representative iana"
      role: enforces
      invariants: [transform-plugins.to-zone-takes-timeshift-only]
---

## Слои

| Слой | Ответственность |
|------|-----------------|
| **Контракты (Abstractions)** | `ITransformPlugin`, `IDataFlowTransform`, метаданные сигнатуры портов, `TransformRegistry` |
| **Execution.Runtime** | вызов transforms на типизированных батчах строк, ключи кэша |
| **`DashSpec.Transform.*` / dll продукта** | необязательная dll в `transforms/` (или общая `plugins/`) |
| **Builtins** | встроенные шаги (`to_zone`, `project`, `apply_filters`, …) — **плагины с фиксированными id**, а не специальные опкоды интерпретатора |

Сейчас: контракта из таблицы в коде нет. Словарь шагов — объявления stdlib `module transform <id>`
(id, `locality`, `type_effect`, `param`), реестр — `TransformDeclarations`
(src/DashSpec.Modeling.Core/TransformDeclarations.fs); встроенные runtime-шаги исполняет
`DataFlowBatchExecutor.ApplyStep`, database-шаги компилируются в SQL.

## Контракт (набросок)

```csharp
public interface ITransformPlugin
{
    string Id { get; }
    void ConfigureServices(IServiceCollection services, IConfiguration configuration);
}

public interface IDataFlowTransform
{
    string Id { get; }
    /// <summary>Declared input/output port names and DashType rows schemas — validated at compile time.</summary>
    TransformSignature Signature { get; }
    Task<TransformResult> ExecuteAsync(TransformContext context, CancellationToken cancellationToken);
}
```

- **Inputs / outputs** типизированы (data/types/dashflow-type-system): например
  `in: rows UtilizationRow` → `out: rows UtilizationRowLocalized`.
- Плагин **не может** обойти Modeling: проводка графа должна соответствовать `Signature` (или плагин
  объявляет общую сигнатуру + валидацию схемы при первом запуске — предпочтительна статическая
  сигнатура в manifest плагина).

В коде интерфейсов `ITransformPlugin`, `IDataFlowTransform` и `TransformSignature` нет. Их роль
выполняют объявление словаря (поле `type_effect` задаёт, как шаг меняет тип строк —
data/transform/port-type-inference) и проверка литеральных параметров при разборе
(`TransformStepParser`).

## Spec surface

**Wiring** (runtime TOML, как у коннекторов):

```toml
[[plugins.load]]
id = "demo_custom_transforms"
path = "transforms/Demo.Custom.dll"
```

Сейчас загрузки transform-плагинов по манифесту в коде нет; `[[plugins.load]]` обслуживает коннекторы
и плагины хоста, ключ файла — `assembly` (например `assembly = "DashSpec.Connector.SqlServer.dll"`,
src/DashSpec.Host/Plugins/ConnectorPluginLoader.cs).

**Flow** (`.dashflow` / внутренний граф отчёта):

Пример ниже — в синтаксисе на момент решения; действующая форма — см. `data/dataflow/data-plane`.
Проверенная тестом запись шага (tests/DashSpec.Modeling.Parse.Tests/GroupByBranchTests.fs) — внутри
блока `transformer` юнита `module flow <id>`:

```text
transformer by_app {
  transform use summarize {
    by = app_name
    agg = count
  }
}
```

```text
transformer localize {
  input raw from util.out
  transform use to_zone
  zone = UTC+3
  output localized
}

transformer custom_peak {
  input raw from util.out
  transform use demo.peak_enrichment
  output enriched
}
```

| Form | When |
|------|------|
| `transform use <plugin_id>` | Registered transform (builtin or loaded dll) |
| `transform use "<relative/path.dll>"` | **Discouraged** except dev; prod uses manifest id only |

Сейчас: идентификатор после `transform use` должен быть объявлен в словаре, иначе парс-ошибка
(`TransformStepParser`; тест «unknown transform id does not compile»); формы с путём к dll нет.

Optional block sugar (same id):

```text
transform use to_zone {
  zone = UTC+3
}
```

Parameters are **plugin-defined** (TOML-like key/value in block); no arbitrary expressions in spec —
only literals and references to report params / filter ports.

### Zone builtins (scalar, BCL `TimeZoneInfo`)

| Plugin id | In | Out | Notes |
|-----------|----|-----|--------|
| **`iana_to_timeshift`** | `iana` / `zone` = **`IanaZone`** | `offset_minutes` (+ echo `iana`) | DST-aware offset at reference UTC instant (`ZoneResolveReference` at parse; runtime uses report policy later) |
| **`timeshift_to_iana`** | `zone` = **`TimeShift`** or `offset_minutes` | `iana` (+ `lossy=true`) | **Lossy** — many IANA ids share one offset; picks a stable representative |
| **`to_zone`** | row batch + **`TimeShift`** (wire or `zone` / `offset_minutes`) | localized rows | Does **not** accept IANA; chain **`iana_to_timeshift`** first |

Lexer: **`TimeShift`** (`UTC+3`) и **`IanaZone`** (`Europe/Moscow`) — разные токены. Реализация —
`DashSpec.Core.Transforms` (+ parse-time validation в `BuiltinScalarTransforms`). Сейчас: исполнение —
`ToZoneBatchTransform` и остальные runtime-шаги в src/DashSpec.Execution.Runtime, проверка при разборе —
`BuiltinScalarTransforms` (src/DashSpec.Modeling.Core).

### Builtins vs custom

| Kind | Examples | Ship |
|------|----------|------|
| **Builtin plugins** | `to_zone`, `iana_to_timeshift`, `timeshift_to_iana`, `to_grain`, `apply_filters`, `project`, `join` | In `DashSpec.Execution.Runtime` or `DashSpec.Transform.Builtins` |
| **Product plugins** | demo-specific enrichment, odd joins | Customer / `demo.*` dll |

Сейчас объявлены только встроенные шаги: runtime — `to_zone`, `iana_to_timeshift`, `timeshift_to_iana`,
`reduce`, `round`, `sort`, `group`, `fill_dates`; database — `order`, `summarize`
(src/DashSpec.Modeling.Parse/stdlib/transforms). Шагов `to_grain`, `apply_filters`, `project`, `join` нет;
словарь расширяется объявлением stdlib-юнита, загрузки продуктных dll нет.

В графе потоков эти шаги называются **transforms**, а не узлами кокпита
(data/dataflow/cockpit-separation).

### DSL power budget

| In spec | In plugin (C#/F#) |
|---------|-------------------|
| Wire ports, `transform use`, literal params | Algorithms, IO, complex joins |
| Typed `rows R` | Map rows, allocate new schema |
| Closed manifest of plugin ids | Full language |

If logic is stable and shared → promote to **SQL view** or **builtin** transform; one-off → plugin.

**Coverage goal:** most report authors only ever use **builtin** transform ids; custom dll is
platform-team / product-dev territory (data/types/plugins, personas).

## Phased delivery

| Phase | Deliverable |
|-------|-------------|
| **P0** | Это решение + интерфейс registry в Abstractions |
| **P1** | Builtin `to_zone`, `apply_filters` как плагины; graph compile проверяет сигнатуры |
| **P2** | `[[plugins.load]]` для внешних transforms; Studio показывает типы портов плагина |

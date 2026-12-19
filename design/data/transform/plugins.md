---
type: ADR
schema_version: 2
title: "Dataflow transforms as plugins"
description: >-
  Шаги transform графа потоков — плагины по образцу коннекторов: встроенные шаги имеют фиксированные
  id, внешние подключаются по manifest, а в спеке нет произвольных выражений и кода.
status: accepted
implementation: >-
  Статус оригинала — Accepted (concept; loader phased). Реализованы встроенные скалярные шаги с
  фиксированными id (`BuiltinScalarTransformIds`, `BuiltinScalarTransforms`, `ToZoneBatchTransform`;
  парсинг шага — `TransformStepParser`), блоки `transformer <id> { … }` и `transform use <id> { … }`
  в спеке. Контракт из оригинала в коде не найден: `ITransformPlugin`, `IDataFlowTransform`,
  `TransformRegistry`, `TransformSignature` отсутствуют; загрузка внешних dll для transforms по
  manifest не найдена — `[[plugins.load]]` в коде обслуживает коннекторы; шаги `apply_filters`,
  `to_grain` не найдены. Типы зоны в коде называются `TimeShiftValue` и `IanaZoneValue`.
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
      - src/DashSpec.Modeling.Core/ValueTypes.fs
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
    `semantic_time` нет — только `transform use to_zone` (или эквивалентный id).
  trade_off: >-
    Произвольная логика не попадает в спеку: разовая логика — это отдельная versioned dll, которую
    пишут разработчики платформы или продукта, а не автор отчёта; стабильная и общая логика —
    кандидат на promotion в SQL view или builtin transform.

alternatives: []

invariants:
  - id: transform-plugins.builtins-are-fixed-id-plugins
    rule: >-
      Встроенные шаги (`to_zone`, `project`, `apply_filters`, …) — плагины с фиксированными id, а не
      специальные опкоды интерпретатора.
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

## Spec surface

**Wiring** (runtime TOML, как у коннекторов):

```toml
[[plugins.load]]
id = "demo_custom_transforms"
path = "transforms/Demo.Custom.dll"
```

**Flow** (`.dashflow` / внутренний граф отчёта):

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
`DashSpec.Core.Transforms` (+ parse-time validation в `BuiltinScalarTransforms`).

### Builtins vs custom

| Kind | Examples | Ship |
|------|----------|------|
| **Builtin plugins** | `to_zone`, `iana_to_timeshift`, `timeshift_to_iana`, `to_grain`, `apply_filters`, `project`, `join` | In `DashSpec.Execution.Runtime` or `DashSpec.Transform.Builtins` |
| **Product plugins** | demo-specific enrichment, odd joins | Customer / `demo.*` dll |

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

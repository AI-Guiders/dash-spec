---
type: ADR
schema_version: 2
title: "Value Resolvers — выражения `from_*` для внешних источников данных"
description: >-
  Предложение: плагин регистрирует resolver — функцию, читающую внешний источник, — а парсер
  подставляет её результат там, где значение свойства не литерал (`from_toml(...)`, именованный
  `source`, `config["key"]`), чтобы секреты и среда ушли из спеки.
status: draft
implementation: >-
  Не реализовано: интерфейса `IValueResolver`, метода регистрации resolver в
  `IDashSpecContributorRegistry` и синтаксиса `from_*` в дереве нет (поиск по `src`, `plugins` и
  `tests` на момент переезда). Имена переменных окружения в примерах заменены на нейтральные.
language: ru-RU
tags: [dashspec, adr, block-grammar]

dod:
  domain: language
  object: block-grammar
  decision: value-resolvers

boundaries:
  why: >-
    Спека — источник истины для структуры отчёта, но не для секретов и среды. Сейчас
    `runtime { manifest = "…toml" }` ссылается на TOML с провайдерами, плагинами и строками
    подключения; строки подключения с паролями лежат в git (`.toml` рядом со спекой), что неправильно;
    для разных сред (dev/prod) — разные TOML-файлы, спека не переносима между ними; язык не умеет
    выразить «возьми значение из внешнего источника». Плагины уже умеют расширять язык (шаблоны фраз,
    extension-блоки), но механизма интеграции на уровне значений — «значение этого свойства придёт
    извне» — нет.
  when: >-
    Предложение; применяется к значениям свойств в блоках `runtime { }` и `configuration { }`. Не
    допустимы в v1 в `card { }` (отчёт должен быть детерминированным; данные приходят через flow) и в
    `filters { }` (значения фильтров — от пользователя, а не от среды).
  where:
    include:
      - src/DashSpec.Modeling.Parse/PropertyBlockParser.fs
      - src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
    exclude: []

decision:
  what: >-
    Value Resolver — плагин-функция в значениях свойств: плагин регистрирует resolver — функцию,
    которая читает внешний источник и возвращает значение; парсер, встретив не-литерал в значении
    свойства, вызывает resolver и подставляет результат. Синтаксис: inline-вызов
    `from_toml("rt.toml", "providers.sql.timeout")`; именованный источник, читающий файл один раз,
    — `source config = from_toml("rt.toml")` и далее `config["providers.sql.timeout"]`; прямое чтение
    окружения — `from_env("VAR_NAME")`. Контракт — интерфейс `IValueResolver` (`Id` — «toml», «json»,
    «env», «yaml», «vault», …; `Open(path)` открывает источник и возвращает lookup: dot-нотация →
    строковое значение); регистрация — в `IDashSpecContributorRegistry`. `PropertyBlockParser`
    расширяется: если значение свойства не литерал (не string/int/bool), а начинается с `from_<id>(`
    или `<source_var>[` — это resolver-вызов трёх видов: inline, именованный источник, прямое чтение
    окружения. Встроенные resolver'ы stdlib — `toml`, `json`, `env`, `yaml`; дополнительные (`vault`,
    `consul`, `aws_secrets`) — сторонние плагины с тем же интерфейсом. Язык выражает, откуда
    значение, а не что в нём; новые источники — плагины, ноль изменений в языке для каждого; паттерн
    `IConfiguration`: dot-нотация и единый lookup; TOML-манифест эволюционирует в DSL-блок `runtime` с
    resolver'ами; спека становится переносимой между средами.
  trade_off: ""

alternatives: []

invariants:
  - id: value-resolvers.allowed-blocks
    rule: >-
      Resolver'ы допустимы в `runtime { }` и `configuration { }`; в v1 не допустимы в `card { }` и
      `filters { }`.
    enforcement: manual
  - id: value-resolvers.plugin-contract
    rule: >-
      Resolver — плагин, реализующий `IValueResolver` и зарегистрированный в
      `IDashSpecContributorRegistry`; парсер подставляет его результат на не-литеральном значении
      свойства.
    enforcement: manual
  - id: value-resolvers.spec-without-secrets
    rule: >-
      Спека выражает, откуда значение, а не что в нём: секреты и среда живут вне git (переменные
      окружения, config-файлы); одна спека переносится между средами.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/extension-block/plugins
    kind: complements
  - target: plugins/viz/vertical-viz-plugins
    kind: complements
  - target: presentation/filter/widget-plugins
    kind: complements
  - target: language/report/author-navigation-surface
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/PropertyBlockParser.fs
        member: PropertyBlockParser
      role: subject
      invariants:
        - value-resolvers.allowed-blocks
        - value-resolvers.plugin-contract
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
        member: IDashSpecContributorRegistry
      role: subject
      invariants: [value-resolvers.plugin-contract]
---

## Синтаксис

Примеры ниже — предложение на момент решения (синтаксис не внедрён); действующая форма блоков — см.
`language/block-grammar/labeled-end-closers`.

```ds
runtime
  provider sql
    connection_string = from_toml("rt.toml", "providers.sql.connection_string")
    timeout = from_toml("rt.toml", "providers.sql.timeout")
  end provider
end runtime
```

Или через именованный source (читает файл один раз):

```ds
runtime
  source config = from_toml("rt.toml")
  source secrets = from_env()

  provider sql
    connection_string = config["providers.sql.connection_string"]
    timeout = config["providers.sql.timeout"]
    password = secrets["DB_PASSWORD"]
  end provider
end runtime
```

## Контракт

```csharp
/// <summary>Plugin-registered value resolver.</summary>
public interface IValueResolver
{
    /// <summary>Resolver id: "toml", "json", "env", "yaml", "vault", …</summary>
    string Id { get; }

    /// <summary>Open a source; returns a lookup function.</summary>
    /// <param name="path">File path, env prefix, or plugin-specific locator.</param>
    /// <returns>Key lookup — dot-notation path → string value.</returns>
    Func<string, string?> Open(string? path);
}
```

Плагин реализует интерфейс и регистрирует его в `IDashSpecContributorRegistry`:

```csharp
registry.RegisterValueResolver(new TomlValueResolver());
registry.RegisterValueResolver(new EnvValueResolver());
```

## Как разбирает парсер

`PropertyBlockParser` расширяется: если значение свойства не литерал (не string/int/bool), а
начинается с `from_<id>(` или `<source_var>[` — это resolver-вызов:

1. **Inline**: `from_toml("rt.toml", "key.path")` → открыть, прочитать, подставить.
2. **Named source**: `source config = from_toml("rt.toml")` → открыть, кешировать; дальше
   `config["key.path"]`.
3. **Env direct**: `from_env("VAR_NAME")` → `Environment.GetEnvironmentVariable("VAR_NAME")`.

## Встроенные resolver'ы (stdlib)

| ID | Источник | Пример |
|----|----------|--------|
| `toml` | TOML-файл (Tomlyn) | `from_toml("rt.toml", "providers.sql.timeout")` |
| `json` | JSON-файл (System.Text.Json) | `from_json("cfg.json", "limits.max_rows")` |
| `env` | переменные окружения | `from_env("DB_PASSWORD")` |
| `yaml` | YAML-файл (YamlDotnet) | `from_yaml("cfg.yaml", "db.host")` |

Дополнительные (`vault`, `consul`, `aws_secrets`) — сторонние плагины, тот же интерфейс.

## Где допустимы

| Блок | Допустимы? | Причина |
|------|-----------|---------|
| `runtime { }` | **да** | провайдеры, строки подключения — основной случай |
| `configuration { }` | **да** | настройки, dialect, timezone |
| `card { }` (свойства) | **нет** в v1 | отчёт должен быть детерминированным; данные приходят через flow |
| `filters { }` | **нет** в v1 | значения фильтров — от пользователя, не от среды |

## Разделение: спека и секреты

```ds
// Спека (git): структура, ID провайдеров, что включить
runtime
  provider sql
    connection_string = from_env("APP_DB")
    timeout = from_toml("rt.toml", "sql.timeout")
  end provider
end runtime
```

```text
// Среда (не в git): значения
APP_DB=Server=prod;Database=...;Password=...
rt.toml: { sql: { timeout: 120 } }
```

Одна спека — разные среды через разные env vars и config-файлы.

## Фазы реализации

| Фаза | Результат |
|------|-----------|
| **P0** | ADR + интерфейс `IValueResolver` |
| **P1** | парсер: `from_*(path, key)` inline в `runtime` и `configuration`; stdlib resolver'ы (toml, json, env) |
| **P2** | именованные источники (`source config = from_toml(...)`); реестр resolver'ов в конвейере плагинов |
| **P3** | YAML, дополнительные источники; рантайм-провайдеры полностью в DSL (TOML-манифест умирает) |

## Связь с платформой

GUIDERS-ADR-0064 (`*.config.gdl`: `ConfigSourceRow { Id, Kind, Path, Slice }`).

---
type: ADR
schema_version: 2
title: "`.dashhost` — оболочка Host с контентом продукта"
description: >-
  Хром Host (catalog, язык и TZ, заголовок и подписи, topbar, внешние ссылки, видимые
  поверхности) описывается одним файлом-модулем `.dashhost`; ops-настройки и секреты остаются в
  TOML и WitDB.
status: accepted
implementation: >-
  Статус на дату решения (2026-09-25) в исходнике: разбор `@host` и его блоков; `!include
  "*.dashlayout"` с обязательным `scope host`; `[host] dashhost` только в ops TOML; порядок слотов
  topbar через HostTopbarLayoutResolver; жёсткий отказ от `[dashboard] catalog_path`,
  `[presentation]`, runtime `[[links]]`; демо `demo.dashhost` + `layouts/host-topbar.dashlayout`;
  Setup.exe через build-dashspec-setup.ps1. На момент переезда: модуль хоста — `module host <id>`
  (samples/ai-landscape/ai-host.ds), разбирается ParseHostFile в HostDocument
  (src/DashSpec.Modeling.Parse/Document/UnitProjector.fs); жёсткий отказ реализован в
  HostBootstrapTomlGuard (catalog_path, presentation, [[links]] в bootstrap- и runtime TOML);
  `scope host` есть (LayoutScope.Host; samples/demo/layouts/host-topbar.ds). Расхождения: адрес
  модуля берётся не только из `[host] dashhost` — код читает env DASHSPEC_HOST и ищет модуль
  автоматически (HostBootstrapService.TryAutoDiscoverHostSpec), хотя решение запрещает env и
  автопоиск; блок `host` модуля стал местом настроек, а `configuration` / `presentation`
  обслуживают только неперенесённые модули (HostBootstrapService.ApplyHostShell); `[dashboard]
  catalog_path` в TOML отвергается, каталог берётся из модуля хоста. Не найдены: HostModuleParser,
  HostTypes, TopbarNav, HostTopbarLayoutResolver, demo.dashhost, build-dashspec-setup.ps1;
  HostShellBootstrap — класс в src/DashSpec.Host/Services/HostBootstrapService.cs.
language: ru-RU
tags: [dashspec, adr, host-shell]

dod:
  domain: host
  object: host-shell
  decision: dashhost-module

boundaries:
  why: >-
    Хром Host (шапка, подписи, topbar layout, внешние ссылки, язык/TZ/theme) размазан по слоям:
    название «DashSpec», Help/Settings — в `MainLayout.razor` (не контент продукта); `[presentation]`
    — в `dash-spec.toml` (не в git рядом со спеками); `[[links]]` — в `*-runtime.toml` (смешано с
    connection string); `[dashboard] catalog_path` — в handoff `dash-spec.toml` (дублирует catalog
    id); ops (api_key, catalog_git) — в TOML + WitDB (нормально, но смешано с контентом). Отчёты уже
    живут в GDL-модулях (`.dashspec`, `.dashlayout`, `.dashcatalog`); Host shell — следующий модуль
    того же семейства.
  when: >-
    Применяется к хрому Host на один deploy. Не входит в решение: UI WitDB для presentation (только
    ops-ключи); разные host shells для разных записей каталога (один `.dashhost` на deploy).
  where:
    include:
      - src/DashSpec.Modeling.Parse/Document/UnitProjector.fs
      - src/DashSpec.Host/Services/HostBootstrapService.cs
      - src/DashSpec.Host/Configuration/HostBootstrapTomlGuard.cs
      - src/DashSpec.Execution.Compilation/HostOpsResolution.cs
      - src/DashSpec.Host/Services/Presentation/HostExternalLinksProvider.cs
      - src/DashSpec.Modeling.Parse/Layout/LayoutModuleScopeValidator.fs
    exclude: []

decision:
  what: >-
    Новый файл `.dashhost` — GDL block module, как `@catalog` / `@layout`, с блоками `catalog`,
    `configuration`, `presentation`, `!include layout` (board `scope host` для topbar / command
    bar), `links`, `surfaces`; секреты и connection strings в нём не пишутся. В `.dashlayout`
    добавляется `scope host`: токены — зарезервированные id chrome Host, не card/filter ref отчёта.
    Bootstrap-указатель — `[host] dashhost` в `dash-spec.toml` / `dash-spec.local.toml` (рядом
    `[host] database_path`), без env и без автопоиска; из `.dashhost` Host получает catalog,
    presentation, links, layout. `[dashboard] catalog_path`, `[presentation]`, runtime `[[links]]`
    удалены (parse error); catalog только из `.dashhost`. Порядок наложения (низ → высокий): 1.
    `.dashhost` (git / catalog_git) — SSOT контента продукта; 2. `dash-spec.toml` /
    `dash-spec.local.toml` — только ops: `[host] database_path`, `[access]`, `[catalog_git]`;
    3. WitDB `host_settings` — живое переопределение ops; 4. WitDB Control Center — живое
    переопределение ops (api_key, theme/TZ для оператора). `[presentation]` и `[[links]]` в
    ops/runtime TOML — ошибка загрузки.
  trade_off: ""

alternatives: []

invariants:
  - id: dashhost.catalog-from-module-only
    rule: >-
      Путь к каталогу Host берёт из `.dashhost`; `[dashboard] catalog_path`, `[presentation]` и
      runtime `[[links]]` в TOML — ошибка загрузки.
    enforcement: manual
  - id: dashhost.resolved-by-host-key-only
    rule: >-
      `.dashhost` разрешается только через `[host] dashhost` в `dash-spec.toml` /
      `dash-spec.local.toml` — без env и без автопоиска.
    enforcement: manual
  - id: dashhost.secrets-stay-outside-module
    rule: >-
      Секреты и connection strings в `.dashhost` не пишутся: api_key, catalog_git, database_path,
      connection_string остаются в ops TOML или WitDB.
    enforcement: manual
  - id: dashhost.merge-order
    rule: >-
      Приоритет настроек снизу вверх: `.dashhost`, затем ops TOML, затем WitDB `host_settings`,
      затем WitDB Control Center.
    enforcement: manual
  - id: dashhost.host-scope-tokens-reserved
    rule: >-
      Токены board `scope host` — зарезервированные id chrome Host, а не card/filter ref отчёта.
    enforcement: manual
  - id: dashhost.one-shell-per-deploy
    rule: >-
      На один deploy — один `.dashhost`; отдельные host shells для записей каталога не вводятся.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/layout/dashlayout-include
    kind: complements
  - target: host/catalog/dashcatalog
    kind: constrains
  - target: presentation/layout/module-scope
    kind: extends
  - target: host/control-center/witdb-settings
    kind: complements
  - target: host/git-catalog/source
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Host/Configuration/HostBootstrapTomlGuard.cs
        member: HostBootstrapTomlGuard.RejectLegacyToml
      role: enforces
      invariants: [dashhost.catalog-from-module-only]
    - anchor:
        family: code
        file: src/DashSpec.Host/Configuration/HostBootstrapTomlGuard.cs
        member: HostBootstrapTomlGuard.RejectLegacyRuntimeLinks
      role: enforces
      invariants: [dashhost.catalog-from-module-only]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/HostBootstrapService.cs
        member: HostBootstrapService.TryAutoDiscoverHostSpec
      role: subject
      invariants: [dashhost.resolved-by-host-key-only]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/HostBootstrapService.cs
        member: HostBootstrapService.ApplyHostShell
      role: enforces
      invariants: [dashhost.merge-order]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/HostOpsResolution.cs
        member: HostOpsResolution
      role: enforces
      invariants: [dashhost.merge-order]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/UnitProjector.fs
        member: HostDocument
      role: subject
      invariants:
        - dashhost.catalog-from-module-only
        - dashhost.secrets-stay-outside-module
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutProjector.fs
        member: LayoutProjector.mapScope
      role: enforces
      invariants: [dashhost.host-scope-tokens-reserved]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/Presentation/HostExternalLinksProvider.cs
        member: HostExternalLinksProvider
      role: subject
      invariants: [dashhost.catalog-from-module-only]
---

## Файл `.dashhost`

```text
@host demo

catalog "dashspec/catalogs/demo.dashcatalog"

configuration
  language = "ru-RU"
  display_timezone = Europe/Moscow
end configuration

presentation
  product_title = "Demo"
  catalog_label = "Отчёт"
  color_scheme = dark
  large_field_filter_layout = scroll
end presentation

!include "layouts/host-topbar.dashlayout"

links
  link portal as "Портал"
    url = "https://example/demo"
    topbar = true
  end link
end links

surfaces
  show help, settings
end surfaces

end host
```

| Блок | Назначение |
|------|------------|
| `catalog "…"` | SSOT путь к `.dashcatalog` (замена `[dashboard] catalog_path` в handoff TOML) |
| `configuration` | язык, TZ (как `[presentation]` до решения) |
| `presentation` | product title, подписи UI, theme |
| `!include layout` | `scope host` board для topbar / command bar |
| `links` | внешние URL (из `[[links]]` runtime TOML) |
| `surfaces` | какие host routes показывать (help, settings, dev/spec) |

## `scope host` в `.dashlayout`

```text
@layout demo_topbar
scope host

[ catalog report_picker ]
[ nav ]
[ external_links ]
[ help settings ]
```

## Минимальный ops TOML

```toml
[host]
dashhost = "dashspec/demo.dashhost"
database_path = ""   # WitDB, обычно в dash-spec.local.toml
```

## Что остаётся в ops TOML / WitDB

| Ключ | Где | Почему не `.dashhost` |
|------|-----|------------------------|
| `api_key` | `dash-spec.local.toml` / WitDB | секрет |
| `catalog_git` url, password, webhook | `dash-spec.local.toml` / WitDB | секрет + deploy |
| `database_path` | `[host]` в local TOML | машинный путь |
| connection_string | `*-runtime.toml` | секрет (per-report `@runtime`) |
| Kestrel port | `appsettings` | .NET host |

Цель: контент продукта в git (`.dashhost` + спеки); ops — тонкий TOML на сервере + WitDB live
override.

## Открытые вопросы исходника

1. Имя ключа — `dashhost` или `presentation_path`: решено, `dashhost`.
2. `surfaces` — whitelist или opt-out (`hide spec_dev`)?
3. Connection strings: оставить `*-runtime.toml` или завести блок `connectors` в `.dashhost` с
   подстановкой env?

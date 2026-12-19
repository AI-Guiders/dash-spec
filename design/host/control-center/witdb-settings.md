---
type: ADR
schema_version: 2
title: "Host Control Center + WitDB settings SSOT"
description: >-
  Настройки Host, которые меняют после установки, живут в WitDB и правятся из Control Center;
  они накладываются поверх bootstrap-TOML.
status: accepted
implementation: >-
  Реализовано: хранилище и наложение — `HostDatabaseInitializer`, `DashSpecHostDbContext`,
  `HostSettingsOverlayService.Apply`, `HostSettingsService`; порядок наложения держит
  `HostBootstrapService.LoadBootstrapWithHost` (модуль хоста, затем `dash-spec.toml` с overlay `dev` /
  `local`, затем WitDB). Намеченные решением тесты (порядок наложения и режим write-only для секретов) в
  репозитории отсутствуют. Состав секций ушёл вперёд: секции Catalog и Sync принадлежат плагину Git,
  добавлены Presentation, Monitoring & Logs, Links и «My view» — см.
  `host/control-center/plugin-owned-sections`. Из WitDB при старте читаются секции `access`,
  `presentation`, `report_time` (Host) и `catalog_git` (плагин Git).
language: ru-RU
tags: [dashspec, adr, control-center]

dod:
  domain: host
  object: control-center
  decision: witdb-settings

boundaries:
  why: >-
    Ключ доступа, `catalog_git` и секрет webhook'а синхронизации приходилось править в
    `dash-spec.local.toml` или в переменных окружения. Host — одиночная Windows-служба без SQL
    Server для своей конфигурации, поэтому его настройки, как у Forge, лежат в WitDB, а оператор
    получает Host Control Center (не клон пользователей, MFA и организаций Forge).
  when: >-
    Применяется к настройкам Host, которые меняют после установки. Не покрывает в v1 роли и
    нескольких пользователей сверх одного ключа доступа; правку строк подключения SQL-коннекторов
    в UI (остаются в TOML или переменных окружения); протокол сопряжения с Forge (секрет
    вставляется вручную); хранение спек в WitDB вместо git-каталога.
  where:
    include:
      - src/DashSpec.Host/Data/**
      - src/DashSpec.Host/Services/Settings/**
      - src/DashSpec.Host/Services/HostBootstrapService.cs
      - src/DashSpec.Host/Configuration/DashSpecTomlRoot.cs
      - src/DashSpec.Host/Components/ControlCenter/**
      - plugins/DashSpec.Plugin.Admin/**
      - plugins/DashSpec.Plugin.Git/Components/**
      - plugins/DashSpec.Plugin.Git/Services/GitCatalogSettingsHandler.cs
    exclude:
      - connectors/**

decision:
  what: >-
    Настройки Host хранятся в WitDB: файл `%ProgramData%\DashSpec\host-settings.witdb`
    (переопределяется `[host] database_path`), таблица `host_settings` с ключом `(section, key)`
    и полями `value`, `updated_at`, `updated_by`. Рабочая конфигурация собирается наложением трёх
    слоёв снизу вверх: модуль хоста (`host/host-shell/dashhost-module`), затем `dash-spec.toml` с
    overlay `dev` / `local` (bootstrap и аварийное восстановление), сверху — WitDB `host_settings`
    (живые правки после первого сохранения в Control Center). Control Center живёт на
    `/admin/{section}` (страница — в `plugins/DashSpec.Plugin.Admin`,
    `host/control-center/plugin-owned-sections`) в форме «список слева | данные справа», за тем же
    доступом, что и Host; анонимного admin нет. Секреты в UI только на запись: пустое поле сохраняет
    прежнее значение, и формы никогда не возвращают пароль или секрет открытым текстом. Для backup в
    air-gap выгружается фрагмент TOML без секретов; автоматической записи в `local.toml` нет.
  trade_off: >-
    Bootstrap-TOML остаётся обязательным для холодного старта, пути к базе и коннекторов,
    поэтому после первого сохранения в Control Center рабочая конфигурация читается из двух мест.

alternatives:
  - id: sql-server-like-demo-api
    option: SQL Server, как у demo API.
    why: >-
      Лишняя зависимость для Host; избыточно для настроек вида «ключ — значение».
  - id: edit-local-toml-from-ui
    option: Править `local.toml` из UI.
    why: >-
      Блокировки файлов, права Windows-службы, нет аудита.
  - id: plain-sqlite
    option: Обычный SQLite через Microsoft.Data.Sqlite.
    why: >-
      Возможно, но WitDB уже стандарт в стеке Guiders.
  - id: settings-only-in-forge
    option: Хранить настройки только в Forge.
    why: >-
      Host должен оставаться generic-git; секреты принадлежат Host.

invariants:
  - id: control-center.settings-merge-order
    rule: >-
      Рабочая конфигурация — наложение модуля хоста, затем `dash-spec.toml` с overlay `dev` / `local`
      (`[presentation]` и `[dashboard] catalog_path` в нём отклоняются — `HostBootstrapTomlGuard`),
      сверху — WitDB `host_settings`.
    enforcement: manual
  - id: control-center.secrets-write-only
    rule: >-
      Секрет никогда не возвращается в формах открытым текстом; пустое значение в форме сохраняет
      хранимый секрет.
    enforcement: manual
  - id: control-center.admin-behind-access-gate
    rule: >-
      `/admin` доступен за тем же доступом, что и Host; анонимного admin нет.
    enforcement: manual
  - id: control-center.export-without-secrets
    rule: >-
      Выгружаемый TOML-фрагмент не содержит секретов открытым текстом.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: host/git-catalog/source
    kind: complements
  - target: host/git-catalog/push-sync
    kind: complements
  - target: compiler/resolution/registry
    kind: complements
  - target: host/control-center/plugin-owned-sections
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Host/Data/DashSpecHostDbContext.cs
        member: DashSpecHostDbContext.HostSettings
      role: subject
      invariants: [control-center.settings-merge-order]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/Settings/HostSettingsOverlayService.cs
        member: HostSettingsOverlayService.Apply
      role: enforces
      invariants: [control-center.settings-merge-order]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/HostBootstrapService.cs
        member: HostBootstrapService.LoadBootstrapWithHost
      role: enforces
      invariants: [control-center.settings-merge-order]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/Settings/HostSettingsService.cs
        member: HostSettingsService.UpsertSecret
      role: enforces
      invariants: [control-center.secrets-write-only]
    - anchor:
        family: code
        file: src/DashSpec.Host/Components/ControlCenter/HostAdminSection.razor
        member: HostAdminSection
      role: enforces
      invariants: [control-center.secrets-write-only]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Git/Components/GitCatalogSettingsSection.razor
        member: GitCatalogSettingsSection
      role: enforces
      invariants: [control-center.secrets-write-only]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/Settings/HostSettingsService.cs
        member: HostSettingsService.ExportTomlFragment
      role: enforces
      invariants: [control-center.export-without-secrets]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Git/Services/GitCatalogSettingsHandler.cs
        member: GitCatalogSettingsHandler.ExportTomlSection
      role: enforces
      invariants: [control-center.export-without-secrets]
    - anchor:
        family: code
        file: src/DashSpec.Host/Middleware/DashSpecAccessMiddleware.cs
        member: DashSpecAccessMiddleware.InvokeAsync
      role: enforces
      invariants: [control-center.admin-behind-access-gate]
    - anchor:
        family: code
        file: src/DashSpec.Host/Configuration/DashSpecTomlRoot.cs
        member: DashSpecTomlRoot
      role: subject
      invariants: [control-center.settings-merge-order]
---

## Хранилище

| | |
|---|---|
| Engine | **WitDB** via `OutWit.Database.EntityFramework` **14.0.2** (`src/DashSpec.Host/DashSpec.Host.csproj`; align Forge / CDP) |
| File | `%ProgramData%\DashSpec\host-settings.witdb` (override: `[host] database_path` в local TOML) |
| Table | `host_settings` — `(section, key)` PK, `value` text, `updated_at`, `updated_by` |

Секции на момент решения:

| Section | Keys (examples) |
|---------|-----------------|
| `access` | `api_key` |
| `catalog_git` | `enabled`, `url`, `branch`, `path`, `pull_interval_minutes`, `username`, `password`, `sync_webhook_secret`, `sync_repo_slug`, `sync_allow_unsigned`, `cache_directory` |

Сейчас при старте из WitDB читаются также секции `presentation` (`display_time_zone`, `language`,
`color_scheme`, `large_field_filter_layout`) и `report_time` (`HostSettingsSections`); строки
`catalog_git` читает и применяет плагин Git (`GitCatalogOptions.SettingsSectionId`).

## Control Center UI (Host Blazor)

Сейчас — страница `plugins/DashSpec.Plugin.Admin/Components/Pages/Admin.razor` («Settings»): `/admin`
показывает первую секцию, неизвестный id секции переносит на неё; состав секций —
`host/control-center/plugin-owned-sections`.

Route: `/admin` → redirect `/admin/access`; content at `/admin/{section}`.

Chrome: Forge/GH settings shape — **List | Data** (left section nav, right one-section pane).
Not a single scrolling form.

| Section id | Purpose |
|------------|---------|
| `access` | set/rotate API key |
| `catalog` | git url/branch/path/interval; **Sync now**; last sync status |
| `sync` | inbound URL; **Generate secret**; Forge `FORGE_DASHSPEC_WEBHOOK_*` |
| `export` | redacted TOML fragment (air-gap backup) |

Сейчас секций восемь: `access`, `presentation`, `monitoring`, `export` (Host), `catalog`, `sync` (плагин Git),
`links` (плагин Links), `my-view` (плагин Input, встроенный модуль).

Ops (not settings): Sync now → `GitCatalogSyncService` плагина Git (`host/git-catalog/push-sync`,
`host/git-catalog/plugin-owned-module`).

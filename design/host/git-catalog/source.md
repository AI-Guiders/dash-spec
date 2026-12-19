---
type: ADR
schema_version: 2
title: "Git catalog source"
description: >-
  Отчёты и `.dashcatalog` живут в git: Host подтягивает каталог через git CLI из любого remote,
  а адрес репозитория и учётные данные задаёт оператор в настройках Host.
status: accepted
implementation: >-
  Реализовано встроенным плагином DashSpec.Plugin.Git (см. host/git-catalog/plugin-owned-module):
  `GitCatalogOptions` (секция `[catalog_git]`), `GitCatalogSynchronizer` (git CLI: clone, затем
  fetch + reset), `GitCatalogSyncService`, `GitCatalogSyncBackgroundService` — первый sync сразу
  после старта, дальше каждые `pull_interval_minutes` (минимум 1; по умолчанию 15). Переменных
  окружения для секретов источника в коде нет. Тестов на поведение источника в репозитории нет.
language: ru-RU
tags: [dashspec, adr, git-catalog]

dod:
  domain: host
  object: git-catalog
  decision: source

boundaries:
  why: >-
    Спеки и `.dashcatalog` могут жить в git, а не только в папке рядом со службой. Host вызывает
    `git clone` / `git fetch`, поэтому годится любой remote, который понимает git CLI; URL и
    учётные данные — на стороне оператора, а не в репозитории dash-spec.
  when: >-
    Применяется, когда в настройке Host включён `[catalog_git]`. Не покрывает хранение адреса
    prod-репозитория и учётных данных в репозитории dash-spec, UI для git credential manager,
    права на отдельные записи каталога и привязку к одному git-хосту: remote понимает любой
    хост, который принимает git CLI (GitHub, GitLab, Forge, Gitea, Azure DevOps, внутренний git
    по HTTP).
  where:
    include:
      - plugins/DashSpec.Plugin.Git/**
      - src/DashSpec.Host/Configuration/DashSpecTomlRoot.cs
    exclude:
      - connectors/**

decision:
  what: >-
    Оператор задаёт источник каталога в `dash-spec.local.toml` на сервере Host секцией
    `[catalog_git]` (`enabled`, `url`, `branch`, `path`, `pull_interval_minutes`, `username`,
    `password`, `cache_directory`; ключи синхронизации по push — в `host/git-catalog/push-sync`).
    При `enabled = true` каталог холодного старта берётся из модуля хоста, и git не блокирует подъём
    службы; первый sync выполняется сразу после старта, дальше фоновая служба опрашивает репозиторий
    с интервалом `pull_interval_minutes` и делает `git clone` или `git fetch + reset` в каталог кэша
    (`cache_directory` или `%ProgramData%\DashSpec\git-catalogs\<hash url>`). Когда байты файла
    каталога или его путь меняются, состояние каталога заменяется и UI перезагружается. Секреты
    операции хранятся только в TOML или WitDB; переменные окружения `DASHSPEC_*` для них удалены.
  trade_off: >-
    Каталог холодного старта берётся из `.dashhost`: служба поднимается, не дожидаясь git, и
    свежий каталог появляется только после первого sync.

alternatives: []

invariants:
  - id: git-catalog.source-from-operator-settings
    rule: >-
      Адрес репозитория и учётные данные каталога берутся из настроек Host на сервере (TOML или
      WitDB); в репозитории dash-spec и в спеке их нет.
    enforcement: manual
  - id: git-catalog.start-without-git
    rule: >-
      При включённом `[catalog_git]` служба поднимается на каталоге из модуля хоста, не дожидаясь
      git; первый sync идёт после старта.
    enforcement: manual
  - id: git-catalog.reload-on-catalog-change
    rule: >-
      Sync заменяет состояние каталога и уведомляет перезагрузку только тогда, когда байты файла
      каталога или его путь изменились.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: host/catalog/dashcatalog
    kind: complements
  - target: host/git-catalog/push-sync
    kind: complements
  - target: host/git-catalog/plugin-owned-module
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Git/Configuration/GitCatalogOptions.cs
        member: GitCatalogOptions
      role: enforces
      invariants: [git-catalog.source-from-operator-settings]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Git/Services/GitCatalogSynchronizer.cs
        member: GitCatalogSynchronizer.SyncRepository
      role: enforces
      invariants: [git-catalog.source-from-operator-settings]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Git/Services/GitCatalogSyncBackgroundService.cs
        member: GitCatalogSyncBackgroundService.ExecuteAsync
      role: enforces
      invariants: [git-catalog.start-without-git]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Git/Services/GitCatalogSyncService.cs
        member: GitCatalogSyncService.SyncAsync
      role: enforces
      invariants: [git-catalog.reload-on-catalog-change]
---

## Настройка

Шаблон секции в `dash-spec.local.toml` на сервере Host:

Примеры ниже — в синтаксисе на момент решения; действующая форма — см. `language/syntax/single-unit-file-type`.

```toml
[catalog_git]
enabled = true
url = "https://<git-host>/<org>/<repo>.git"
branch = "main"
path = "catalogs/<name>.dashcatalog"
pull_interval_minutes = 15
username = "<user>"
password = "<secret>"
```

Сейчас файл каталога — `.ds`: значение `path` берётся как есть, а если файла нет и путь не кончается на
`.dashcatalog`, расширение `.dashcatalog` добавляется (`GitCatalogSynchronizer.SyncRepository`).

Ключи синхронизации по push (`sync_webhook_secret`, `sync_repo_slug`, `sync_allow_unsigned`)
описаны в `host/git-catalog/push-sync`; каталог кэша задаёт `cache_directory`.

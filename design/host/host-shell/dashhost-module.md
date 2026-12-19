---
type: ADR
schema_version: 2
title: "`.dashhost` — оболочка Host с контентом продукта"
description: >-
  Хром Host (catalog, язык и TZ, заголовок и подписи, topbar, внешние ссылки, видимые
  поверхности) описывается одним модулем `host` (в решении — файл `.dashhost`, сейчас `module host
  <id>` в `.ds`); ops-настройки и секреты остаются в TOML и WitDB.
status: accepted
implementation: >-
  Статус на дату решения (2026-09-25) в исходнике: разбор `@host` и его блоков; `!include
  "*.dashlayout"` с обязательным `scope host`; `[host] dashhost` только в ops TOML; порядок слотов
  topbar через HostTopbarLayoutResolver; жёсткий отказ от `[dashboard] catalog_path`,
  `[presentation]`, runtime `[[links]]`; демо `demo.dashhost` + `layouts/host-topbar.dashlayout`;
  Setup.exe через build-dashspec-setup.ps1. В коде сейчас: модуль хоста — `module host <id>` в
  `.ds` (samples/ai-landscape/ai-host.ds), разбирается в `HostDocument`
  (src/DashSpec.Modeling.Parse/Document/UnitProjector.fs): свойства в теле, блоки `configuration` /
  `presentation` (для неперенесённых модулей), `host` (место настроек —
  presentation/render-stack/stack-choice-and-theme-token), `links`, `surfaces`; каталог — `catalog =
  <id>` или `import catalogs from <Namespace>`; раскладка оболочки — `import layouts from
  <Namespace>` (борда `scope host`). `HostBootstrapTomlGuard` отвергает в bootstrap TOML
  `[dashboard] catalog_path`, `[presentation]` (ключи display_timezone, color_scheme,
  large_field_filter_layout) и `[[links]]`, в runtime TOML — `[[links]]`. `[host] dashhost`
  принимает путь к файлу или ссылку на модуль (`HostPathResolver.ResolveHostModulePath`). Класс
  `HostShellBootstrap` —
  src/DashSpec.Host/Configuration/HostShellBootstrap.cs. Адрес модуля берётся не только из `[host]
  dashhost`: код читает env DASHSPEC_HOST и ищет модуль автоматически
  (`HostBootstrapService.LoadBootstrapWithHost`) — см. «Изменено по коду» в разделе
  «Минимальный ops TOML». Не найдены: HostModuleParser, HostTypes, TopbarNav,
  HostTopbarLayoutResolver, demo.dashhost, build-dashspec-setup.ps1.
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
      - src/DashSpec.Host/Configuration/HostPathResolver.cs
      - src/DashSpec.Execution.Compilation/HostOpsResolution.cs
      - src/DashSpec.Host/Services/Presentation/HostExternalLinksProvider.cs
      - src/DashSpec.Modeling.Parse/Layout/LayoutModuleScopeValidator.fs
    exclude: []

decision:
  what: >-
    Модуль `host` — GDL block module в `.ds` (`module host <id>`; в решении — файл `.dashhost`), с
    блоками `catalog`, `configuration`, `presentation`, `!include layout` (board `scope host` для
    topbar / command bar), `links`, `surfaces`; сейчас настройки живут в свойствах тела и блоке
    `host` (presentation/render-stack/stack-choice-and-theme-token), раскладка подключается через
    `import layouts`; секреты и connection strings в модуле не пишутся. В модуле раскладки
    объявляется `scope host`: токены — зарезервированные id chrome Host, не card/filter ref отчёта.
    Bootstrap-указатель — `[host] dashhost` в `dash-spec.toml` / `dash-spec.local.toml` (рядом
    `[host] database_path`); если ключ не задан — переменная окружения `DASHSPEC_HOST`, затем
    автопоиск модуля `host` (см. «Изменено по коду»); из модуля `host` Host получает catalog,
    presentation, links, layout. `[dashboard] catalog_path`, `[presentation]`, runtime `[[links]]`
    удалены (parse error); catalog только из модуля `host`. Порядок наложения (низ → высокий): 1.
    модуль `host` (git / catalog_git) — SSOT контента продукта; 2. `dash-spec.toml` /
    `dash-spec.local.toml` — только ops: `[host] database_path`, `[access]`, `[catalog_git]`;
    3. WitDB `host_settings` — живое переопределение ops; 4. WitDB Control Center — живое
    переопределение ops (api_key, theme/TZ для оператора). `[presentation]` и `[[links]]` в
    ops/runtime TOML — ошибка загрузки.
  trade_off: ""

alternatives: []

invariants:
  - id: dashhost.catalog-from-module-only
    rule: >-
      Путь к каталогу Host берёт из модуля `host`; `[dashboard] catalog_path`, `[presentation]` и
      runtime `[[links]]` в TOML — ошибка загрузки.
    enforcement: manual
  - id: dashhost.host-key-then-env-then-autodiscovery
    rule: >-
      Адрес модуля `host` разрешается по порядку: `[host] dashhost` в `dash-spec.toml` /
      `dash-spec.local.toml` (путь к файлу или ссылка на модуль) → переменная окружения
      `DASHSPEC_HOST` → автопоиск модуля `host` в каталогах `<content root>/dashspec`, content root,
      `samples/ai-landscape`, `samples/demo`; ничего не найдено — ошибка старта.
    enforcement: manual
  - id: dashhost.secrets-stay-outside-module
    rule: >-
      Секреты и connection strings в модуле `host` не пишутся: api_key, catalog_git, database_path,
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
      На один deploy — один модуль `host`; отдельные host shells для записей каталога не вводятся.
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
  - target: presentation/render-stack/stack-choice-and-theme-token
    kind: complements
  - target: language/syntax/single-unit-file-type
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
        member: HostBootstrapService.LoadBootstrapWithHost
      role: enforces
      invariants: [dashhost.host-key-then-env-then-autodiscovery]
    - anchor:
        family: code
        file: src/DashSpec.Host/Configuration/HostPathResolver.cs
        member: HostPathResolver.ResolveHostModulePath
      role: enforces
      invariants: [dashhost.host-key-then-env-then-autodiscovery]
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

Примеры ниже — в синтаксисе на момент решения; действующая форма — см.
`language/syntax/single-unit-file-type`.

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

Сейчас — `module host <id>` в `.ds` (пример — `samples/ai-landscape/ai-host.ds`): свойства прямо в
теле модуля или в блоке `host` — место настроек
(presentation/render-stack/stack-choice-and-theme-token); блоки `configuration` / `presentation`
обслуживают неперенесённые модули (`HostBootstrapService.ApplyHostShell`); каталог — `catalog =
<id>` или `import catalogs from <Namespace>` (по индексу модулей); раскладка подключается через
`import layouts from <Namespace>`.

## `scope host` в `.dashlayout`

```text
@layout demo_topbar
scope host

[ catalog report_picker ]
[ nav ]
[ external_links ]
[ help settings ]
```

Сейчас — модуль раскладки `.ds` с `scope host` (пример —
`samples/ai-landscape/layouts/host-topbar.ds`: `[ brand [] catalog nav external_links help settings
]`); `report_picker` и `dashboard` — устаревшие псевдонимы слотов `catalog` и `nav`
(`ShellBoardSlotResolver`).

## Минимальный ops TOML

```toml
[host]
dashhost = "dashspec/demo.dashhost"
database_path = ""   # WitDB, обычно в dash-spec.local.toml
```

**Изменено по коду (отдельного решения нет).** Было: модуль разрешается только через `[host]
dashhost` — без env и без автопоиска; `[presentation]` в TOML — ошибка загрузки. Стало: если `[host]
dashhost` не задан (после наложения `dash-spec.toml`, `dash-spec.dev.toml`, `dash-spec.local.toml`),
`HostBootstrapService.LoadBootstrapWithHost` (src/DashSpec.Host/Services/HostBootstrapService.cs)
читает переменную окружения `DASHSPEC_HOST`, затем вызывает `TryAutoDiscoverHostSpec` — поиск модуля
`host` через `IReportCompiler.TryDiscoverHostSpecPath` в `<content root>/dashspec`, content root,
`samples/ai-landscape`, `samples/demo` (по `HostId` из файла проекта `*.dsproj`, иначе первый модуль
вида `host`; в среде E2E и при `DASHSPEC_SKIP_LOCAL_CONFIG=1` каталоги `samples/*` проверяются
первыми, файлы `.local.*` пропускаются); без результата — ошибка старта
«[host] dashhost is required…». Значение `[host] dashhost` — путь к файлу или ссылка на модуль
(`HostPathResolver.ResolveHostModulePath`, src/DashSpec.Host/Configuration/HostPathResolver.cs).
`HostBootstrapTomlGuard.RejectLegacyToml` отвергает `[presentation]` только по ключам
`display_timezone`, `color_scheme`, `large_field_filter_layout`; остальные ключи раздела (например,
`language`) guard не проверяет. Конвенция «host.ds рядом с хостом» в
`presentation/render-stack/stack-choice-and-theme-token` названа будущей; отдельного решения о порядке
разрешения адреса модуля в корпусе нет.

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

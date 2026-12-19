---
type: ADR
schema_version: 2
title: "Git catalog sync on push (webhook), poll as safety net"
description: >-
  Основной запуск синхронизации git-каталога — push-webhook на Host; редкий опрос остаётся
  страховкой на случай, когда webhook не дошёл.
status: accepted
implementation: >-
  Реализовано встроенным плагином DashSpec.Plugin.Git; тестов на webhook в репозитории нет. Контракт
  endpoint по коду описан в абзаце «Изменено по коду» в теле. Заголовок `X-Forge-Event` код не
  проверяет. Код не ограничивает интервал опроса: значение по умолчанию `pull_interval_minutes` — 15,
  минимум — 1.
language: ru-RU
tags: [dashspec, adr, git-catalog]

dod:
  domain: host
  object: git-catalog
  decision: push-sync

boundaries:
  why: >-
    Фоновый опрос каталога работает с `pull_interval_minutes = 15`. Для каталога отчётов это
    перебор: большинство тиков — no-op, а после push оператор всё равно ждёт до четверти часа.
    Forge уже отправляет исходящий `push` (post-receive → CI webhook с заголовками
    `X-Forge-Event`, `X-Forge-Signature`), поэтому на стороне Host нужен точечный consumer
    «пришёл push → sync сейчас», без платформенной шины событий.
  when: >-
    Применяется к Host с включённым `[catalog_git]`. Webhook — основной запуск, опрос не
    удаляется: webhook может не дойти (сеть, секрет, Host недоступен). Не входит в решение:
    платформенная шина событий (MassTransit, NATS, CloudEvents broker), фильтр путей в теле
    push, обнаружение всех DashSpec Host в сети и замена git remote на API одного хоста.
  where:
    include:
      - plugins/DashSpec.Plugin.Git/Endpoints/**
      - plugins/DashSpec.Plugin.Git/Security/**
      - plugins/DashSpec.Plugin.Git/Services/GitCatalogSyncService.cs
      - src/DashSpec.Host/Middleware/DashSpecAccessMiddleware.cs
    exclude:
      - src/DashSpec.Surface.Blazor/**

decision:
  what: >-
    Push webhook — основной способ синхронизации: `POST /v1/admin/catalog/sync` вызывает тот же
    sync с перезагрузкой UI. Опрос остаётся страховкой с редким интервалом (рекомендация
    360–1440 минут, не 15). Endpoint проверяет подпись HMAC, заголовок `X-Api-Key` или явный
    `sync_allow_unsigned`; без секрета и без обязательного ключа доступа неподписанный запрос
    принимается. Чужой push отбрасывается по `repo` / `ref` / `branch` против `[catalog_git]`.
    Дальше запускается существующий sync под lock (один sync за раз), и при изменении байтов каталога
    или его пути заменяется состояние каталога и уведомляется перезагрузка. Ответ — 200
    `{status, changed, catalogPath}` или 202 `{status: busy}`, если sync уже идёт; повторный POST
    без изменения байтов каталога даёт `changed: false` без лишней перезагрузки. Изменённые файлы push
    не разбираются: всегда полный sync ветки из `[catalog_git]`. Подпись —
    `HMAC-SHA256(secret, rawBody)` шестнадцатеричными цифрами в
    `X-Forge-Signature: sha256=<hex>`, сравнение constant-time.
  trade_off: >-
    Без webhook Host не узнаёт об изменениях до интервала страховки, поэтому URL на стороне
    Forge настраивается обязательно. Отказ от разбора тела push в v1 означает полный sync на
    любой push; при шуме нужен отдельный outbound URL только для репозитория каталога.

alternatives:
  - id: keep-fifteen-minute-poll
    option: Оставить опрос каждые 15 минут.
    why: >-
      Шум и задержка для пользователя: большинство тиков ничего не делают.
  - id: platform-event-library
    option: Платформенная библиотека событий.
    why: >-
      Один consumer — избыточно.
  - id: cloudevents-broker
    option: CloudEvents с брокером.
    why: >-
      Операционная нагрузка без выгоды при одном-двух listener'ах.
  - id: forge-plugin-alone-knows-the-host
    option: Только плагин Forge знает о Host, без общего контракта webhook.
    why: >-
      URL уже есть в схеме CI webhook — отдельный путь ничего не добавляет.

invariants:
  - id: git-catalog.webhook-primary-poll-safety-net
    rule: >-
      Webhook запускает sync немедленно; опрос остаётся и работает с редким интервалом.
    enforcement: manual
  - id: git-catalog.sync-single-flight
    rule: >-
      Sync выполняется под lock — один за раз; запрос во время sync получает ответ `busy` (202).
    enforcement: manual
  - id: git-catalog.sync-idempotent-per-tip
    rule: >-
      Повторный запрос, не меняющий байты файла каталога и его путь, даёт `changed: false` и не
      вызывает перезагрузку.
    enforcement: manual
  - id: git-catalog.webhook-fail-closed
    rule: >-
      Запрос к webhook проходит одну из проверок: подпись HMAC (при заданном секрете; подпись без
      заданного секрета отклоняется), заголовок `X-Api-Key` с ключом доступа Host или с секретом
      webhook'а, явный `[catalog_git] sync_allow_unsigned = true`; без секрета и без обязательного
      ключа доступа неподписанный запрос тоже принимается — проверки окружения Production в коде нет.
    enforcement: manual
  - id: git-catalog.repo-from-settings-only
    rule: >-
      Sync работает с адресом репозитория из настроек; URL из тела push не используется.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: host/git-catalog/source
    kind: extends
  - target: host/control-center/witdb-settings
    kind: complements
  - target: host/git-catalog/plugin-owned-module
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Git/Endpoints/GitCatalogSyncEndpoint.cs
        member: GitCatalogSyncEndpoint.HandleAsync
      role: enforces
      invariants: [git-catalog.repo-from-settings-only]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Git/Endpoints/GitCatalogSyncEndpoint.cs
        member: GitCatalogSyncEndpoint.TryMatchRepoFilter
      role: subject
      invariants: [git-catalog.repo-from-settings-only]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Git/Security/CatalogSyncWebhookAuth.cs
        member: CatalogSyncWebhookAuth.TryAuthorize
      role: enforces
      invariants: [git-catalog.webhook-fail-closed]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Git/Services/GitCatalogSyncService.cs
        member: GitCatalogSyncService.SyncAsync
      role: enforces
      invariants:
        - git-catalog.sync-single-flight
        - git-catalog.sync-idempotent-per-tip
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Git/Services/GitCatalogSyncBackgroundService.cs
        member: GitCatalogSyncBackgroundService.ExecuteAsync
      role: enforces
      invariants: [git-catalog.webhook-primary-poll-safety-net]
    - anchor:
        family: code
        file: src/DashSpec.Host/Middleware/DashSpecAccessMiddleware.cs
        member: DashSpecAccessMiddleware.IsAnonymousPath
      role: subject
      invariants: [git-catalog.webhook-fail-closed]
---

## Контракт endpoint

```text
POST /v1/admin/catalog/sync
Content-Type: application/json
X-Forge-Event: push          # или catalog.sync (alias)
X-Forge-Signature: sha256=<hex>   # если секрет задан
```

Сейчас: заголовок `X-Forge-Event` код не проверяет — `CatalogSyncWebhookAuth.EventHeader` только
объявлен.

Альтернатива auth (пилот): заголовок `X-Api-Key` = ingest/admin-подобный ключ Host (`[access]`
или отдельный `[catalog_sync] api_key`), если Forge не шлёт HMAC.

Сейчас: `[catalog_sync] api_key` в коде нет — заголовок `X-Api-Key` принимается с ключом доступа Host
или с самим секретом webhook'а (`CatalogSyncWebhookAuth.TryAuthorize`).

Порядок обработки:

1. Проверить подпись / API key.
2. Отфильтровать чужой push: `repo` / `ref` / `branch` не совпадают с `[catalog_git]` — ответ без sync.
3. Вызвать существующий sync (clone/fetch/reset) под lock (один sync за раз).
4. Если байты каталога изменились — заменить состояние каталога и уведомить перезагрузку.
5. Ответ: 200 `{ "status": "ok", "changed": true|false, "commit": "…" }` или 202, если sync уже идёт.

**Изменено по коду (отдельного решения нет).** Было: webhook не анонимный — при пустом секрете в
Production неподписанные запросы не принимаются, кроме явного `[catalog_git] sync_allow_unsigned = true`;
ответ — 200 `{status, changed, commit}`; чужой push — ответ без sync (в исходнике решения — 204).
Стало (`plugins/DashSpec.Plugin.Git/Endpoints/GitCatalogSyncEndpoint.cs`,
`plugins/DashSpec.Plugin.Git/Security/CatalogSyncWebhookAuth.cs`): проверка не пройдена — 401
`{status: "error", error}`; `catalog_git` выключен — 503 `{status: "disabled"}`; чужой push — 200
`{status: "skipped", reason}`; sync — 200 `{status, changed, catalogPath}` либо 202
`{status: "busy"}`, поля `commit` в ответе нет; неподписанный запрос без заголовков авторизации
принимается при `sync_allow_unsigned = true` и также когда секрет не задан и доступ по ключу не
обязателен (`CatalogSyncWebhookAuth.TryAuthorize`) — проверки окружения Production в коде нет.

## Payload (совместим с Forge push)

Минимальный JSON (camelCase):

```json
{
  "event": "push",
  "repo": "acme-license-usage",
  "ref": "refs/heads/main",
  "branch": "main",
  "commit": "a1b2c3d4…",
  "pusher": "oar:Agent"
}
```

Поля `event` / `pusher` необязательные.

## HMAC

- Секрет: `[catalog_git] sync_webhook_secret`.
- Подпись: `HMAC-SHA256(secret, rawBody)` → hex lower → заголовок `X-Forge-Signature: sha256=<hex>`.
- Сравнение — constant-time.

## Конфиг Host

Примеры ниже — в синтаксисе на момент решения; действующая форма — см. `language/syntax/single-unit-file-type`.

```toml
[catalog_git]
enabled = true
url = "https://forge.example/<org>/<repo>.git"
branch = "main"
path = "docs/dashspec/catalogs/demo.dashcatalog"
pull_interval_minutes = 720          # safety net; 15 — только lab
sync_webhook_secret = "<shared>"
# sync_repo_slug = "acme-license-usage"   # optional filter vs payload.repo
```

Сейчас файл каталога — `.ds`; если файл по `path` не найден и путь не кончается на `.dashcatalog`,
расширение `.dashcatalog` добавляется (`GitCatalogSynchronizer.SyncRepository`). Ключи секции те же
плюс `cache_directory`; значение по умолчанию `pull_interval_minutes` — 15, код не ограничивает
интервал снизу, кроме минимума в 1 минуту.

## Security

- Endpoint не светить в `/health`.
- Только внутренняя сеть / firewall на порт Host.
- Sync выполняется от учётной записи службы Host — без произвольных URL из payload (URL только из настроек).

## See also

- Producer: [FORGE-ADR-0005](https://github.com/AI-Guiders/agent-forge/blob/main/design/FORGE-ADR-0005-ci-webhook-bridge.md)
  (CI webhook bridge) и [FORGE-ADR-0067](https://github.com/AI-Guiders/agent-forge/blob/main/design/FORGE-ADR-0067-outbound-push-fanout.md)
  (outbound push fan-out) в репозитории agent-forge.

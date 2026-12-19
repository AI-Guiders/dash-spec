# Релизы DashSpec

Как выходит релиз платформы и что в него входит. Решение — [host/release/boundary](../design/host/release/boundary.md),
машинно-читаемая граница — [`architecture/release-manifest.json`](../architecture/release-manifest.json).

## Что такое релиз

Релиз = **тег `vX.Y.Z`** + артефакты на GitHub Releases + (для публичного контракта) пакет в NuGet.

В релиз входит **только платформа**:

| Что | Формат | Почему |
|------|--------|--------|
| `DashSpec.Host` | zip опубликованного приложения | вьюер — то, что разворачивают |
| `DashSpec.Cli` (`dsc`) | zip опубликованного приложения | второй корень композиции (plugins/composition/dsc-cli-composition-root) |
| `DashSpec.Abstractions` | `.nupkg` | публичный контракт SDK — единственное, что обещано авторам плагинов (§4.4) |

**Не входит**: продуктовые каталоги и спеки (живут в чужих репозиториях), локальные
переопределения (`*.local.*`), логи, `samples/ai-landscape/` (пример чужой предметной области),
`.local-workspace/`.

## Как это работает

```powershell
# 1. План — ничего не пишет, только показывает, что будет сделано
pwsh -File scripts/release.ps1

# 2. Резать: тег + push + черновик GitHub-релиза
pwsh -File scripts/release.ps1 -Execute

# 3. Опубликовать релиз (после ревью черновика)
pwsh -File scripts/release.ps1 -Execute -PublishRelease

# 4. Опубликовать пакет в NuGet (нужен $env:NUGET_API_KEY)
pwsh -File scripts/release.ps1 -Execute -PublishRelease -PushPackages
```

Скрипт сам:

1. проверяет состояние дерева, ветки, тега и наличие секции в `CHANGELOG.md`;
2. материализует дерево релиза через `git archive HEAD` — **только отслеживаемое содержимое**;
3. собирает решение и прогоняет тесты;
4. публикует приложения и упаковывает пакет;
5. **проверяет готовые артефакты** по границе (`scripts/verify-release-content.ps1`) и гоняет
   leak-gate (gitleaks);
6. достаёт примечания из секции `CHANGELOG.md` этой версии;
7. ставит тег, пушит его, создаёт GitHub-релиз (**черновиком**).

Пока не сказано `-Execute`, скрипт **ничего не пишет**: ни тега, ни push, ни релиза, ни пакета.

## Версии

| Линия | Где объявлена | Правило |
|-------|---------------|---------|
| Продукт (хост, CLI, плагины) | `Directory.Build.props` → `VersionPrefix` | растёт с каждым релизом; это же версия тега |
| Публичный контракт | `src/DashSpec.Abstractions/DashSpec.Abstractions.csproj` → `Version` | своя линия, bumped по semver **только** при изменении контракта |

Перед релизом: обновить `VersionPrefix`, перенести содержимое `[Unreleased]` в секцию
`## [X.Y.Z] - <дата>`, добавить ссылку сравнения внизу `CHANGELOG.md`.

## Граница содержимого — проверяется, а не обещается

```powershell
# проверить любую папку-артефакт
pwsh -File scripts/verify-release-content.ps1 -Path publish/host
```

Скрипт проверяет, что в папке нет запрещённых путей, и гоняет gitleaks по
[`.gitleaks.toml`](../.gitleaks.toml). Правила закрытого контента лежат в самом конфиге
(конфиг сам себя исключает — там эти слова цитируются в регулярках).

**Если нужно ослабить проверку — это правка ADR, а не комментарий в коде.**

## NuGet: публикация контракта отложена

`DashSpec.Abstractions` собирается и едет в релиз как артефакт, но **в NuGet не публикуется**.
Решение plugins/abstractions/sdk («DashSpec SDK») принято со статусом *«Accepted (packaging phased)»* — решение о
NuGet-доставке есть, упаковки нет. Публиковать сейчас незачем: потребительского пути нет — шаблон
плагина (`templates/dashspec-extension`) и коннекторы монорепо берут контракт через
`ProjectReference` в исходники.

Когда публиковать — вместе с первым внешним автором плагина. Для этого нужны три вещи:
запись **Trusted Publishing** для этого репозитория на nuget.org, шаблон как NuGet-пакет со
ссылкой на пакет контракта, и `sdk_min`/`sdk_max` в манифесте плагина.

Пока обещания нет — в манифесте релиза это записано как решение
([`architecture/release-manifest.json`](../architecture/release-manifest.json) → `nuget.status = deferred`),
а не как публикуемый пакет.

## Что дальше

- **CI не настроен** (0 workflows). Пока сборка и тесты идут локально из скрипта релиза; при
  появлении CI его шаги должны вызывать те же `scripts/`, а не дублировать команды.
- **Устранённый долг:** маршрут `/admin` принадлежит `DashSpec.Plugin.Admin`; Links и Git-синхронизация
  принадлежат своим плагинам. Host регистрирует собственные секции через общий реестр и сохраняет
  общий settings-store и access middleware ([Control Center](../design/host/control-center/plugin-owned-sections.md),
  [Git](../design/host/git-catalog/plugin-owned-module.md)).

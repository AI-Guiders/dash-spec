---
type: ADR
schema_version: 2
title: "Релизная граница — в релиз попадает только платформа, сборка идёт из git-дерева тега"
description: >-
  Содержимое релиза объявлено машинно-читаемым манифестом и проверяется гейтом; релиз собирается из
  `git archive` тега, а не из рабочего каталога, и по умолчанию создаётся черновиком.
status: accepted
implementation: >-
  Внедрено: манифест `architecture/release-manifest.json` (приложения DashSpec.Host и DashSpec.Cli,
  артефакт DashSpec.Abstractions, `nuget.status = deferred`, `forbiddenInArtifacts`, `leakGate`),
  скрипты `release.ps1` (`git archive HEAD`, черновик по умолчанию, `-Execute`, `-PublishRelease`;
  параметр `-PushPackages` сохранён, но бросает ошибку), `verify-release-content.ps1`,
  `VersionPrefix` в `Directory.Build.props` (0.5.1); своя линия контракта — `<Version>0.2.0</Version>`
  в src/DashSpec.Abstractions/DashSpec.Abstractions.csproj. Оба ограничения из раздела «Известные
  ограничения» сняты, поэтому `knownLimits` в манифесте пуст: соседние репозитории подключены
  пакетами `AIGuiders.Platform.*` с версиями (ссылок по абсолютным путям в `*.csproj` и `*.props`
  нет); страница `Admin.razor` перенесена в плагин
  (plugins/DashSpec.Plugin.Admin/Components/Pages/Admin.razor, host/control-center/plugin-owned-sections),
  её путь в тестах встречается только в `ControlCenterSectionRegistryTests`. Не внедрено: тестов на
  манифест и скрипты релиза в `tests` нет.
language: ru-RU
tags: [dashspec, adr, release]

dod:
  domain: host
  object: release
  decision: boundary

boundaries:
  why: >-
    Репозиторий публичный и одновременно служит источником истины для чужих продуктов: их каталоги и
    спеки живут в других репозиториях и тянутся сюда через `import`. Значит, граница «что принадлежит
    платформе, а что — не платформе» проходит прямо через содержимое платформенного репозитория.
    Состояние на 2026-12-07: релизов не было ни одного (0 тегов, 0 GitHub Releases, 0 workflows);
    `CHANGELOG.md` упоминает `[0.3.0]` и `[0.2.0]`, но соответствующих тегов нет — ссылки на
    «релизы» в changelog мертвы; версия объявлена в трёх местах по-разному — продукт (`DashSpec.Host`),
    changelog и публичный контракт (`DashSpec.Abstractions`, своя линия); релизной механики не было
    (ни `dotnet pack` в скрипте, ни тега, ни публикации пакета); проверка содержимого артефакта на
    границу не была автоматизирована — leak-gate жил только как pre-commit-фильтр на дифф.
  when: >-
    Применяется к сборке релиза платформы и к проверке готового каталога артефакта. Публикация SDK в
    NuGet отложена: решение о NuGet-доставке контрактов принято, упаковка не сделана; потребительского
    пути нет — шаблон плагина (`templates/dashspec-extension`) и коннекторы монорепо берут контракт через
    `ProjectReference` в исходники. Для публикации нужны три отсутствующие вещи: запись Trusted
    Publishing для этого репозитория на nuget.org, шаблон, доставляемый как NuGet-пакет и
    ссылающийся на пакет контракта, и `sdk_min`/`sdk_max` в манифесте плагина. Публикация пойдёт
    вместе с первым внешним автором плагина — не раньше.
  where:
    include:
      - architecture/release-manifest.json
      - scripts/release.ps1
      - scripts/verify-release-content.ps1
      - Directory.Build.props
      - .gitleaks.toml
    exclude: []

decision:
  what: >-
    Граница содержимого — машинно-читаемая, в одном месте: `architecture/release-manifest.json`
    объявляет приложения (что собирается как исполняемый артефакт: `DashSpec.Host` — вьюер — и
    `DashSpec.Cli`, второй корень композиции), артефакты (библиотеки, которые собираются и едут в
    релиз: `DashSpec.Abstractions` — публичный контракт SDK, единственное, что обещано авторам
    плагинов), публикацию в NuGet (отложена и записана как решение `nuget.status = deferred`, а не
    как обещание — скрипт не может выполнить то, что манифест лишь обещает), `forbiddenInArtifacts`
    (чего в артефакте быть не должно: локальные переопределения `*.local.*`, `*.local.ds`, логи,
    примеры чужой предметной области, локальные каталоги), `leakGate` (конфиг утечки как
    обязательный гейт артефакта) и `knownLimits` (что релиз не гарантирует). Релиз материализуется
    через `git archive HEAD` во временный каталог и собирается там, а не из рабочего каталога: в
    артефакт физически не могут попасть локальные каталоги, локальные host-модули, логи и прочие
    незакоммиченные файлы; артефакт соответствует ровно одному коммиту — тому, что помечен тегом;
    дерево релиза воспроизводимо из тега в любой момент. Граница проверяется, а не обещается:
    `scripts/verify-release-content.ps1` — гейт, проверяет готовый каталог артефакта по
    `forbiddenInArtifacts` и прогоняет leak-gate; он применим отдельно от релиза (CI, ручная проверка
    опубликованной папки), а `scripts/release.ps1` вызывает его до того, как что-либо режется.
    Версии — раздельные линии, каждая объявлена в одном месте: продукт (`Directory.Build.props` →
    `VersionPrefix`) — версия хоста и CLI, она же версия релиза и тега `vX.Y.Z`; публичный контракт
    `DashSpec.Abstractions` — своя линия, растёт по semver только при изменении самого контракта;
    внутренние проекты версионируются вместе с продуктом. Релиз по умолчанию — черновик:
    `scripts/release.ps1` без `-Execute` только показывает план; `-Execute` ставит тег, пушит его и
    создаёт черновик GitHub-релиза; публикуется он только с `-PublishRelease`; публикацию пакета в
    NuGet локальный скрипт не выполняет вовсе.
  trade_off: >-
    Раздельные линии версий требуют дисциплины: контракт версионируется отдельно, продукт — нет.

alternatives: []

invariants:
  - id: release.manifest-declares-content
    rule: >-
      Содержимое релиза объявлено в одном машинно-читаемом месте —
      `architecture/release-manifest.json`: приложения, артефакты, публикация, запрещённые пути,
      гейт утечки, известные ограничения.
    enforcement: manual
  - id: release.build-from-tag-tree
    rule: >-
      Релиз собирается из `git archive HEAD` во временном каталоге, а не из рабочего каталога:
      артефакт равен коммиту, помеченному тегом, и воспроизводится из тега.
    enforcement: manual
  - id: release.gate-before-cutting
    rule: >-
      `scripts/release.ps1` вызывает `scripts/verify-release-content.ps1` до того, как что-либо
      режется; гейт проверяет `forbiddenInArtifacts` и прогоняет leak-gate и применим отдельно от
      релиза.
    enforcement: manual
  - id: release.nuget-deferred
    rule: >-
      Публикация SDK в NuGet отложена и записана в манифесте как решение (`nuget.status =
      deferred`); локальный скрипт её не выполняет.
    enforcement: manual
  - id: release.separate-version-lines
    rule: >-
      Продукт версионируется в одном месте (`Directory.Build.props` → `VersionPrefix`) и задаёт
      версию релиза и тега `vX.Y.Z`; публичный контракт `DashSpec.Abstractions` идёт своей линией по
      semver только при изменении контракта; внутренние проекты — вместе с продуктом.
    enforcement: manual
  - id: release.draft-by-default
    rule: >-
      Без `-Execute` скрипт показывает план; `-Execute` ставит тег и создаёт черновик GitHub-релиза;
      публикация — только с `-PublishRelease`.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: plugins/abstractions/sdk
    kind: complements
  - target: plugins/composition/dsc-cli-composition-root
    kind: complements
  - target: host/host/shell-composed-view
    kind: complements
  - target: host/control-center/plugin-owned-sections
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: architecture/release-manifest.json
      role: subject
      invariants: [release.manifest-declares-content]
    - anchor:
        family: code
        file: scripts/release.ps1
      role: enforces
      invariants:
        - release.build-from-tag-tree
        - release.gate-before-cutting
        - release.nuget-deferred
        - release.draft-by-default
    - anchor:
        family: code
        file: scripts/verify-release-content.ps1
      role: enforces
      invariants: [release.gate-before-cutting]
    - anchor:
        family: code
        file: Directory.Build.props
      role: enforces
      invariants: [release.separate-version-lines]
---

## Известные ограничения

- **Соседние репозитории берутся из рабочих деревьев машины, а не из зафиксированных коммитов.**
  Дерево релиза — из тега, но `guiders-platform` и `guiders-fsharp` подключаются по абсолютному пути
  к тому, что лежит на диске. Тот же тег, собранный позже, может отличаться. Причина: топология
  федерации не объявлена машинно-читаемо — связь живёт относительными путями в project-файлах.
  Лечится расширением машинно-читаемого манифеста состава федерации (каталог `docs/adoption/`
  репозитория платформы), из которого выводятся и project-файлы, и CI.
  Сейчас — соседние репозитории подключены пакетами `AIGuiders.Platform.*` с версиями; ссылок по
  абсолютным путям в `*.csproj` и `*.props` нет, ограничения в коде нет.
- **Известный долг:** `src/DashSpec.Host/Components/Pages/Admin.razor` (`/admin`,
  `/admin/{SectionId}`) — страница в хосте. Хост должен быть тонким корнем композиции
  (host/host/shell-composed-view); админка — продуктовая поверхность, ей место в плагине. Пока не
  перенесена, она числится в явном списке ядерных страниц теста, то есть долг виден, а не спрятан.
  Сейчас — страница перенесена в плагин
  (`plugins/DashSpec.Plugin.Admin/Components/Pages/Admin.razor`,
  host/control-center/plugin-owned-sections); долг снят, `knownLimits` в манифесте пуст.

---
type: ADR
schema_version: 2
title: >-
  DashSpec Studio как вертикальный плагин хоста с изолированными авторскими черновиками (Draft
  Overlay) и Git-публикацией
description: >-
  Studio — вертикальный плагин хоста (`id = studio`, страница `/studio`): каждый автор правит
  спецификации в своём изолированном черновике в памяти, публикация идёт атомарно под
  оптимистической блокировкой по SHA-256 и опциональным git-коммитом, а зрители видят только
  опубликованный каталог.
status: accepted
implementation: >-
  Внедрено в `plugins/DashSpec.Plugin.Studio` (id `studio`, tier `extended`, страница `/studio`):
  `StudioWorkspaceService` хранит черновики по авторам в памяти (`_authorDrafts`: автор →
  относительный путь → `StudioDraftDocument` с `BaseContentHash` — SHA-256 нормализованного
  текста, первые 16 hex-знаков), правки текста и структурные правки (`UpdateDraftAsync`,
  `ApplyStructuralEditAsync` через `DashSpecStructuralPlanner`), диагностику
  (`InspectDocumentAsync`, `EvaluateDiagnosticsOnlyAsync`) и сборку превью по тексту черновика без
  записи на диск (`BuildTypedGraphsAndPreview`); публикация — `PublishAuthorDraftsAsync` под
  `SemaphoreSlim` с диагностикой, проверкой хешей и флагом `forceOverwriteConflicts`, затем
  `StudioGitService.CommitFiles` (если выбран коммит) и `reloadSignal.Notify()` (порт
  `IDevSpecReloadSignal`, а не `DevSpecReloadNotifier` напрямую). Сервисы `StudioPresenceTracker`
  (Singleton) и `StudioGitService` (status / diff / log / commit) зарегистрированы в
  `StudioDashSpecPlugin`. Отдельных типов `StudioAuthorSession` и `StudioPreviewCompiler` нет — их
  роль у `StudioWorkspaceService`. Команда `show host studio` работает через запись `studio` в
  `HostSurfaceCatalog` плагина команд
  (`plugins/DashSpec.Plugin.Commands/Commands/HostSurfaceCatalog.cs`), а не через код плагина
  Studio; ссылку на Studio в оболочку хоста даёт `HostStudioLink.razor`. Языковое ядро на месте:
  `src/DashSpec.CodeCenter` и `src/DashSpec.Modeling.Language.Adapters.DashSpec`. Не внедрено:
  сброс черновиков в `.studio-drafts/` (черновики живут только в памяти процесса); тестов на Studio
  в `tests` нет — все инварианты проверяются вручную. Атомарной записи файлов код не делает — см.
  абзац «Изменено по коду» в разделе «Двухконтурная модель на одном сервере».
language: ru-RU
tags: [dashspec, adr, studio]

dod:
  domain: plugins
  object: studio
  decision: host-plugin

boundaries:
  why: >-
    Отказ от внешней WPF-оболочки (`DashSpec.CodeCenter.Plugin`): исторически в репозитории
    `dash-spec` находился проект `src/DashSpec.CodeCenter.Plugin` (`net11.0-windows`, `UseWPF=true`),
    который зависел от внешнего WPF-репозитория и предоставлял три упрощённые проекции на базовых
    контролах WPF (`TextBlock`, `ListView`, `WrapPanel`); он не умел рендерить настоящие карточки,
    графики, матрицу, фильтры и `command_bar`, а также нарушал автономность open-source репозитория
    `dash-spec`. При этом в целевой топологии работает один сервер `DashSpec.Host`, на который по
    сети заходят пользователи с разных машин: зрители работают с опубликованным каталогом отчётов на
    маршруте `/`, а несколько авторов одновременно открывают Studio (`/studio`) для редактирования
    спецификаций `.ds` и `.sql` того же каталога. Прямая запись авторов в рабочую папку сервера
    (`DashSpecHostContext.Catalog.FullPath`) приводила бы к тому, что промежуточное сохранение
    синтаксически неполного `.ds`-файла ломает рабочий дашборд у всех зрителей на `/`; два автора,
    открывшие один модуль с разных машин, молча перезаписывают правки друг друга; `git status` и
    `git commit` в общей директории смешивают незавершённые правки разных людей.
  when: >-
    Применяется к авторингу спецификаций `.ds` / `.sql` каталога на одном сервере с несколькими
    ролями (зрители и одновременные авторы). Ограничение: черновики хранятся в памяти процесса
    `DashSpec.Host` (с возможностью сброса в локальный `.studio-drafts/` при необходимости переживать
    рестарт процесса); финальный источник истины остаётся опубликованный Git-каталог на диске.
  where:
    include:
      - plugins/DashSpec.Plugin.Studio/**
      - src/DashSpec.CodeCenter/**
      - src/DashSpec.Modeling.Language.Adapters.DashSpec/**
      - src/DashSpec.Abstractions/Viewer/IDevSpecReloadSignal.cs
    exclude: []

decision:
  what: >-
    Проект `src/DashSpec.CodeCenter.Plugin` (и зависимость от внешнего WPF-репозитория) удаляется из
    `DashSpec.slnx`; языковое ядро `src/DashSpec.CodeCenter` (`DashSpecConceptGraphBuilder`,
    `DashSpecDocumentLanguageProfile`, `DashSpecCompletion`, `DashSpecStructuralPlanner`,
    `DashSpecDiagnosticRules`) и `src/DashSpec.Modeling.Language.Adapters.DashSpec`
    (`DashSpecSymbolIndex`, `DashSpecLanguageBackend`) сохраняются и становятся движком нового
    вертикального плагина `plugins/DashSpec.Plugin.Studio` (`id = "studio"`). Плагин реализует
    `IDashSpecPlugin` и `IDashSpecEndpointContributor`, автоматически регистрирует свою сборку в
    Blazor Router (`AdditionalAssemblies`) для маршрута `/studio` и интегрируется с `command_bar`
    (`show host studio`). На сервере строго разделяются два контура: контур 1 — Published Runtime
    (`/`) читает только опубликованные файлы на диске (Git Working Tree), и зрители никогда не видят
    незавершённые черновики авторов; контур 2 — Studio Authoring Sandboxes (`/studio`): у каждого
    автора своя сессия с BaseSnapshot (SHA-256 файлов на момент старта правки), DraftOverlay
    (`Map<RelativePath, DraftDocument>`), сессией CodeCenter (DocumentSession + ConceptGraph +
    Diagnostics) и изолированной компиляцией и резолвом черновика в памяти; `StudioPresenceTracker`
    (Singleton) показывает всем авторам, кто какой файл сейчас смотрит или правит. Правки текста
    `.ds` (или структурные правки через форму `DashSpecStructuralPlanner`) меняют только DraftOverlay
    сессии в памяти; на каждом изменении DashSpec.CodeCenter перестраивает `DashSpecConceptGraph`,
    проверяет диагностические правила и инварианты, а черновик валидируется и резолвится с учётом
    оверлея без записи на диск. При открытии или редактировании файла фиксируется `BaseContentHash`
    (SHA-256 содержимого файла на диске); `StudioPresenceTracker` транслирует в дерево файлов бейджи
    присутствия. Если автор А опубликовал файл, пока автор Б держал его в черновике, у автора Б
    `BaseContentHash != DiskContentHash`: Studio помечает файл конфликтом (`HasUpstreamConflict`,
    бейдж «Конфликт!»), показывает diff между диском и черновиком и блокирует публикацию до явного
    разрешения: принять диск (`DiscardDraftAsync`) или перебазировать черновик на диск
    (`RebaseDraftOntoDiskAsync`). Публикация черновика (кнопка Publish с флажком коммита в Git)
    выполняется под серверным `SemaphoreSlim`: проверяется отсутствие ошибок
    компиляции в модифицированных модулях; проверяется совпадение `BaseContentHash` с текущим
    состоянием на диске для всех файлов из `DraftOverlay` (если не выбран явный force-rebase после
    просмотра конфликта); ни один файл не записывается, пока все проверки не пройдены, затем файлы
    записываются по очереди обычной записью; если каталог находится в
    Git-репозитории и автор выбрал `Commit`, вызывается `git add -- <files>` и
    `git commit --author="<Имя автора> <имя-автора>@dashspec.studio>" -m "<message>"`; вызывается
    нотификатор перезагрузки dev-spec, чтобы зрители на `/` получили обновлённый каталог.
  trade_off: >-
    Черновики хранятся в памяти процесса `DashSpec.Host` и переживают рестарт только при сбросе в
    локальный `.studio-drafts/`; финальным источником истины остаётся опубликованный Git-каталог на
    диске.

alternatives:
  - id: external-wpf-shell
    option: Внешняя WPF-оболочка `DashSpec.CodeCenter.Plugin`.
    why: >-
      три упрощённые проекции на базовых контролах WPF; не умеет рендерить настоящие карточки, графики,
      матрицу, фильтры и `command_bar`; нарушает автономность open-source репозитория `dash-spec`.
  - id: direct-writes-to-server-workdir
    option: Прямая запись авторов в рабочую папку сервера.
    why: >-
      промежуточное сохранение неполного `.ds` ломает дашборд у всех зрителей; два автора молча
      перезаписывают правки друг друга; `git status` и `git commit` в общей директории смешивают
      незавершённые правки разных людей.

invariants:
  - id: studio.viewers-see-published-only
    rule: >-
      Зрители на `/` читают только опубликованные файлы на диске; незавершённые черновики авторов им
      не видны.
    enforcement: manual
  - id: studio.drafts-isolated-per-author
    rule: >-
      Каждый автор работает в своём изолированном черновике в памяти; правки меняют только его draft
      overlay, без записи на диск до публикации.
    enforcement: manual
  - id: studio.publish-validates-before-write
    rule: >-
      Публикация выполняется только при отсутствии ошибок компиляции в модифицированных модулях.
    enforcement: manual
  - id: studio.optimistic-concurrency-by-sha256
    rule: >-
      При публикации проверяется совпадение `BaseContentHash` (SHA-256) с диском для всех файлов
      черновика; при расхождении файл помечается конфликтом, и слепая перезапись блокируется до
      явного разрешения.
    enforcement: manual
  - id: studio.publish-atomic-under-lock
    rule: >-
      Публикация идёт под серверным `SemaphoreSlim`; ни один файл не записывается, пока все
      черновики автора не прошли диагностику и проверку хешей; сами файлы записываются по очереди
      обычной записью (`File.WriteAllTextAsync`), без временного файла и переименования.
    enforcement: manual
  - id: studio.git-commit-with-author
    rule: >-
      Если каталог находится в Git-репозитории и автор выбрал `Commit`, выполняется
      `git add -- <files>` и
      `git commit --author="<Имя автора> <имя-автора>@dashspec.studio>" -m "<message>"`.
    enforcement: manual
  - id: studio.publish-notifies-viewers
    rule: >-
      После публикации вызывается нотификатор перезагрузки dev-spec, чтобы зрители на `/` получили
      обновлённый каталог.
    enforcement: manual
  - id: studio.no-external-wpf-dependency
    rule: >-
      Плагин не зависит от внешних WPF-репозиториев; языковое ядро CodeCenter работает внутри
      родного веб-стека.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/layout/assembled-slot-plane
    kind: complements
  - target: presentation/render-stack/stack-choice-and-theme-token
    kind: complements
  - target: plugins/composition/dsc-cli-composition-root
    kind: complements
  - target: language/syntax/unified-graph-pipeline-and-typed-ast
    kind: complements
  - target: language/construct/hierarchy-three-tiers
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Studio/StudioDashSpecPlugin.cs
        member: StudioDashSpecPlugin
      role: subject
      invariants: [studio.no-external-wpf-dependency]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Studio/Services/StudioWorkspaceService.cs
        member: StudioWorkspaceService.UpdateDraftAsync
      role: enforces
      invariants:
        - studio.drafts-isolated-per-author
        - studio.viewers-see-published-only
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Studio/Services/StudioWorkspaceService.cs
        member: StudioWorkspaceService.PublishAuthorDraftsAsync
      role: enforces
      invariants:
        - studio.publish-validates-before-write
        - studio.publish-atomic-under-lock
        - studio.optimistic-concurrency-by-sha256
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Studio/Services/StudioWorkspaceService.cs
        member: StudioDraftDocument
      role: subject
      invariants: [studio.optimistic-concurrency-by-sha256]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Studio/Services/StudioGitService.cs
        member: StudioGitService.CommitFiles
      role: enforces
      invariants: [studio.git-commit-with-author]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Studio/Services/StudioPresenceTracker.cs
        member: StudioPresenceTracker.UpdateAuthor
      role: enforces
      invariants: [studio.drafts-isolated-per-author]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Viewer/IDevSpecReloadSignal.cs
        member: Notify
      role: enforces
      invariants: [studio.publish-notifies-viewers]
---

## Двухконтурная модель на одном сервере

```text
┌───────────────────────────────────────────────────────────────────────────┐
│                              DashSpec.Host                                │
│                                                                           │
│  [ Контур 1: Published Runtime (/) ]                                      │
│    Читает только опубликованные файлы на диске (Git Working Tree).        │
│    Зрители никогда не видят незавершённые черновики авторов.              │
│                                                                           │
│  [ Контур 2: Studio Authoring Sandboxes (/studio) ]                       │
│    Автор A (машина 1) ──► StudioAuthorSession(A)                          │
│      • BaseSnapshot (SHA-256 файлов на момент старта правки)              │
│      • DraftOverlay: Map<RelativePath, DraftDocument>                     │
│      • CodeCenter DocumentSession + ConceptGraph + Diagnostics            │
│      • Изолированная компиляция и резолв черновика в памяти               │
│                                                                           │
│    Автор B (машина 2) ──► StudioAuthorSession(B)                          │
│      • Свой независимый DraftOverlay                                      │
│                                                                           │
│  [ StudioPresenceTracker (Singleton) ]                                    │
│    Показывает всем авторам, кто какой файл сейчас смотрит или правит.     │
│                                                                           │
│  [ Atomic Publish & Git Gate ]                                            │
│    1. Валидация черновика компилятором (0 ошибок)                         │
│    2. Проверка SHA-256 базовых версий файлов (Optimistic Concurrency)     │
│    3. Атомарная запись на диск + опциональный `git commit` с именем автора│
│    4. Вызов DevSpecReloadNotifier.Notify() → обновление контура зрителей  │
└───────────────────────────────────────────────────────────────────────────┘
```

Сейчас: типа `StudioAuthorSession` в коде нет — черновики по авторам хранит
`StudioWorkspaceService` (`_authorDrafts`, `plugins/DashSpec.Plugin.Studio/Services/StudioWorkspaceService.cs`);
превью черновика собирает `StudioWorkspaceService.BuildTypedGraphsAndPreview`; публикация вызывает
`IDevSpecReloadSignal.Notify()` — порт, который хост адаптирует к `DevSpecReloadNotifier`
(`src/DashSpec.Host/Configuration/ViewerHostPortAdapters.cs`).

**Изменено по коду (отдельного решения нет).** Было: файлы записываются на диск атомарно. Стало:
публикация идёт под серверным `SemaphoreSlim` (`_publishLock` в
`plugins/DashSpec.Plugin.Studio/Services/StudioWorkspaceService.cs`), и ни один файл не
записывается, пока все черновики автора не прошли диагностику и проверку хешей по SHA-256; после
этого файлы записываются по очереди обычной записью `File.WriteAllTextAsync` — без временного
файла и переименования.

## Состав рабочих проекций `/studio`

В интерфейсе `/studio` автору доступны четыре синхронизированные проекции:

- **Explorer & Presence (слева):** логическое дерево модулей каталога (`catalog`, `report`, `layout`,
  `dashflow`, `sources`, `theme`, `chrome`, `commands`) и файлов `.ds`/`.sql`, фильтрация,
  индикаторы `Draft`, `Git Modified`, `Conflict` и бейджи других активных авторов.
- **Code & Diagnostics (`DashSpec.CodeCenter`):** редактор `.ds` с номерами строк, мгновенной
  диагностикой компилятора (`DashSpecDiagnosticService` + `DashSpecDiagnosticRules`), подсказками
  автодополнения (`DashSpecCompletion`) и быстрым переходом к определениям символов
  (`DashSpecSymbolIndex`).
- **Structure & Outline (`DashSpecConceptGraph`):** иерархическое дерево узлов AST открытого модуля
  (секции, карточки, фильтры, раскладки, таблицы) с навигацией и быстрой вставкой шаблонных
  конструктов Tier 1/2/3 (`language/construct/hierarchy-three-tiers`).
- **Resolved Cards, Wiring & Live Preview:** таблица разрешённых карточек отчёта (`ResolvedSpecExport`
  с источниками, фильтрами, диаграммами и параметрами), граф связей модулей и встроенное живое
  превью дашборда.
- **Diff & Git Bar:** построчный diff между черновиком автора и опубликованным файлом на диске, а
  также `git status` / `git log` / `git diff` репозитория каталога.

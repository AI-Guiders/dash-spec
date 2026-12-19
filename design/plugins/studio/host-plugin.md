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
  Из шапки оригинала: реализован в `plugins/DashSpec.Plugin.Studio` (id = studio) —
  `StudioWorkspaceService` (индексация .ds/.sql модулей + Presence), `StudioAuthorSession`
  (изолированный In-Memory Draft Overlay на автора + сессии DashSpec.CodeCenter + оптимистическая
  блокировка по SHA-256), `StudioPreviewCompiler` (валидация и резолв черновика без записи на диск),
  `StudioGitService` (git status/diff/commit + атомарная публикация в Published Catalog с
  триггером DevSpecReloadNotifier), страница /studio (Explorer + Code/Structure/Wiring & SQL + Live
  Preview + Diff & Publish); старый WPF-плагин DashSpec.CodeCenter.Plugin удалён. На момент
  переезда: типов `StudioAuthorSession` и `StudioPreviewCompiler` в коде нет — черновики по авторам
  (`GetAuthorDrafts(authorId)`), диагностика и правки (`UpdateDraftAsync`,
  `ApplyStructuralEditAsync`, `EvaluateDiagnosticsOnlyAsync`) и публикация
  (`PublishAuthorDraftsAsync` под `SemaphoreSlim`, с `forceOverwriteConflicts`) живут в
  `StudioWorkspaceService`; публикация дёргает `IDevSpecReloadSignal.Notify()`, а не
  `DevSpecReloadNotifier` напрямую; интеграция с `command_bar` (`show host studio`) в коде плагина и
  хоста не найдена (есть `HostStudioLink.razor`); сброс черновиков в `.studio-drafts/` не реализован;
  файлов тестов с именем Studio в `tests` не найдено.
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
    `BaseContentHash != DiskContentHash`: Studio помечает файл статусом `Conflict (Upstream
    Changed)`, показывает diff между диском и черновиком и блокирует слепую перезапись до явного
    разрешения (`Accept Disk`, `Keep Draft & Rebase`). Публикация черновика (`Publish to Catalog` /
    `Publish & Git Commit`) выполняется под серверным `SemaphoreSlim`: проверяется отсутствие ошибок
    компиляции в модифицированных модулях; проверяется совпадение `BaseContentHash` с текущим
    состоянием на диске для всех файлов из `DraftOverlay` (если не выбран явный force-rebase после
    просмотра конфликта); файлы записываются на диск атомарно; если каталог находится в
    Git-репозитории и автор выбрал `Commit`, вызывается `git add <files>` и
    `git commit --author="Author <author@studio>" -m "<message>"`; вызывается нотификатор
    перезагрузки dev-spec, чтобы зрители на `/` получили обновлённый каталог.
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
      Публикация идёт под серверным `SemaphoreSlim`; файлы записываются на диск атомарно.
    enforcement: manual
  - id: studio.git-commit-with-author
    rule: >-
      Если каталог находится в Git-репозитории и автор выбрал `Commit`, выполняется `git add <files>`
      и `git commit --author="Author <author@studio>" -m "<message>"`.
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

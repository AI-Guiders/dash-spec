---
type: ADR
schema_version: 2
title: "Module kinds are declared by plugins; no kind is special-cased by name"
description: >-
  Вид модуля (`module <kind> <id>`) объявляется одним дескриптором: ключевое слово, слово импорта,
  роль в сборке, проектор и словарь для подсказок. Результат проекции доходит до потребителей.
  Код компилятора не знает имён видов: `commands` идёт тем же путём, что и любой вид плагина.
status: proposed
language: ru-RU
tags: [dashspec, adr, language, plugins, compiler]

dod:
  domain: dash
  object: language
  decision: module-kinds-by-plugins

boundaries:
  why: >-
    Точка расширения `AddUnitKind` объявлена, но не работает как расширение: проектор получает
    только id модуля, результат проекции отбрасывается (`Custom _ -> projectViaDescriptor () |> ignore`),
    вид нельзя импортировать (`ImportKind` — закрытый список), а подсказки редактора не знают его слов.
    Единственный «внешний» вид `commands` обходит точку расширения и вшит по имени в десяти файлах
    ядра: `UnitImport` (дескриптор и отдельная ветка), `GrammarGraphContainerRules` (словарь),
    `ImportKind` (`Commands`), `ModuleImportState` (`RegisterCommandAliases`), `DocumentProjector`,
    `ReportBodyParser`, `ReferenceScanSkip` (блок `commands` внутри отчёта), `DashSpecBlockKeyword`,
    `DashSpecKeywords`, `CommandAliasesParser`. Каждый такой вид сегодня требует правки ядра.
  when: >-
    Применяется ко всем видам модулей, которых нет в закрытом списке ядра (`project`, `registry`,
    `defaults`, `texts`, `runtime`, `dashboard`, `section`, `diagram`, `layout`, `types`, `flow`,
    `presentation`, `tooltip`, `palette`, `catalog`, `host`, `transform`, `template`, `documentation`,
    `hotkeys`), и к `commands`. Виды ядра остаются как есть.
  where:
    include:
      - src/DashSpec.Abstractions/Plugins/**
      - src/DashSpec.Composition/Plugins/**
      - src/DashSpec.Modeling.Core/ImportKind.fs
      - src/DashSpec.Modeling.Parse/Document/UnitImport.fs
      - src/DashSpec.Modeling.Parse/Document/UnitProjector.fs
      - src/DashSpec.Modeling.Parse/Import/**
      - src/DashSpec.Modeling.Parse/Syntax/GrammarGraphContainerRules.fs
      - src/DashSpec.Modeling.Parse/Toolbar/CommandAliasesParser.fs
    exclude:
      - connectors/**

decision:
  what: >-
    `UnitKindContributorDescriptor` описывает вид целиком: `KindKeyword`, `ImportKeyword` (слово
    `import <ImportKeyword> from …`), `Role` (declaration | consumer | root), `Project(envelope) -> object`
    и `Vocabulary` (слова и описания для подсказок редактора). Ядро регистрирует дескриптор в тех же
    реестрах, что и свои виды: `UnitProjector`, реестр слов импорта, граф грамматики. Результат
    проекции кладётся в `ModuleImportState` под ключом вида и id и читается потребителем по виду и типу
    (`TryGetUnits<T>(kind)`); никакой вид не имеет собственного метода `Register<Kind>`.
    `ImportKind` становится открытым: у вида плагина слово импорта идёт из дескриптора.
    `commands` объявляется дескриптором встроенного плагина; ветка по имени в `UnitImport`,
    ветка `Custom "commands"` в словаре грамматики и `ImportKind.Commands` удаляются.
    Неизвестный вид по-прежнему даёт ошибку «module kind not recognized».
  trade_off: >-
    Потребитель результата получает `obj` и приводит тип сам, как уже делают потребители ядра через
    `projectViaDescriptor () :?> T`. Блок `commands` внутри отчёта (не модуль) переводится на тот же
    результат отдельным шагом этой же работы: до перехода блок читает те же таблицы из хранилища
    результатов, а не из `CommandAliases`.

alternatives:
  - id: keep-commands-special-case
    option: Оставить `commands` по имени, расширять только новые виды.
    why: >-
      Остаётся второй путь с особой обработкой; каждое отличие между `commands` и видом плагина
      прячет дефект механизма вместо того, чтобы показать его тестом.
  - id: add-kinds-to-core-enum
    option: Добавлять каждый новый вид в `DashSpecModuleKind` и `ImportKind` ядра.
    why: >-
      Вертикальный плагин не может принести свой вид без правки ядра, что и запрещает
      принцип микроядра (DASHSPEC-ADR-0131).

invariants:
  - id: module-kinds.no-name-special-casing
    rule: >-
      Синтетический вид с произвольным ключевым словом, объявленный в тесте, проходит все этапы
      так же, как `commands`: разбор модуля, `import`, доставка результата, словарь подсказок.
      Ни один этап не сравнивает ключевое слово вида плагина со строковой константой.
    enforcement: test
  - id: module-kinds.result-delivered
    rule: >-
      Результат `Project` вида плагина доступен потребителю по виду и id; он не отбрасывается.
    enforcement: test
  - id: module-kinds.importable
    rule: >-
      Модуль вида плагина подключается через `import <ImportKeyword> from <namespace>`; дубль импорта
      даёт ту же ошибку, что и для видов ядра.
    enforcement: test
  - id: module-kinds.vocabulary-in-grammar-graph
    rule: >-
      Слова из `Vocabulary` дескриптора попадают в подсказки редактора внутри модуля этого вида.
    enforcement: test
  - id: module-kinds.unknown-kind-fails
    rule: >-
      Модуль с неизвестным ключевым словом вида даёт ошибку «module kind not recognized», а не
      молча пропускается.
    enforcement: test
  - id: module-kinds.commands-through-descriptor
    rule: >-
      Существующие тесты `commands` проходят без изменений после перевода вида на дескриптор.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: DASHSPEC-ADR-0131
    kind: extends
  - target: DASHSPEC-ADR-0134
    kind: extends

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
        member: UnitKindContributorDescriptor
      role: subject
      invariants: [module-kinds.result-delivered, module-kinds.importable, module-kinds.vocabulary-in-grammar-graph]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/DashSpecParseOptionsProvider.cs
        member: DashSpecParseOptionsProvider.CreateOptions
      role: enforces
      invariants: [module-kinds.no-name-special-casing]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/UnitImport.fs
        member: registerEnvelopeWithQualifier
      role: enforces
      invariants: [module-kinds.no-name-special-casing, module-kinds.result-delivered, module-kinds.unknown-kind-fails]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/GrammarGraphContainerRules.fs
        member: moduleStarters
      role: enforces
      invariants: [module-kinds.vocabulary-in-grammar-graph]
---

## Путь вида модуля

```text
plugin.RegisterContributors
        │  AddUnitKind(KindKeyword, ImportKeyword, Role, Project, Vocabulary)
        ▼
реестр вида ──► UnitProjector        (разбор `module <kind> <id>`)
            ├─► реестр слов импорта  (`import <ImportKeyword> from …`)
            └─► граф грамматики      (подсказки: Vocabulary)
        ▼
Project(envelope) ──► ModuleImportState[kind, id] ──► потребитель: TryGetUnits<T>(kind)

виды ядра и `commands` идут по тому же пути; сравнения с именем вида нет
```

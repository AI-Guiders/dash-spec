---
type: ADR
schema_version: 2
title: "`.dashlayout` и `include layout`"
description: >-
  Layout board выносится в файл-модуль `.dashlayout` с обязательным scope и подключается в
  shell-модуль `@tab` строкой `include layout` — так diff сетки отделяется от карточек; inline-форма
  остаётся допустимой, но не совмещается с include в одном модуле.
status: accepted
implementation: >-
  Реализовано в другом синтаксисе. На момент переезда: файл-модуль layout начинается с
  `module layout <id>` и `namespace <Ns>`, а не с `@layout <id>`; ключи scope —
  `toolbar | section | page | card | host` (`scope tab` стал `scope section`); модуль подключается
  импортом `import layouts from <Namespace>`, форма `include layout "…"` в коде не найдена; модули
  разбирает LayoutProjector (AST-first SSOT для `module layout <id>`), клетки board —
  LayoutBoardCellParser, соответствие scope месту импорта проверяет
  LayoutModuleScopeValidator.ensureMatchesImportSite. Правило «не совмещать» живёт как ошибка
  разбора в ReportBodyParser.fs («declares layout twice: include layout and tab { layout }»).
  Имен из решения в коде нет: LayoutModuleParser, LayoutParser.ParseBoardRows, SpecIncludeResolver,
  TabModuleParser. Демо-файл docs/dashspec/layouts/stakeholder-grid.dashlayout не найден; в
  samples/demo и samples/ai-landscape board лежит в .ds (samples/demo/layouts/host-topbar.ds);
  watcher (DevSpecFileWatcherService.cs) по-прежнему перечисляет `.dashlayout`. Follow-up из
  исходника — `include layout "…" tab <id>` на dashboard shell.
language: ru-RU
tags: [dashspec, adr, layout]

dod:
  domain: presentation
  object: layout
  decision: dashlayout-include

boundaries:
  why: >-
    Tab layout board (`[ Q W ]` строки) в inline `tab { layout { … } }` работает, но layout смешан с
    label/filters в tab-блоке; diff сетки не отделён от карточек; в `@tab` module преамбула уже
    несёт `@runtime`, `@palette` — board логичнее рядом.
  when: >-
    Применяется к tab layout board, которую выносят из tab-блока в отдельный файл. В v1 board через
    include — только в `@tab` module (один tab = один файл). Не входит в решение: stdlib
    `<layout/…>`, доли/weights в `.dashlayout`, `layout grid` в layout-файле.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Layout/**
      - src/DashSpec.Modeling.Core/ImportKind.fs
      - src/DashSpec.Host/Services/Dev/DevSpecFileWatcherService.cs
    exclude: []

decision:
  what: >-
    Файл `.dashlayout` — GDL-модуль, как `@diagram` / `@palette`: `@layout <id>` — идентификатор
    модуля; `scope toolbar | tab | card` — обязательный scope модуля; тело — строки `[ ref … ]` по
    той же грамматике, что inline board. `layout grid { columns gap }` в файл не входит — остаётся
    на dashboard / shell `@tab`. В shell `@tab` module после `@tab <id>`, до `filter` / `card`,
    пишется `include layout "layouts/<name>.dashlayout"`; путь — относительно каталога корневого
    `.dashspec` (как `include diagram`), расширение `.dashlayout` опционально. Inline alias
    `tab { layout { [ … ] } }` остаётся допустимым; совмещать его с `include layout` в одном модуле
    нельзя. В корневом `@dashboard` с несколькими вкладками layout board располагается внутри
    модуля вкладки: `tab … dashspec "module.dashspec"`.
  trade_off: ""

alternatives: []

invariants:
  - id: layout-module.file-holds-id-scope-board
    rule: >-
      Файл `.dashlayout` содержит `@layout <id>`, обязательный `scope` и строки board `[ ref … ]`
      по грамматике inline board; `layout grid { … }` в файл не входит.
    enforcement: manual
  - id: layout-module.path-relative-to-root
    rule: >-
      Путь в `include layout` — относительно каталога корневого `.dashspec`; расширение
      `.dashlayout` опционально.
    enforcement: manual
  - id: layout-module.include-and-inline-exclusive
    rule: >-
      Inline `tab { layout { … } }` допустим, но не совмещается с `include layout` в одном модуле.
    enforcement: manual
  - id: layout-module.via-tab-module-in-v1
    rule: >-
      В v1 board через include подключается только в `@tab` module; multi-tab `@dashboard` использует
      tab-модули с layout внутри.
    enforcement: manual
  - id: layout-module.watcher-reloads
    rule: >-
      Dev watcher перезагружает отчёт при изменении `.dashlayout` в каталоге spec.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/document/file-includes-and-stdlib
    kind: complements
  - target: presentation/layout/card-ref-and-layout-board
    kind: extends
  - target: presentation/layout/module-scope
    kind: extends

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutProjector.fs
        member: LayoutProjector
      role: enforces
      invariants: [layout-module.file-holds-id-scope-board]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutBoardCellParser.fs
        member: LayoutBoardCellParser
      role: enforces
      invariants: [layout-module.file-holds-id-scope-board]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutModuleScopeValidator.fs
        member: LayoutModuleScopeValidator.ensureMatchesImportSite
      role: enforces
      invariants: [layout-module.file-holds-id-scope-board]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportBodyParser.fs
        member: ReportBodyParser
      role: enforces
      invariants: [layout-module.include-and-inline-exclusive]
    - anchor:
        family: code
        file: src/DashSpec.Host/Services/Dev/DevSpecFileWatcherService.cs
        member: DevSpecFileWatcherService
      role: enforces
      invariants: [layout-module.watcher-reloads]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Core/ImportKind.fs
        member: ImportKind.Layouts
      role: subject
      invariants: [layout-module.include-and-inline-exclusive]
---

## Файл `.dashlayout`

```text
@layout stakeholder_grid
scope tab

[ Q W ]
[ E ]
[ R ]
[ T ]
```

| Элемент | Смысл |
|---------|--------|
| `@layout <id>` | идентификатор модуля (как `@diagram`, `@palette`) |
| `scope toolbar \| tab \| card` | обязательный scope модуля (`presentation/layout/module-scope`) |
| тело | строки `[ ref … ]` — та же грамматика, что inline board (`presentation/layout/card-ref-and-layout-board`) |

**Не в файле:** `layout grid { columns gap }` — остаётся на dashboard / shell `@tab`.

## `include layout` в shell `@tab` module

После `@tab <id>`, до `filter` / `card`:

```text
@tab stakeholder
include layout "layouts/stakeholder-grid.dashlayout"
```

---
type: ADR
schema_version: 2
title: "`.dashlayout` и `include layout`"
description: >-
  Layout board выносится в модуль раскладки с обязательным scope и подключается импортом по
  пространству имён — так diff сетки отделяется от карточек; inline-форма остаётся допустимой, но не
  совмещается с импортированной доской в одном модуле (в решении — файл `.dashlayout` и строка
  `include layout`; сейчас — `module layout <id>` в `.ds` и `import layouts from <Namespace>`).
status: accepted
implementation: >-
  Доска раскладки — юнит `module layout <id>` в файле `.ds`: заголовок модуля, `namespace <Ns>`,
  обязательная строка `scope <kind>` (разбор — `LayoutProjector.parseEnvelope`,
  `parseLayoutFile`; файл `src/DashSpec.Modeling.Parse/Layout/LayoutProjector.fs`), клетки строк
  разбирает `LayoutBoardCellParser`. Модуль подключается импортом `import layouts from <Namespace>`
  (сгруппированная форма `from <Namespace> import { layouts }` — `samples/demo/demo.ds`); путь в
  спеке не пишется, юнит отыскивается по пространству имён в каталоге spec. Место подключения
  задаёт kind модуля-импортёра, его проверяет `LayoutModuleScopeValidator.ensureMatchesImportSite`
  (вызовы — `DocumentTypes.fs`, `ModuleImportState.fs`, `UnitProjector.fs`): модуль dashboard —
  board тулбара (`scope toolbar`), модуль section — board вкладки (`scope section`), модуль host —
  board оболочки (`scope host`), `scope card` — пресет раскладки карточки
  (presentation/card-interior/layout-board). Совмещение импортированной и inline-доски — ошибка
  разбора (`ReportBodyParser.applySectionModuleBlock`, `ModuleImportState.AssignLayoutBoard`), тест
  `Parse_imported_layout_conflicts_with_inline_section_layout`
  (tests/DashSpec.Core.Tests/LayoutBoardTests.cs). Модуль может нести один блок `grid` с рисунком
  сетки (`LayoutBoardDefinition.GridColumns`) — presentation/layout/assembled-slot-plane.
  Образцы: `samples/demo/layouts/host-topbar.ds`, `samples/ai-landscape/layouts/host-topbar.ds`,
  `src/DashSpec.Execution.Core/stdlib/layouts/default_shell.ds`. Формы `include layout` в коде нет
  (слово осталось только в тексте ошибки разбора); расширение `.dashlayout` watcher ещё
  перечисляет (`DevSpecFileWatcherService.cs`), в `samples` файлов с ним нет. Имен из решения в
  коде нет: LayoutModuleParser, SpecIncludeResolver, SectionModuleParser.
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
    `<layout/…>`; доли/weights заданы позже (presentation/layout/board-weights-and-filter-place),
    одиночный блок `grid` в модуле — presentation/layout/assembled-slot-plane.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Layout/**
      - src/DashSpec.Modeling.Parse/Document/UnitImport.fs
      - src/DashSpec.Modeling.Parse/Document/ReportBodyParser.fs
      - src/DashSpec.Modeling.Parse/Import/ModuleImportState.fs
      - src/DashSpec.Modeling.Core/ImportKind.fs
      - src/DashSpec.Host/Services/Dev/DevSpecFileWatcherService.cs
      - tests/DashSpec.Core.Tests/LayoutBoardTests.cs
    exclude: []

decision:
  what: >-
    Модуль раскладки — юнит `module layout <id>` в `.ds` (в решении — файл `.dashlayout` с корнем
    `@layout <id>`): заголовок модуля, `namespace <Ns>`, обязательная строка `scope <kind>`
    (`toolbar | section | page | card | host` — presentation/layout/module-scope), тело — строки
    `[ ref … ]` по той же грамматике, что inline board, и не более одного блока `grid` с рисунком
    сетки перед бордой (добавлено presentation/layout/assembled-slot-plane). Модуль подключается
    импортом `import layouts from <Ns>`: путь в спеке не пишется, юнит отыскивается по
    пространству имён. Место подключения задаёт kind модуля-импортёра: модуль dashboard получает
    board тулбара (`scope toolbar`), модуль section — board вкладки (`scope section`), модуль host —
    board оболочки (`scope host`), модуль `scope card` — пресет раскладки карточки
    (presentation/card-interior/layout-board). `layout grid` отчёта остаётся в модуле отчёта.
    Inline-доска (например, `layout board … end layout board`) остаётся допустимой; совмещать её с
    импортированной доской в одном модуле нельзя.
  trade_off: ""

alternatives: []

invariants:
  - id: layout-module.file-holds-id-scope-board
    rule: >-
      Модуль раскладки содержит заголовок `module layout <id>`, `namespace <Ns>`, обязательный
      `scope` и строки board `[ ref … ]` по грамматике inline board; блока `grid` — не более одного
      (рисунок сетки пустышками `[]`, presentation/layout/assembled-slot-plane).
    enforcement: manual
  - id: layout-module.imported-by-namespace
    rule: >-
      Модуль подключается импортом `import layouts from <Namespace>`; путь к файлу в спеке не пишется.
    enforcement: test
  - id: layout-module.include-and-inline-exclusive
    rule: >-
      Inline board допустима, но не совмещается с импортированной доской раскладки в одном модуле.
    enforcement: test
  - id: layout-module.import-site-by-module-kind
    rule: >-
      Место подключения доски задаёт kind модуля-импортёра: dashboard — board тулбара
      (`scope toolbar`), section — board вкладки (`scope section`), host — board оболочки
      (`scope host`).
    enforcement: test
  - id: layout-module.watcher-reloads
    rule: >-
      Dev watcher перезагружает отчёт при изменении файла модуля раскладки `.ds` в каталоге spec
      (расширение `.dashlayout` тоже перечислено в фильтре watcher'а).
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/document/file-includes-and-stdlib
    kind: complements
  - target: language/document/import-namespaces
    kind: complements
  - target: presentation/layout/card-ref-and-layout-board
    kind: extends
  - target: presentation/layout/module-scope
    kind: extends
  - target: presentation/layout/assembled-slot-plane
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutProjector.fs
        member: LayoutProjector.parseEnvelope
      role: enforces
      invariants: [layout-module.file-holds-id-scope-board]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutBoardCellParser.fs
        member: LayoutBoardCellParser
      role: subject
      invariants: [layout-module.file-holds-id-scope-board]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/UnitImport.fs
        member: assignLayoutBoard
      role: enforces
      invariants: [layout-module.import-site-by-module-kind]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutModuleScopeValidator.fs
        member: LayoutModuleScopeValidator.ensureMatchesImportSite
      role: enforces
      invariants: [layout-module.import-site-by-module-kind]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportBodyParser.fs
        member: applySectionModuleBlock
      role: enforces
      invariants: [layout-module.include-and-inline-exclusive]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Import/ModuleImportState.fs
        member: AssignLayoutBoard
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
      invariants: [layout-module.imported-by-namespace]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/LayoutBoardTests.cs
        member: Parse_imported_layout_at_section_module_shell
      role: enforces
      invariants:
        - layout-module.imported-by-namespace
        - layout-module.import-site-by-module-kind
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/LayoutBoardTests.cs
        member: Parse_imported_layout_conflicts_with_inline_section_layout
      role: enforces
      invariants: [layout-module.include-and-inline-exclusive]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/LayoutBoardTests.cs
        member: Parse_imported_toolbar_layout
      role: enforces
      invariants: [layout-module.import-site-by-module-kind]
---

**Устарело:** файл `.dashlayout` и строка `include layout` заменены юнитом `module layout <id>` и импортом `import layouts from <Namespace>` (`language/document/import-namespaces`, `language/syntax/single-unit-file-type`). Действует: доска раскладки отдельным модулем с обязательным `scope`.

## Файл `.dashlayout`

Примеры ниже — в синтаксисе на момент решения; действующая форма — см.
`host/host-shell/dashhost-module` (модуль `scope host`) и
`presentation/layout/assembled-slot-plane` (блок `grid`).

Сейчас (проверено тестом `Parse_section_layout_module_with_card_group`,
tests/DashSpec.Modeling.Parse.Tests/LayoutModuleParserTests.fs; образец —
`samples/demo/layouts/host-topbar.ds`):

```text
module layout demo_host_topbar
namespace Demo.Layouts
scope host

[ brand [] catalog nav external_links help settings ]
```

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
| `@layout <id>` | идентификатор модуля (как `@diagram`, `@palette`); сейчас — заголовок `module layout <id>` и `namespace <Ns>` |
| `scope toolbar \| tab \| card` | обязательный scope модуля (`presentation/layout/module-scope`); сейчас — `toolbar \| section \| page \| card \| host` |
| тело | строки `[ ref … ]` — та же грамматика, что inline board (`presentation/layout/card-ref-and-layout-board`) |

**Не в файле:** `layout grid { columns gap }` — остаётся на dashboard / shell `@tab`. Сейчас: модуль
может нести один блок `grid` с рисунком из пустышек `[]`, а `columns = N` и `gap = N` — ошибка
разбора — `presentation/layout/assembled-slot-plane`.

## `include layout` в shell `@tab` module

После `@tab <id>`, до `filter` / `card`:

```text
@tab stakeholder
include layout "layouts/stakeholder-grid.dashlayout"
```

Сейчас (проверено тестом `Parse_imported_layout_at_section_module_shell`,
tests/DashSpec.Core.Tests/LayoutBoardTests.cs): доска подключается импортом по пространству имён в
заголовке модуля section, путь к файлу не пишется:

```text
module section demo
  import layouts from Layouts.Grid
```

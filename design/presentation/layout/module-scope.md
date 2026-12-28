---
type: ADR
schema_version: 2
title: "mandatory `scope` in `.dashlayout`"
description: >-
  Модуль раскладки обязан объявлять `scope` (`toolbar` / `section` / `page` / `card` / `host`; в
  решении — `toolbar` / `tab` / зарезервированный `card`) сразу после заголовка; без него — parse
  error, а несоответствие `scope` месту импорта — ошибка.
status: accepted
implementation: >-
  Обязательный `scope` читается при разборе модуля раскладки (`LayoutProjector.parseEnvelope`;
  без `scope` — ошибка «Layout module requires scope …»), словарь значений — `LayoutScope`
  (`Toolbar | Tab | Page | Card | Host`; ключи `toolbar | section | page | card | host` разбирает
  `ClauseAndFlowLineParsers.tryParseScopeSyntax`). Несоответствие месту импорта проверяет
  `LayoutModuleScopeValidator.ensureMatchesImportSite`: модуль dashboard ждёт `scope toolbar`,
  модуль section — `scope section`, модуль host — `scope host`. Тесты:
  `Parse_layout_module_requires_scope`, `Parse_section_layout_module_rejects_invalid_scope`
  (tests/DashSpec.Modeling.Parse.Tests/LayoutModuleParserTests.fs; класс в файле —
  `LayoutProjectorTests`), `Parse_layout_module_accepts_scope_page`
  (tests/DashSpec.Core.Tests/ReportPagesAndCatalogTests.cs), несовпадение scope —
  `Parse_imported_section_layout_rejects_toolbar_scope`, `Parse_imported_toolbar_rejects_section_scope`
  (tests/DashSpec.Core.Tests/LayoutBoardTests.cs). Не внедрено: у `scope page` точки подключения
  нет — парсер значение принимает, но импортированная доска назначается только модулям dashboard и
  section (`UnitImport.assignLayoutBoard`; справка редактора `AuthoringCatalog`, тема
  `pages-layout`). Имен из решения в коде нет: LayoutModuleParser, ParseMandatoryScope.
language: ru-RU
tags: [dashspec, adr, layout]

dod:
  domain: presentation
  object: layout
  decision: module-scope

boundaries:
  why: >-
    Bracket board в модуле раскладки хранит нетипизированные токены (`[ Q E ]`). Смысл токена —
    `ref Q` на фильтр или карточку в родительской спеке. Один и тот же файл раскладки формально
    можно подключить и как toolbar, и как tab grid; автор должен «помнить», что где значит, —
    особенно при `!include` из отдельного файла. Место подключения уже задаёт resolver
    (`include toolbar` → filter refs; tab `!include layout` → card refs), но не фиксирует
    намерение файла и не ловит осознанный mismatch.
  when: >-
    Применяется к файлам раскладки, подключаемым по include. Не покрывается:
    `declarations { var … }` / второй словарь binding; multi-scope в одном файле (`tab { }` /
    `filter { }` blocks); полиморфное переиспользование одного файла раскладки на toolbar и tab;
    `scope` в inline board.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Layout/**
      - src/DashSpec.Modeling.Parse/Document/UnitProjector.fs
      - src/DashSpec.Modeling.Parse/Document/DocumentTypes.fs
      - src/DashSpec.Modeling.Parse/Document/UnitImport.fs
      - src/DashSpec.Modeling.Parse/Import/ModuleImportState.fs
      - src/DashSpec.Modeling.Parse/Syntax/ClauseAndFlowLineParsers.fs
      - tests/DashSpec.Modeling.Parse.Tests/LayoutModuleParserTests.fs
      - tests/DashSpec.Core.Tests/LayoutBoardTests.cs
      - tests/DashSpec.Core.Tests/ReportPagesAndCatalogTests.cs
    exclude: []

decision:
  what: >-
    После заголовка модуля раскладки (`module layout <id>`; в решении — `@layout <id>`) — строка
    `scope <kind>` обязательна; без неё — parse error. Значения: `toolbar` (токены — filter layout
    refs; место подключения — импорт `import layouts from <Namespace>` в модуле dashboard, board
    тулбара), `section` (card layout refs; импорт в модуле section — board вкладки; в решении —
    `tab`), `card` (пресет раскладки карточки `layout = <id>`,
    presentation/card-interior/layout-board), `page` (парсер принимает; точки подключения нет),
    `host` (board оболочки, импорт в модуле host — host/host-shell/dashhost-module). При импорте
    парсер проверяет совпадение `scope` модуля и места подключения: `scope toolbar` в модуле section
    и `scope section` в модуле dashboard — ошибки. Inline board (`layout board … end layout board`,
    card interior) без `scope` — тип из синтаксиса блока, как раньше. `scope` не заменяет
    осмысленные `ref` (`PEAK_APP` vs `Q`): рекомендация для новых спек — говорящие имена; validator
    scope не проверяет spelling.
  trade_off: >-
    Изменение ломающее: все файлы раскладки без `scope` перестают парситься. `scope` типизирует
    файл, но не заменяет осмысленные имена ссылок.

alternatives: []

invariants:
  - id: module-scope.scope-required
    rule: >-
      После заголовка модуля раскладки строка `scope <kind>` (`toolbar | section | page | card | host`)
      обязательна; без неё — parse error.
    enforcement: test
  - id: module-scope.scope-matches-include-site
    rule: >-
      При импорте парсер проверяет совпадение `scope` модуля и места подключения: `scope toolbar` +
      импорт в модуле section — error; `scope section` + импорт в модуле dashboard — error.
    enforcement: test
  - id: module-scope.inline-board-without-scope
    rule: >-
      Inline board (`layout board … end layout board`, card interior) не несёт `scope` — тип берётся
      из синтаксиса блока.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/layout/dashlayout-include
    kind: complements
  - target: presentation/layout/toolbar-ref-and-layout-board
    kind: complements
  - target: presentation/card-interior/layout-board
    kind: complements
  - target: host/host-shell/dashhost-module
    kind: complements
  - target: language/document/import-namespaces
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutProjector.fs
        member: parseEnvelope
      role: enforces
      invariants: [module-scope.scope-required]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutTypes.fs
        member: LayoutScope
      role: subject
      invariants: [module-scope.scope-required]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutModuleScopeValidator.fs
        member: ensureMatchesImportSite
      role: enforces
      invariants: [module-scope.scope-matches-include-site]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/UnitImport.fs
        member: assignLayoutBoard
      role: enforces
      invariants: [module-scope.scope-matches-include-site]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/UnitProjector.fs
        member: importShellLayout
      role: enforces
      invariants: [module-scope.scope-matches-include-site]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Import/ModuleImportState.fs
      role: subject
      invariants: [module-scope.scope-matches-include-site]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/LayoutModuleParserTests.fs
        member: Parse_layout_module_requires_scope
      role: enforces
      invariants: [module-scope.scope-required]
    - anchor:
        family: code
        file: tests/DashSpec.Modeling.Parse.Tests/LayoutModuleParserTests.fs
        member: Parse_section_layout_module_rejects_invalid_scope
      role: enforces
      invariants: [module-scope.scope-required]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/LayoutBoardTests.cs
        member: Parse_imported_section_layout_rejects_toolbar_scope
      role: enforces
      invariants: [module-scope.scope-matches-include-site]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/LayoutBoardTests.cs
        member: Parse_imported_toolbar_rejects_section_scope
      role: enforces
      invariants: [module-scope.scope-matches-include-site]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ReportPagesAndCatalogTests.cs
        member: Parse_layout_module_accepts_scope_page
      role: enforces
      invariants: [module-scope.scope-required]
---

**Устарело:** расширение `.dashlayout`, `@tab` и подключение через `include toolbar` / `!include layout` заменены модулем `module layout` с `scope`, видом модуля `section` и `import layouts from <Namespace>`. Действует: обязательный `scope` и проверка его по месту импорта.

## Форма модуля раскладки

После заголовка модуля — строка `scope <kind>` **обязательна**. Без неё — parse error.

Примеры ниже — в синтаксисе на момент решения; действующая форма — см.
`presentation/layout/dashlayout-include`.

```text
@layout stakeholder_grid
scope tab

[ PEAK_APP  UTIL ]
[ HEAT_DAYS ]
```

```text
@layout soak_toolbar
scope toolbar

[ REPORT_DATE  USER  APPS ]
```

Сейчас (проверено тестами `Parse_toolbar_layout_module_with_board_rows`,
`Parse_section_layout_module_with_card_group`, tests/DashSpec.Modeling.Parse.Tests/LayoutModuleParserTests.fs):

```text
module layout soak_toolbar
namespace Demo.Layouts

scope toolbar

[ REPORT_DATE  USER  APPS ]
```

| `scope` | Токены в `[ … ]` | Include site |
|---------|------------------|--------------|
| `toolbar` | filter layout refs | импорт в модуле dashboard — board тулбара (в решении — `@dashboard` `!include`, `include toolbar`) |
| `section` (в решении — `tab`) | card layout refs | импорт в модуле section — board вкладки (в решении — `@tab` module `!include`, `include layout`) |
| `card` | card-interior refs (diagram slots) | пресет раскладки карточки `layout = <id>` (`presentation/card-interior/layout-board`) |
| `page` | card layout refs | парсер принимает, точки подключения нет |
| `host` | id слотов оболочки | импорт в host-модуле — board оболочки (`host/host-shell/dashhost-module`) |

## Статическая проверка

При импорте парсер проверяет **совпадение** `scope` модуля и места подключения:

- `scope toolbar` + импорт в модуле section → **error**
- `scope section` + импорт в модуле dashboard → **error**

Тесты — `Parse_imported_section_layout_rejects_toolbar_scope`,
`Parse_imported_toolbar_rejects_section_scope` (tests/DashSpec.Core.Tests/LayoutBoardTests.cs).

Inline board (`layout board … end layout board`, card interior) **без** `scope` — тип из синтаксиса
блока (как раньше).

## Именование refs

`scope` не заменяет осмысленные `ref` (`PEAK_APP` vs `Q`). Рекомендация для новых specs —
говорящие имена; validator scope не проверяет spelling.

Это поправка к решению `presentation/layout/dashlayout-include`: формат файла раскладки теперь
включает `scope`.

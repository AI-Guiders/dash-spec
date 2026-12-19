---
type: ADR
schema_version: 2
title: "mandatory `scope` in `.dashlayout`"
description: >-
  Модуль раскладки обязан объявлять `scope` (`toolbar` / `tab` / зарезервированный `card`) сразу
  после заголовка; без него — parse error, а несоответствие `scope` месту подключения — ошибка.
status: accepted
implementation: >-
  Обязательный `scope` читается при разборе модуля раскладки (`LayoutProjector.parseEnvelope`),
  словарь значений — `LayoutScope`, несоответствие месту подключения проверяет
  `LayoutModuleScopeValidator.ensureMatchesImportSite` (вызовы из `UnitProjector`,
  `DocumentTypes`, `ModuleImportState`). Модулей `LayoutModuleParser` и функции
  `ParseMandatoryScope` с такими именами в коде нет. Со времени решения набор значений вырос:
  `LayoutScope` включает также `Page` и `Host` (принят тестом
  `Parse_layout_module_accepts_scope_page`; `scope host` используется в сэмпле
  `samples/demo/layouts/host-topbar.ds`), в решении перечислены `toolbar`, `tab` и
  зарезервированный `card`. Тесты: `tests/DashSpec.Modeling.Parse.Tests/LayoutModuleParserTests.fs`
  (`Parse_layout_module_requires_scope`, `Parse_tab_layout_module_rejects_invalid_scope`);
  теста на несовпадение `scope` с местом подключения найдено не было.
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
      - src/DashSpec.Modeling.Parse/Import/ModuleImportState.fs
      - tests/DashSpec.Modeling.Parse.Tests/LayoutModuleParserTests.fs
      - tests/DashSpec.Core.Tests/ReportPagesAndCatalogTests.cs
    exclude: []

decision:
  what: >-
    После `@layout <id>` — строка `scope <kind>` обязательна; без неё — parse error. Значения:
    `toolbar` (токены — filter layout refs; место подключения — `@dashboard` `!include`,
    `include toolbar`), `tab` (card layout refs; `@tab` module `!include`, `include layout`),
    `card` (card-interior refs, diagram slots; зарезервирован, в v1 — inline `layout { }`). При
    include парсер проверяет совпадение `scope` файла и места подключения: `scope toolbar` в
    tab-модуле и `scope tab` на dashboard toolbar — ошибки. Inline board (`toolbar { [ … ] }`,
    `layout { [ … ] }`, card interior) без `scope` — тип из синтаксиса блока, как раньше.
    `scope` не заменяет осмысленные `ref` (`PEAK_APP` vs `Q`): рекомендация для новых спек —
    говорящие имена; validator scope не проверяет spelling.
  trade_off: >-
    Изменение ломающее: все файлы раскладки без `scope` перестают парситься. `scope` типизирует
    файл, но не заменяет осмысленные имена ссылок.

alternatives: []

invariants:
  - id: module-scope.scope-required
    rule: >-
      После `@layout <id>` строка `scope <kind>` обязательна; без неё — parse error.
    enforcement: test
  - id: module-scope.scope-matches-include-site
    rule: >-
      При include парсер проверяет совпадение `scope` файла и места подключения: `scope toolbar` +
      include в tab module — error; `scope tab` + include на dashboard toolbar — error.
    enforcement: manual
  - id: module-scope.inline-board-without-scope
    rule: >-
      Inline board (`toolbar { [ … ] }`, `layout { [ … ] }`, card interior) не несёт `scope` — тип
      берётся из синтаксиса блока.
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
      role: enforces
      invariants: [module-scope.scope-required]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Layout/LayoutModuleScopeValidator.fs
        member: ensureMatchesImportSite
      role: enforces
      invariants: [module-scope.scope-matches-include-site]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/UnitProjector.fs
      role: subject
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
---

## Форма модуля раскладки

После `@layout <id>` — строка `scope <kind>` **обязательна**. Без неё — parse error.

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

| `scope` | Токены в `[ … ]` | Include site |
|---------|------------------|--------------|
| `toolbar` | filter layout refs | `@dashboard` `!include`, `include toolbar` |
| `tab` | card layout refs | `@tab` module `!include`, `include layout` |
| `card` | card-interior refs (diagram slots) | reserved; inline `layout { }` в v1 |

## Статическая проверка

При include parser проверяет **совпадение** `scope` файла и include site:

- `scope toolbar` + include в tab module → **error**
- `scope tab` + include на dashboard toolbar → **error**

Inline board (`toolbar { [ … ] }`, `layout { [ … ] }`, card interior) **без** `scope` — тип из
синтаксиса блока (как раньше).

## Именование refs

`scope` не заменяет осмысленные `ref` (`PEAK_APP` vs `Q`). Рекомендация для новых specs —
говорящие имена; validator scope не проверяет spelling.

Это поправка к решению `presentation/layout/dashlayout-include`: формат файла раскладки теперь
включает `scope`.

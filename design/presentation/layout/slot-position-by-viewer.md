---
type: ADR
schema_version: 2
title: "Зритель выбирает, с какой стороны карточки стоит слот с ролью"
description: >-
  Слот карточки может объявить роль (drill, detail); зритель выбирает сторону роли
  (слева, справа, сверху, снизу) в My view, и расположение слотов всех карточек с такой
  ролью меняется без правки отчёта.
status: accepted
implementation: >-
  Внедрено. Роль слота читает `module roles <id>` с таблицей `| slot | role |` (`SlotRoles.fs`;
  словарь ролей — `drill`, `detail`; значение вне словаря — ошибка разбора со списком допустимых); вид модуля
  описан дескриптором `UnitKind` (`SlotRoles.unitKind`). Стандартный модуль —
  `src/DashSpec.Execution.Core/stdlib/roles/slot_roles.ds` (`DashSpec.Std`: `drill → drill`,
  `detail → detail`), подключение — `import roles from <Namespace>`. Свойство зрителя `position`
  (`left | right | top | bottom`) объявляет `ViewerSlotPositionBuiltinPlugin` для каждой роли; слой
  хранится по цели роли (`SlotRoleTargets`), читает его `ViewerPreferences.SideOf`. Перестановку
  делают `SlotPositionPlanner.Reseat` и `SlotPosition.Apply` (слот с ролью пересаживается на
  выбранную сторону основного слота, вес сохраняется), вызывает `DashboardSessionService.ViewerInteriorFor`;
  приёмник `viewer_layer` (`ViewerLayerSink`) отдаёт строки по ролям наравне с видами диаграмм;
  вкладка My view «Положение подробностей» — в текстах плагина Input
  (`plugins/DashSpec.Plugin.Input/stdlib/input/my_view_texts.ds`). Тесты: `SlotPositionTests`,
  роль из модуля — `CardClickBehaviourTests`. Не найдено: тест, что перестановка не трогает данные,
  потоки и привязки; в `samples/` `import roles` не используется.
language: ru-RU
tags: [dashspec, adr, presentation, viewer, layout]

dod:
  domain: presentation
  object: layout
  decision: slot-position-by-viewer

boundaries:
  why: >-
    Место слота внутри карточки задаёт автор блоком layout (`[ heatmap:3 drill:1 ]`).
    Сторона, с которой удобнее смотреть подробности, зависит от экрана зрителя, а не от
    отчёта; настройка по имени слота привязала бы слой зрителя к тому, как автор назвал слот.
  when: >-
    Применяется к карточкам, у которых есть слот с объявленной ролью, при отображении.
    Не применяется к слотам без роли, к фильтрам карточки и к раскладке карточек на доске.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Card/**
      - src/DashSpec.Execution.Runtime/CardInteriorLayoutCompactor.cs
      - src/DashSpec.Execution.Runtime/SlotPlaneBuilder.cs
      - src/DashSpec.Execution.Runtime/SlotPosition.cs
      - src/DashSpec.Execution.Runtime/SlotPositionPlanner.cs
      - src/DashSpec.Execution.Runtime/ViewerPreferences.cs
      - src/DashSpec.Execution.Runtime/ViewerLayerSink.cs
      - src/DashSpec.Abstractions/Viewer/SlotRoleTargets.cs
      - src/DashSpec.Composition/Plugins/Builtins/ViewerSlotPositionBuiltinPlugin.cs
      - src/DashSpec.Execution.Core/stdlib/roles/**
      - src/DashSpec.Surface.Blazor/Services/DashboardSessionService.cs
      - plugins/DashSpec.Plugin.Input/**
    exclude:
      - connectors/**

decision:
  what: >-
    Роль слота объявляет модуль `module roles <id>` с таблицей `| slot | role |`: имя слота в
    карточке получает роль из словаря языка (drill, detail). Таблица читается тем же `Construct`,
    что остальные табличные модули, вид модуля объявлен дескриптором `UnitKind` (ADR
    module-kinds-by-plugins), импорт — `import roles from <namespace>`. Стандартный модуль
    `DashSpec.Std` держит `drill → drill` и `detail → detail`; автор отчёта подключает его одной
    строкой импорта или приносит свой модуль с другими именами слотов. Строка `diagram ref` роли
    не содержит. Свойство `position` (left | right | top | bottom) — настройка зрителя с областью
    «роль слота»: слой хранится по роли, как слой по виду диаграммы. Эффективная доска карточки
    перестраивается так: слот с ролью выносится на указанную сторону основного слота, веса
    сохраняются. Приёмник viewer_layer отдаёт строки по ролям наравне со строками по видам;
    форма My view получает вкладку «Положение подробностей», подписи значений — в module texts.
  trade_off: >-
    Автору нужно подключить модуль ролей, чтобы зритель мог двигать слоты: слот без роли остаётся
    там, где его поставил автор. Цена — второй вид цели настройки (роль рядом с видом) и
    перепланирование интерьера карточки при отображении, если слой зрителя задан.
alternatives:
  - id: role-in-diagram-line
    option: Писать роль в строке слота (diagram ref drill role drill).
    why: >-
      Роль — назначение слота, а не его данные; остальной язык задаёт такие соответствия таблицами модулей.
  - id: position-by-slot-name
    option: Ключом настройки сделать имя слота (drill).
    why: >-
      Имя придумывает автор отчёта; в другом отчёте слот назван иначе, и настройка
      зрителя зависит от чужого словаря.
  - id: position-by-diagram-kind
    option: Привязать позицию к виду диаграммы внутри слота.
    why: >-
      Вид диаграммы не говорит, какую работу слот выполняет: таблица может быть и
      основным слотом, и подробностями.
  - id: layout-by-hstack-vstack
    option: Дать зрителю самому собирать раскладку из vstack и hstack.
    why: >-
      Они раскладывают карточки на доске, а не слоты внутри карточки; зритель должен
      выбирать из нескольких сторон, а не рисовать сетку.

invariants:
  - id: slot-position.role-from-module-table
    rule: >-
      Роль слота берётся только из таблицы модуля
      roles; слово роли вне словаря — ошибка разбора с перечнем слов.
    enforcement: test
  - id: slot-position.role-not-name
    rule: >-
      Слой зрителя ищет слот по роли; слот без роли не переставляется ни при каком
      значении слоя.
    enforcement: test
  - id: slot-position.author-board-is-default
    rule: >-
      Без значения зрителя интерьер карточки совпадает с доской, объявленной автором.
    enforcement: test
  - id: slot-position.presentation-only
    rule: >-
      Перестановка меняет только размещение слотов: данные слотов, потоки и привязки
      не затрагиваются.
    enforcement: manual
  - id: slot-position.every-side-changes-the-board
    rule: >-
      Для каждой из четырёх сторон доска карточки с ролью drill отличается от доски
      для каждой другой стороны.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
implementation_after:
  - presentation/viewer/local-overrides
  - plugins/input/input-module
related:
  - target: presentation/viewer/local-overrides
    kind: extends

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/SlotRoles.fs
        member: SlotRoles.unitKind
      role: enforces
      invariants: [slot-position.role-from-module-table]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/SlotPositionPlanner.cs
        member: SlotPositionPlanner.Reseat
      role: enforces
      invariants:
        - slot-position.role-not-name
        - slot-position.author-board-is-default
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/SlotPosition.cs
        member: SlotPosition.Apply
      role: enforces
      invariants: [slot-position.every-side-changes-the-board]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ViewerPreferences.cs
        member: ViewerPreferences.SideOf
      role: enforces
      invariants: [slot-position.role-not-name]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/Builtins/ViewerSlotPositionBuiltinPlugin.cs
        member: ViewerSlotPositionBuiltinPlugin.RegisterContributors
      role: enforces
      invariants: [slot-position.role-not-name]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardInteriorLayoutCompactor.cs
        member: CardInteriorLayoutCompactor.Compact
      role: subject
      invariants: [slot-position.author-board-is-default, slot-position.every-side-changes-the-board]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SlotPositionTests.cs
        member: Every_side_makes_a_different_board
      role: enforces
      invariants: [slot-position.every-side-changes-the-board]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SlotPositionTests.cs
        member: A_viewer_side_for_a_role_moves_the_slots_that_carry_that_role
      role: enforces
      invariants: [slot-position.role-not-name]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SlotPositionTests.cs
        member: Nothing_to_move_gives_no_new_card
      role: enforces
      invariants:
        - slot-position.author-board-is-default
        - slot-position.role-not-name
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/SlotPositionTests.cs
        member: A_board_without_the_slot_or_the_primary_is_returned_as_it_is
      role: enforces
      invariants: [slot-position.author-board-is-default]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardClickBehaviourTests.cs
        member: A_slot_takes_its_role_from_the_imported_roles_module_and_the_others_have_none
      role: enforces
      invariants: [slot-position.role-from-module-table]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardClickBehaviourTests.cs
        member: A_role_outside_the_vocabulary_is_an_error_naming_the_words
      role: enforces
      invariants: [slot-position.role-from-module-table]
---

## Положение drill-слота

```text
position = right (как у автора:  [ heatmap:3 drill:1 ])      position = bottom
┌────────────────────┬──────┐                                ┌─────────────────────┐
│ heatmap            │drill │                                │ heatmap             │
└────────────────────┴──────┘                                ├─────────────────────┤
                                                             │ drill               │
position = left          position = top                      └─────────────────────┘
┌──────┬─────────────┐   ┌─────────────────────┐
│drill │ heatmap     │   │ drill               │
└──────┴─────────────┘   ├─────────────────────┤
                         │ heatmap             │
                         └─────────────────────┘
```

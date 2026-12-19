---
type: ADR
schema_version: 2
title: "Зритель выбирает, с какой стороны карточки стоит слот с ролью"
description: >-
  Слот карточки может объявить роль (drill, detail); зритель выбирает сторону роли
  (слева, справа, сверху, снизу) в My view, и расположение слотов всех карточек с такой
  ролью меняется без правки отчёта.
status: draft
implementation: "Не начато. Предшествует: viewer-local-overrides (слой зрителя по видам), input-module (форма My view)."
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
      - src/DashSpec.Composition/Plugins/Builtins/ViewerPresentationBuiltinPlugin.cs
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
  - id: role-word-in-diagram-line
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
    enforcement: test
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
        file: src/DashSpec.Execution.Runtime/CardInteriorLayoutCompactor.cs
        member: CardInteriorLayoutCompactor.Compact
      role: subject
      invariants: [slot-position.author-board-is-default, slot-position.every-side-changes-the-board]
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

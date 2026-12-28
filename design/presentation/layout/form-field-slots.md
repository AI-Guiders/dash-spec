---
type: ADR
schema_version: 2
title: "Двухколоночная сетка настроек `shape = table` на слотах стека и доски секций My view"
description: >-
  Табличная форма настроек (`| Подпись | Контрол |`) раскладывается штатными `PlacementSlotGrid` и
  `PlacementSlot` без фиксированных ширин в плагине `Input`, единица измерения рисуется внутри
  самого контрола стека (`StackValueInputContext.Unit`), а секции `my_view.ds` используют доску
  `layout` с полноширинным блоком `mid`.
status: accepted
implementation: >-
  Внедрено. Планировщик строк формы — `FormRowSlotPlan.Plan` и дорожки
  `PlacementGridCss.FormGridStyle` (`src/DashSpec.Execution.Runtime`); в
  `LayoutSlotEngine.PlanHostSectionBoard` исправлено снятие `:weight` с токена клетки при разрешении
  карточки доски вкладки. Единица измерения передаётся через `StackValueInputContext.Unit`
  (`src/DashSpec.Viz/StackChromeContexts.cs`) и выводится внутри `<End>` компонента
  `RadzenNumberInput.razor`. `FormCardViz.razor` рендерит сетку через `PlacementSlotGrid` и
  `PlacementSlot`, из `input-form.css` убраны `grid-template-columns` и ширины колонок, правила
  сетки `.form-slot-grid` (включая container query `@container (max-width: 18rem)`) живут в
  `cards.css` стека Radzen. Все 9 секций `stdlib/input/my_view.ds` переведены на доски `layout` с
  весами `5:7` (или равными долями для `slots`) и полноширинными строками в `mid`. Тесты —
  `FormRowSlotPlanTests` (`DashSpec.Core.Tests`) и `InputPluginTests`
  (`DashSpec.Architecture.Tests`).
language: ru-RU
tags: [dashspec, adr, presentation, layout, input]

dod:
  domain: presentation
  object: layout
  decision: form-field-slots

boundaries:
  why: >-
    Двухколоночная форма `shape = table` (`| Подпись | Контрол |`) удобна для экрана настроек:
    подписи читаются сверху вниз по левому столбцу, а контролы выровнены по одной вертикали справа.
    Однако её реализация в `DashSpec.Plugin.Input` разъехалась по трём причинам. Во-первых, единицу
    измерения вынесли в отдельную третью колонку `4.5rem` всей таблицы, хотя единица есть только у
    отдельных числовых полей, а у остальных строк справа оставалась пустая полоса. Во-вторых,
    `input-form.css` задавал жёсткие минимумы `minmax(8rem, 1fr) minmax(9rem, 12rem) 4.5rem`
    (368 px) мимо `PlacementSlotGrid`/`PlacementSlot` и без переключения при узкой карточке.
    В-третьих, карточки в `stdlib/input/my_view.ds` размещались одиночными `place { span = 4 }` и
    `place { span = 8 }` вместо доски секции: на экранах `≤ 1200 px` (`Mid`) внутри Control Center
    пример уходил вниз на `6/6`, а карточка настроек сжималась в `2/6` (192 px при четырёх пустых
    колонках справа), и поля вываливались за правую рамку карточки.
  when: >-
    Применяется к карточкам семейства `form` (`plugins/input/input-module`), контролам значений
    рендер-стека (`StackValueInputContext`) и раскладке секций встроенного модуля
    `stdlib/input/my_view.ds`. Ядро компилятора, `SlotPlaneBuilder` и `Surface.Blazor` не меняются.
  where:
    include:
      - src/DashSpec.Viz/StackChromeContexts.cs
      - src/DashSpec.Execution.Runtime/FormRowSlotPlan.cs
      - src/DashSpec.Execution.Runtime/PlacementGridCss.cs
      - src/DashSpec.Execution.Runtime/LayoutSlotEngine.cs
      - plugins/DashSpec.Plugin.Input/DashSpec.Plugin.Input.csproj
      - plugins/DashSpec.Plugin.Input/_Imports.razor
      - plugins/DashSpec.Plugin.Input/Components/FormCardViz.razor
      - plugins/DashSpec.Plugin.Input/wwwroot/css/input-form.css
      - plugins/DashSpec.Plugin.Input/stdlib/input/my_view.ds
      - plugins/stack/DashSpec.Stack.Radzen/Components/RadzenNumberInput.razor
      - plugins/stack/DashSpec.Stack.Radzen/wwwroot/css/parts/cards.css
      - tests/DashSpec.Core.Tests/FormRowSlotPlanTests.cs
      - tests/DashSpec.Architecture.Tests/InputPluginTests.cs
    exclude:
      - src/DashSpec.Modeling.Parse/**
      - src/DashSpec.Execution.Runtime/SlotPlaneBuilder.cs
      - src/DashSpec.Surface.Blazor/**

decision:
  what: >-
    1. Единица измерения переносится в контракт контрола рендер-стека (`StackValueInputContext.Unit`):
    `RadzenNumberInput` выводит её в штатном слоте `<End>` внутри `RadzenFormField` (одинаково для
    `shape = table` и `shape = list`), так что третья колонка таблицы исчезает и строка `table`
    состоит ровно из двух колонок — `| Подпись | Контрол |`.
    2. Строки `FormCardViz` раскладываются через штатные `PlacementSlotGrid` и `PlacementSlot`
    (`DashSpec.Presentation`) по плану `FormRowSlotPlan` (`DashSpec.Execution.Runtime`) на стандартной
    12-колоночной сетке `minmax(0, 1fr)`:
    - для `FormShape.Table` на `Wide` и `Mid`: подпись занимает `col 1 / span 5`, контрол —
    `col 6 / span 7`; на `Narrow` (а также при ширине контейнера карточки `< 18rem` через container
    query в CSS стека) сетка переключается в 1 колонку (`--tracks-narrow`), где подпись стоит строкой
    над контролом без наезда элементов;
    - для `FormShape.List`: контрол сам рисует подпись (`Captionless = false`) и занимает всю строку
    (`col 1 / span 12`, на `Narrow` `span 1`);
    - строка ошибки (`Rejected`), если она есть, занимает следующую строку на всю ширину сетки;
    номера строк в каждом классе идут подряд без пропусков.
    3. Из `plugins/DashSpec.Plugin.Input/wwwroot/css/input-form.css` удаляются `grid-template-columns`
    и фиксированные `rem`-ширины; переключение `--tracks*` и `--gc*`/`--gr*` (включая container
    query для узкой карточки) и растяжение `.rz-form-field` на ширину ячейки живут в CSS стека
    (`DashSpec.Stack.Radzen`).
    4. В `plugins/DashSpec.Plugin.Input/stdlib/input/my_view.ds` с карточек снимаются одиночные блоки
    `layout { place { … } }`, а каждая `section` получает штатную доску `layout`:
    `[ <kind>_settings:5 <kind>_preview:7 ]` на широком экране (для `section slots` —
    `[ drill_settings detail_settings ]`) и полноширинные строки друг под другом в блоке `mid`.
  trade_off: >-
    Свойство `shape = table | list` остаётся у семейства `form`: набор полей по-прежнему приходит
    потоком строк из `IDataSink` без ручного перечисления каждого свойства в `my_view.ds`. На
    экранах `769..1200 px` (`Mid`) в Control Center пример диаграммы в «My view» встаёт под
    карточкой настроек на полную ширину вместо узкого соседства сбоку.

alternatives:
  - id: separate-unit-column
    option: Оставить единицу измерения третьей колонкой таблицы формы.
    why: >-
      Отнимает ширину у всех строк карточки (выпадающих списков и переключателей), у которых единиц
      нет, хотя `RadzenFormField` поддерживает суффикс `<End>` внутри самого числового поля.
  - id: list-only-without-table-shape
    option: Убрать `shape = table` и рисовать все настройки только вертикальными полями с рамкой.
    why: >-
      Ухудшает чтение экрана настроек: названия смешиваются с рамками полей и переключателями вместо
      ровного левого столбца подписей и правого столбца контролов.
  - id: hardcoded-plugin-css
    option: Подбирать `rem`-минимумы колонок в `input-form.css` плагина `Input`.
    why: >-
      Плагин ввода считает вёрстку мимо слотов и стека; фиксированные минимумы выходят за рамку
      карточки, а сжимаемые схлопывают подпись под контролом.

invariants:
  - id: form-field-slots.two-column-table-with-inline-unit
    rule: >-
      В `FormShape.Table` строка состоит из двух слотов (`Подпись` `span 5` и `Контрол` `span 7` на
      12 дорожках `Wide`/`Mid`, и две последовательные строки по 1 колонке на `Narrow`), а единица
      измерения передаётся через `StackValueInputContext.Unit` внутрь контрола стека.
    enforcement: test
  - id: form-field-slots.plugin-owns-no-grid-css
    rule: >-
      `FormCardViz.razor` выводит ячейки через `PlacementSlotGrid` и `PlacementSlot`;
      `input-form.css` плагина `Input` не содержит `grid-template-columns` и ширин колонок.
    enforcement: test
  - id: form-field-slots.my-view-sections-use-boards
    rule: >-
      Каждая секция `my_view.ds` задаёт доску `layout` с весами для широкого экрана и полноширинными
      строками в блоке `mid`, так что на классе `Mid` карточка настроек занимает всю ширину доски.
    enforcement: test
  - id: form-field-slots.sink-flow-unchanged
    rule: >-
      Чтение строк из `IDataSink` и запись через `DataSinkRegistry.WriteAsync` не меняются; новые
      свойства поставщиков попадают в форму без правки `my_view.ds`.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
implementation_after: []
related:
  - target: plugins/input/input-module
    kind: extends
  - target: presentation/layout/assembled-slot-plane
    kind: complements
  - target: presentation/render-stack/stack-choice-and-theme-token
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/FormRowSlotPlan.cs
        member: FormRowSlotPlan.Plan
      role: enforces
      invariants:
        - form-field-slots.two-column-table-with-inline-unit
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/PlacementGridCss.cs
        member: PlacementGridCss.FormGridStyle
      role: enforces
      invariants:
        - form-field-slots.two-column-table-with-inline-unit
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/FormRowSlotPlanTests.cs
        member: FormRowSlotPlanTests
      role: enforces
      invariants:
        - form-field-slots.two-column-table-with-inline-unit
        - form-field-slots.my-view-sections-use-boards
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/InputPluginTests.cs
        member: InputPluginTests.Form_renders_through_placement_slots_with_inline_stack_units_and_owns_no_grid_css
      role: enforces
      invariants:
        - form-field-slots.plugin-owns-no-grid-css
        - form-field-slots.two-column-table-with-inline-unit
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/InputPluginTests.cs
        member: InputPluginTests.My_view_sections_lay_cards_out_with_boards_and_full_width_mid_rows
      role: enforces
      invariants:
        - form-field-slots.my-view-sections-use-boards
---

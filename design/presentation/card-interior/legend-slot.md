---
type: ADR
schema_version: 2
title: "Легенда — слот интерьера карточки; внутри она список, размещённый таблицей"
description: >-
  Легенда перестаёт быть внутренностью компонента диаграммы и становится слотом интерьера карточки:
  где ей стоять, решает планировщик интерьера. Внутри она список (presentation/layout/row-template),
  размещённый таблицей без границ по строке из stdlib — один элемент, одна строка; отчёт может
  заменить строку своей. Рендер заполняет роли и не считает раскладку.
status: accepted
implementation: >-
  Внедрено. Слот `legend` вида `Chrome` синтезируется в `SlotPlaneBuilder` и ставится в доску
  `CardInteriorLayoutCompactor`/`LegendSlotLayout` по токену `legend` (автор + слой зрителя; токен
  автора сильнее, при `legend = hidden` — ошибка с именем карточки). План легенды строится после
  чтения данных: `CardLegendRenderBuilder` берёт элементы из payload (серии/категории графика или
  шкала тепловой карты) и строку из `RowListPlan`/`RowTemplateCatalog`; `CardLegendSlot` заполняет
  роли `sign`, `description`, `min`, `scale`, `max` через `PlacementSlotGrid` и `PlacementSlot`,
  клик скрывает/возвращает серию или категорию в `ICardVizDisplayState`. Слой зрителя перестраивает
  интерьер в `DashboardSessionService.ViewerInteriorFor`, встроенная легенда RadzenChart скрыта,
  старые стили легенды удалены. Тесты: `LegendSlotTests` (Core и Architecture).
language: ru-RU
tags: [dashspec, adr, presentation, card-interior]

dod:
  domain: presentation
  object: card-interior
  decision: legend-slot

boundaries:
  why: >-
    Легенда сегодня раскладывается в двух местах мимо планировщика. У графиков её рисует компонент
    диаграммы у себя внутри (`plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/RadzenCardViz.razor:62`),
    сторону задаёт `legend = top | bottom | left | right`, а пункты идут как строки текста и
    переносятся как слова в абзаце. Замер на карточке `peak_concurrent_proxy_by_version` (вид «Линия»,
    2026-12-21): ширина легенды 400 px, ширины пунктов 194, 196, 155, 145 и 51 px; в первой строке один
    пункт и пустое место, второй пункт второй строки начинается на 208 px, третьей — на 157 px. У
    тепловой карты легенда — наш блок внутри слота диаграммы (`DashboardCardView.RenderSlotLegend`),
    она делит с диаграммой высоту слота, и её нельзя поставить отдельно. Клик по пункту прячет ряд на
    графике, кнопка `L` на панели карточки прячет легенду — оба поведения нужно сохранить.
  when: >-
    Применяется к карточкам с диаграммой-графиком (линия, область, столбцы, круговая и другими), у
    которой `legend` не `hidden`, и к карточкам с тепловой картой, у которой есть блок `legend` с
    подписями шкалы (`MatrixPresentation.ShowsGradientLegend`). Таблица, диаграмма Ганта и число
    легенды не имеют. Легенда — первый потребитель строки (presentation/layout/row-template);
    какие ряды и цвета попадают в неё, по-прежнему решает построитель данных диаграммы.
  where:
    include:
      - src/DashSpec.Execution.Runtime/SlotPlaneBuilder.cs
      - src/DashSpec.Execution.Runtime/CardInteriorLayoutDefaults.cs
      - src/DashSpec.Execution.Runtime/CardInteriorSlotResolver.cs
      - src/DashSpec.Execution.Runtime/LayoutSlotEngine.cs
      - src/DashSpec.Execution.Runtime/RowListPlan.cs
      - src/DashSpec.Execution.Core/stdlib/layouts/legend_row.ds
      - src/DashSpec.Execution.Core/stdlib/layouts/legend_scale.ds
      - src/DashSpec.Abstractions/Plugins/ICardVizDisplayState.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/LayoutSlotRendererRegistry.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/CardVizDisplayStateService.cs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/CardInteriorSlotContent.razor
      - src/DashSpec.Surface.Blazor/Components/Dashboard/CardLegendSlot.razor
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardCardView.razor
      - plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/RadzenCardViz.razor
      - plugins/stack/DashSpec.Stack.Radzen/wwwroot/css/parts/cards.css
      - plugins/stack/DashSpec.Stack.Radzen/wwwroot/css/chrome.css
      - plugins/viz/DashSpec.Plugin.Viz.Radzen/wwwroot/css/card-viz.css
      - tests/DashSpec.Core.Tests/LegendSlotTests.cs
      - tests/DashSpec.Core.Tests/SlotPlaneBuilderTests.cs
    exclude:
      - src/DashSpec.Execution.Runtime/ChartSeriesPayloadBuilder.cs
      - src/DashSpec.Execution.Runtime/MatrixPayloadBuilder.cs

decision:
  what: >-
    1. Легенда — слот интерьера карточки: узел `legend` вида `Chrome` в `SlotPlane.CardInteriors`,
    как слот `apply` у хрома фильтров (`SlotPlaneBuilder.PlanChrome`). Сборка плоскости синтезирует
    его для каждой карточки с легендой; в графе документа нового узла нет.
    2. Где стоит слот, решает планировщик интерьера. Токен `legend` читается из эффективного
    оформления карточки — автора и слоя зрителя. Автор может написать токен `legend` в доске
    `layout` карточки наравне с токенами диаграмм и фильтров. Без токена слот ставится по токену:
    `bottom` (умолчание) — отдельной строкой во всю ширину после строк диаграмм; `top` — отдельной
    строкой перед ними; `left` и `right` — колонкой в 3 дорожки в первой строке диаграмм, а остальные
    клетки этой строки делят оставшиеся 9 дорожек по своим весам (`[ diagram:9 legend:3 ]`,
    `[ heatmap:6 drill:3 legend:3 ]` у строки `[ heatmap:3 drill:1 ]`). Запись по умолчанию
    отмечается (`Provenance: RecordedDefault`). Токен `legend` при `legend = hidden` — ошибка с
    именем карточки.
    3. Внутри слота легенда — список (presentation/layout/row-template), размещённый таблицей без
    границ: один элемент — одна строка. У графика строка `legend_row` — обозначение и подпись одного
    ряда; у тепловой карты — `legend_scale`: минимум, шкала и максимум, один элемент. Обе строки
    лежат в stdlib; отчёт заменяет любую одноимённой. Размещение списка задаёт свойство `shape`
    легенды, как у формы настроек; в этом шаге оно одно — `table`, другое добавляется своим
    решением. План строится в конвейере, когда данные карточки уже прочитаны, и приходит в компонент
    готовым; компонент выводит клетки через `PlacementSlotGrid` и `PlacementSlot`.
    4. Что считается элементом, определяет построитель данных диаграммы: у графика — ряд (у круговой
    — категория) с именем и цветом; у тепловой карты — один элемент, шкала с подписями.
    5. Рендер слота — `CardLegendSlot` (Surface). Он заполняет роли строк: `sign` — маркер ряда
    (линия с точкой, прямоугольник или круг — по виду диаграммы), `description` — имя ряда, `min`,
    `scale`, `max` — шкала тепловой карты. Длинное имя обрезается многоточием, полное показывается
    во всплывающей подсказке. Клик по элементу прячет или возвращает ряд на графике в текущей
    сессии (состояние в `ICardVizDisplayState`); кнопка `L` прячет и показывает весь слот легенды,
    как раньше. Легенда длиннее ряда (круговая с десятками категорий) прокручивается внутри слота и
    не растягивает ряд.
    6. Слой зрителя меняет у легенды то, что уже объявлено его свойством: сторону или `hidden`.
    Заменять строку легенды зритель не может.
    7. Легенда компонента диаграммы (`RadzenLegend`) и блок легенды внутри слота тепловой карты
    удаляются вместе со своими стилями раскладки.
  trade_off: >-
    Доли столбцов заданы строкой, а не измерены по тексту, поэтому длинное имя в узком столбце
    обрезается многоточием. Вид маркеров для графиков рисуем мы, а не компонент диаграммы. Слот
    легенды собирается до чтения данных, поэтому у графика с одним рядом (кроме круговой) слот есть,
    но остаётся пустым. Зритель не может выбрать другое размещение легенды: строку и `shape` меняет
    только отчёт.

alternatives:
  - id: legend-inside-the-diagram-component
    option: >-
      Оставить легенду компонента диаграммы и выровнять её пункты сеткой в CSS.
    why: >-
      Раскладка остаётся в чужом компоненте и в CSS: планировщик её не видит, автор и зритель не
      могут переставить легенду, проверить раскладку тестом нельзя.
  - id: legend-block-inside-the-diagram-slot
    option: >-
      Рисовать легенду графикам так же, как тепловой карте сейчас — блоком внутри слота диаграммы.
    why: >-
      Легенда делит со схемой высоту и ширину слота диаграммы и не имеет своего размещения; поставить
      её отдельной строкой или колонкой нельзя.
  - id: legend-rows-planned-in-code
    option: >-
      Раскладывать пункты легенды планировщиком в коде с зашитыми долями, как строки формы настроек
      сегодня.
    why: >-
      Автор отчёта не видит и не меняет раскладку; легенда и форма настроек — один случай, и
      описывать их по-разному не нужно.

invariants:
  - id: legend-slot.is-an-interior-slot
    rule: >-
      У карточки с легендой в `SlotPlane.CardInteriors` есть слот `legend` вида `Chrome`; при
      `legend = hidden` его нет.
    enforcement: test
  - id: legend-slot.side-tokens-place-the-slot
    rule: >-
      Без токена в доске слот стоит отдельной строкой во всю ширину: после строк диаграмм при
      `bottom` и по умолчанию, перед ними при `top`; при `left` и `right` — колонкой в 3 дорожки в
      первой строке диаграмм. Токен зрителя из слоя меняет это размещение.
    enforcement: test
  - id: legend-slot.author-token-wins
    rule: >-
      Токен `legend` в доске `layout` карточки размещает слот туда, куда его поставил автор; токен
      при `legend = hidden` — ошибка с именем карточки.
    enforcement: test
  - id: legend-slot.list-is-a-borderless-table
    rule: >-
      Элементы легенды идут по строке шаблона: элемент i — строка i, столбцы обозначения и подписи
      совпадают во всех строках; у тепловой карты одна строка шкалы; элементы идут в порядке данных.
    enforcement: test
  - id: legend-slot.report-replaces-the-row
    rule: >-
      Модуль отчёта `scope row` с именем `legend_row` или `legend_scale` заменяет стандартную
      строку для этого отчёта.
    enforcement: test
  - id: legend-slot.renderer-fills-roles-only
    rule: >-
      `CardLegendSlot` заполняет роли `sign`, `description`, `min`, `scale`, `max` и не содержит
      раскладки элементов (сетки, ширин, переносов): клетки выводятся через `PlacementSlotGrid` и
      `PlacementSlot`.
    enforcement: test
  - id: legend-slot.click-toggles-series
    rule: >-
      Клик по элементу легенды прячет ряд на графике, повторный клик возвращает; состояние живёт в
      `ICardVizDisplayState` и очищается вместе с остальными переключателями карточки.
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
implementation_after:
  - presentation/layout/row-template
related:
  - target: presentation/layout/row-template
    kind: extends
  - target: presentation/card-interior/layout-board
    kind: extends
  - target: presentation/card-interior/multi-slot
    kind: extends
  - target: presentation/layout/assembled-slot-plane
    kind: extends
  - target: presentation/layout/form-field-slots
    kind: complements
  - target: presentation/card/chart-chrome-merge
    kind: complements
  - target: presentation/card/chrome-contributor-family
    kind: complements

code_correspondence:
  anchors: []
---

## Пример

Карточка с тепловой картой и таблицей подробностей, легенда по умолчанию:

```text
layout
  [ heatmap:3 drill:1 ]
end layout
```

```text
[ heatmap:3 drill:1 ]
[ legend            ]      ← отдельная строка во всю ширину, RecordedDefault
```

Та же карточка, легенда колонкой справа (`legend = right`, токен не написан): колонка занимает
3 дорожки, клетки первой строки делят оставшиеся 9 по весам 3 : 1.

```text
[ heatmap:6 drill:3 legend:3 ]   ← heatmap 6 дорожек, drill 3, legend 3; legend стоит один раз, в первой строке
```

Легенда графика из пяти рядов — список, размещённый таблицей без границ по строке `legend_row`
(обозначение — 1 дорожка, подпись — 11):

```text
[ s1 ][ d1 ]
[ s2 ][ d2 ]
[ s3 ][ d3 ]
[ s4 ][ d4 ]
[ s5 ][ d5 ]
```

Легенда тепловой карты — список из одного элемента по строке `legend_scale`:

```text
[ min ][   scale   ][ max ]
```

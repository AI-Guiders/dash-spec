---
type: ADR
schema_version: 2
title: "Несколько слотов диаграмм в карточке (без legacy-стека хоста)"
description: >-
  В одной карточке можно разместить N слотов диаграмм с тем же bracket-синтаксисом, что у вкладки и
  `nest`; каждая карточка разрешается во внутреннюю доску, и хост рендерит только её.
status: accepted
implementation: >-
  Реализовано. Слоты собирает `CardDiagramSlotBuilder` (`diagram ref`, несколько слотов, `payload`),
  данные слоты получают проводкой `data flow` (блока `data for` в грамматике нет). Основной слот
  выбирают `CardDiagramSlotBuilder.resolvePrimarySlotKey` и
  `CardDiagramSlotCatalog.ResolvePrimarySlotRef`, рендеры слотов —
  `CardRenderService.RenderSecondarySlotsAsync` (`InteriorSlotRenders`). Доска по умолчанию
  синтезируется при компоновке, не в парсере: у карточки без `layout` поле `InteriorBoard` пусто,
  доску подставляет `CardInteriorLayoutCompactor` через `CardInteriorLayoutDefaults.Synthesize`
  (тест `Synthesized_interior_layout_places_diagram_only_not_head_local_filters`). Отличия от
  черновика — в абзаце «Изменено по коду» ниже. `CardInteriorVizHost` в дереве нет:
  диспетчеризация viz — `CardVizHost` в плагине viz, ячейка слота — `CardInteriorSlotContent`
  в Surface; общие `CardFilterChromeSlotOrder` и `PlacementGridCss` лежат в
  `DashSpec.Execution.Runtime` (`DashSpec.Core` расформирован).
language: ru-RU
tags: [dashspec, adr, card-interior]

dod:
  domain: presentation
  object: card-interior
  decision: multi-slot

boundaries:
  why: >-
    Доски вкладок и `nest` уже трактуют ячейку как вложенную bracket-сетку. Внутренности карточки v1
    допускали один слот диаграммы плюс локальные фильтры; drill жил отдельной карточкой, а карточки
    без `layout { }` хост рендерил legacy-путём — фиксированным стеком фильтров и диаграммы. Автору
    нужны N слотов диаграмм в одной карточке (heatmap и таблица drill) с тем же bracket-синтаксисом,
    что у вкладки и `nest`, без второй карточной обвязки.
  when: >-
    Применяется к карточке с несколькими слотами диаграмм. Не входит: `nest` внутри карточки;
    combobox `views` на каждый слот; `toggle_viz_legend` (отдельное решение —
    presentation/viz-axis/axis-presentation); замена `CardDefinition` анонимными узлами раскладки —
    карточка остаётся единицей bind, click и chrome.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Card/CardDiagramSlotBuilder.fs
      - src/DashSpec.Modeling.Parse/Card/CardTypes.fs
      - src/DashSpec.Execution.Runtime/CardDiagramSlotCatalog.cs
      - src/DashSpec.Execution.Runtime/CardInteriorLayoutCompactor.cs
      - src/DashSpec.Execution.Runtime/CardInteriorLayoutDefaults.cs
      - src/DashSpec.Execution.Runtime/CardInteriorSlotResolver.cs
      - src/DashSpec.Execution.Runtime/CardInteriorSlotPlan.cs
      - src/DashSpec.Execution.Runtime/CardFilterChromeSlotOrder.cs
      - src/DashSpec.Execution.Runtime/PlacementGridCss.cs
      - src/DashSpec.Presentation/Components/CardInteriorGrid.razor
      - src/DashSpec.Surface.Blazor/Components/Dashboard/CardInteriorSlotContent.razor
      - plugins/viz/DashSpec.Plugin.Viz.Builtins/Components/Hosting/CardVizHost.razor
      - plugins/filter/DashSpec.Plugin.Filter.Builtins/Components/FilterWidgetHost.razor
      - tests/DashSpec.Core.Tests/CardInteriorLayoutTests.cs
    exclude: []

decision:
  what: >-
    В карточке допускается N слотов диаграмм. Идентификатор слота — `diagram ref H` → токен `H` во
    внутренней доске; анонимная одиночная диаграмма получает зарезервированный токен `diagram`
    (`__diagram__` в IR). Данные слот получает проводкой `data flow` — `node [port] -> [rows] <slot>`
    (language/card/structured-card-and-report-composition; блока `data for` в грамматике нет). На
    слоте живут `Diagram`, `DataSource` и список bound-фильтров (свой для слота; `bind` карточки
    достаётся слотам без своего списка); на карточке остаются `on click`, `views`, `limits` (для
    основной matrix), заголовок и chrome. Основной слот — первый слот диаграммы на явной доске,
    иначе первый объявленный. Каждая карточка обязана разрешиться во внутреннюю доску до запуска
    хоста: без явного `layout` доска по умолчанию — строка `[ <слот> ]` на каждый слот диаграммы,
    тот же placer, без альтернативной разметки хоста; с явным `layout` автор обязан перечислить
    каждый слот диаграммы, токены локальных фильтров — по желанию. Хост рендерит только
    `.card-interior-grid` (`CardInteriorGrid`) по размещениям внутренней доски
    (`CardInteriorLayoutCompactor.Compact`). Основной слот остаётся в полях верхнего уровня
    `CardRenderResult` (тулбар, views, экспорт); дополнительные слоты — в
    `InteriorSlotRenders[slotId]` с теми же семействами viz. Клики и навигация по heatmap идут по
    основному слоту; внутренний drill после `drill table from cell` использует overlay карточки и
    обновление `CardInteriorSlots` (host/host/card-refresh-scopes), heatmap остаётся на области
    фильтров дашборда.
  trade_off: ""

alternatives: []

invariants:
  - id: card-slots.interior-board-always
    rule: >-
      Каждая карточка разрешается во внутреннюю доску до запуска хоста; без `layout` доска
      синтезируется (по строке на слот диаграммы), альтернативной разметки хоста нет.
    enforcement: test
  - id: card-slots.explicit-board-covers-all
    rule: >-
      При явном `layout` автор перечисляет каждый слот диаграммы; токен локального фильтра на доске
      необязателен.
    enforcement: test
  - id: card-slots.multiple-diagram-slots
    rule: >-
      Карточка может нести несколько слотов диаграмм: `diagram ref <slot> <name>` и ссылки `data flow`
      на слот; bound-фильтры — свои для слота.
    enforcement: test
  - id: card-slots.primary-payload-top-level
    rule: >-
      Основной слот остаётся в полях верхнего уровня `CardRenderResult`; дополнительные слоты — в
      `InteriorSlotRenders[slotId]`.
    enforcement: manual
  - id: card-slots.card-level-properties-stay-on-card
    rule: '`on click`, `views`, `limits`, заголовок и chrome остаются на карточке, а не на слоте.'
    enforcement: manual
  - id: card-slots.click-uses-primary-slot
    rule: >-
      Клики и навигация по heatmap идут по основному слоту; внутренний drill обновляет только
      внутренности карточки.
    enforcement: manual
  - id: card-slots.plugins-fill-cells
    rule: >-
      Хост только строит bracket-сетки и передаёт именованные ячейки рендерерам; семантика фильтров
      и диаграмм живёт в плагинах.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/card-interior/layout-board
    kind: extends
  - target: presentation/layout/board-nest
    kind: complements
  - target: presentation/card/cell-drill-tabular-payload
    kind: complements
  - target: language/card/structured-card-and-report-composition
    kind: complements
  - target: host/host/card-refresh-scopes
    kind: complements
  - target: presentation/filter/widget-plugins
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardDiagramSlotBuilder.fs
        member: CardDiagramSlotBuilder.build
      role: enforces
      invariants:
        - card-slots.multiple-diagram-slots
        - card-slots.card-level-properties-stay-on-card
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardInteriorLayoutDefaults.cs
        member: CardInteriorLayoutDefaults.Synthesize
      role: enforces
      invariants: [card-slots.interior-board-always]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardInteriorLayoutCompactor.cs
        member: CardInteriorLayoutCompactor.Compact
      role: enforces
      invariants:
        - card-slots.interior-board-always
        - card-slots.explicit-board-covers-all
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardDiagramSlotCatalog.cs
        member: CardDiagramSlotCatalog.ResolvePrimarySlotRef
      role: enforces
      invariants: [card-slots.click-uses-primary-slot]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Rendering/CardRenderService.cs
        member: CardRenderService.RenderCoreAsync
      role: enforces
      invariants: [card-slots.primary-payload-top-level]
    - anchor:
        family: code
        file: src/DashSpec.Presentation/Components/CardInteriorGrid.razor
        member: CardInteriorGrid
      role: enforces
      invariants: [card-slots.plugins-fill-cells]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardInteriorLayoutTests.cs
        member: Synthesized_interior_layout_places_diagram_only_not_head_local_filters
      role: enforces
      invariants: [card-slots.interior-board-always]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardInteriorLayoutTests.cs
        member: Parse_rejects_interior_board_missing_diagram_slot
      role: enforces
      invariants: [card-slots.explicit-board-covers-all]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/CardInteriorLayoutTests.cs
        member: Parse_card_with_two_diagram_slots_and_data_for
      role: enforces
      invariants: [card-slots.multiple-diagram-slots]
---

## Контракт композиции: сетку строит хост, ячейку заполняет плагин

Хост только материализует bracket-сетки и передаёт именованные ячейки рендерерам.

Таблица и пример ниже — в синтаксисе на момент решения; действующая форма — см.
`language/card/structured-card-and-report-composition`.

| Сетка | Кто объявляет токены | Кто рендерит в ячейку |
|-------|----------------------|-----------------------|
| Доска вкладки / страницы | `.dashlayout` | Оболочка карточки (ячейка = одна карточная обвязка + корень внутренностей) |
| `filters layout` карточки | Веса из спеки (`usage_date:2 apply:1 …`) | Виджеты плагина фильтров + ручной Apply (presentation/filter/widget-plugins) |
| Внутренняя доска `layout { }` карточки | Строки спеки (`[ heatmap ]`, `[ drill ]`) | Viz-плагин по `diagram ref` / `InteriorSlotRenders` |

Спека и ядро отвечают: «это карточка, у меня N слотов» (доски, bind'ы, click) и «это диаграмма, я в
слот `drill`» (`data for`, `diagram ref`).

Плагины отвечают: «я занимаю слот X» — id виджета фильтра или id рендерера; семантики фильтров и
диаграмм в хосте нет, кроме итерации по размещениям и проводки колбэков сессии.

Цель: хост держит оболочку карточки (заголовок, сворачивание, экспорт, fullscreen, extension-блоки)
и итерирует внутренние размещения; хром фильтров (`CardLocalFilterChrome`, `FilterWidgetHost`) живёт
в `DashSpec.Plugin.Filter.Builtins`; диспетчеризация viz (`CardVizHost`) — в
`DashSpec.Plugin.Viz.Builtins`; общие порядок слотов и CSS — `CardFilterChromeSlotOrder` и
`PlacementGridCss`; `CardInteriorGrid` — в Presentation.

**Изменено по коду (отдельного решения нет).** Было: без явного `layout { }` доску по умолчанию
синтезирует парсер — строки фильтров и `[ diagram ]`; при явной доске автор обязан перечислить и
каждый токен локального фильтра. Стало: доску по умолчанию подставляет при компоновке
`CardInteriorLayoutCompactor` через `CardInteriorLayoutDefaults.Synthesize` (поле `InteriorBoard`
после разбора пусто) — по одной строке на слот диаграммы, без локальных фильтров; на явной доске
обязательны только слоты диаграмм (`CardInteriorLayoutCompactor.ValidateCoverage`), токен
локального фильтра необязателен — фильтр без токена остаётся в хроме головы карточки
(`DashboardCardView.HasHeadChromeLocalFilters`).

## Пример: heatmap и таблица drill в одной карточке

Карточка `peak_concurrent_proxy`: отдельная карточка drill вливается в одну карточку.

```text
diagram ref main …
diagram ref drill demo_peak_concurrent_proxy_drill_table
data … end data
data for drill … end data
layout
  [ main ]
  [ drill ]
end layout
```

---
type: ADR
schema_version: 2
title: "Radzen-рендер — паритет фич с self-made"
description: >-
  Radzen-рендер таблицы покрывает фичи self-made-таблицы и вправе давать больше: интерактив зрителя
  (выбор и порядок колонок), копирование колонки; экспорт остаётся общим chrome-плагином, заморозка
  колонок — ключ спеки, строки Radzen локализуются плагином.
status: accepted
implementation: >-
  Реализовано в `plugins/viz/DashSpec.Plugin.Viz.Radzen` и
  `src/DashSpec.Execution.Runtime/TablePresentation.cs` (`RadzenCardViz`, `RadzenVizScripts`,
  `table-copy.js`, `RadzenRuLocalizer` + `RadzenRuStrings.resx`, `TablePresentation.FrozenColumns`).
  Атрибуты грида, `Frozen` и `HeaderTemplate` колонок — в `TypedTableGrid.razor`: выбор колонок
  включается при больше четырёх полях (`AllowColumnPicking="@(Fields.Count > 4)"`), порядок
  колонок — `AllowColumnReorder="true"`, кнопка копирования колонки — в `HeaderTemplate`; в
  `RadzenCardViz.razor` остаётся свойство `FrozenColumns`; `frozen_columns` ограничивается
  диапазоном 0..8 в `TablePresentation.FromProperties`. Код шире текста решения: ключ
  `grouping` включает группировку колонок перетаскиванием (`AllowGrouping` в `TypedTableGrid.razor`,
  разбор в `TablePresentation.FromProperties`; пресеты ставят `grouping = off` —
  compiler/stdlib/presentation-presets); `frozen_columns` объявлен и для зрителя (0..8,
  `ViewerPresentationBuiltinPlugin`, presentation/viewer/local-overrides). Файл копирования
  колонки в дереве один — `wwwroot/js/table-copy.js` плагина Radzen; файла self-made-таблицы с
  таким именем нет.
language: ru-RU
tags: [dashspec, adr, radzen]

dod:
  domain: presentation
  object: radzen
  decision: table-grid-extras

boundaries:
  why: >-
    Паритет рендеров: Radzen-рендер покрывает фичи self-made (копирование колонок таблицы, экспорт
    и т.п.) и вправе давать больше. Оригинал не записывает иного контекста.
  when: >-
    Применяется к таблицам в Radzen-рендере (плагин `DashSpec.Plugin.Viz.Radzen`) и к презентации
    таблицы (`TablePresentation`). Column picking и reorder — интерактив зрителя, без
    спек-поверхности; `frozen_columns` — намерение автора, которое self-made игнорирует.
  where:
    include:
      - plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/RadzenCardViz.razor
      - plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/TypedTableGrid.razor
      - plugins/viz/DashSpec.Plugin.Viz.Radzen/RadzenVizScripts.razor
      - plugins/viz/DashSpec.Plugin.Viz.Radzen/Resources/RadzenRuLocalizer.cs
      - plugins/viz/DashSpec.Plugin.Viz.Radzen/wwwroot/js/table-copy.js
      - src/DashSpec.Execution.Runtime/TablePresentation.cs
      - src/DashSpec.Modeling.Parse/PropertySchemas.fs
    exclude: []

decision:
  what: >-
    Radzen-рендер покрывает фичи self-made (копирование колонок таблицы, экспорт и т.п.) и вправе
    давать больше. Таблица: сортировка, фильтры, пейджинг, ресайз (уже были) плюс column picking и
    reorder (интерактив зрителя, без спек-поверхности); copy-per-column — кнопка в шапке колонки,
    копирует отфильтрованную колонку целиком (`wwwroot/js/table-copy.js` плагина Radzen). Экспорт остаётся общим
    chrome-плагином `card_export` (payload-based, все семьи карточек); встроенный экспорт
    RadzenDataGrid не используется. Заморозка колонок — ключ спеки: `presentation frozen_columns = N`
    (намерение автора; self-made игнорирует). Группировка колонок перетаскиванием — тоже
    ключ presentation: `grouping` (намерение автора; пресеты таблиц stdlib ставят `grouping = off`,
    compiler/stdlib/presentation-presets). Локализация строк Radzen — плагинный `ILocalizer`:
    ru-спутника у Radzen нет; плагин отдаёт переводы ключей `RadzenStrings` для ru-культуры,
    остальные — дефолт Radzen.
  trade_off: >-
    Возможности таблицы зависят от Radzen DataGrid: сменить стек значит заново сделать выбор колонок, закрепление и копирование.

alternatives:
  - id: radzen-built-in-grid-export
    option: Встроенный экспорт RadzenDataGrid.
    why: >-
      он только у грида и пишет не то (display-строки вместо wire-ячеек,
      `data/types/dashflow-type-system`).

invariants:
  - id: radzen-table.export-stays-card-export-plugin
    rule: >-
      Экспорт остаётся общим chrome-плагином `card_export` (payload-based, все семьи карточек);
      встроенный экспорт RadzenDataGrid не используется.
    enforcement: manual
  - id: radzen-table.frozen-columns-is-spec-key
    rule: >-
      Заморозка колонок — ключ спеки `presentation frozen_columns = N` (намерение автора); self-made
      его игнорирует.
    enforcement: manual
  - id: radzen-table.copy-per-column
    rule: >-
      copy-per-column — кнопка в шапке колонки, копирует отфильтрованную колонку целиком
      (`wwwroot/js/table-copy.js` плагина Radzen).
    enforcement: manual
  - id: radzen-table.picking-and-reorder-are-viewer-interaction
    rule: >-
      Column picking и reorder — интерактив зрителя, без спек-поверхности.
    enforcement: manual
  - id: radzen-table.radzen-strings-localized-by-plugin
    rule: >-
      Локализация строк Radzen — плагинный `ILocalizer`: плагин отдаёт переводы ключей `RadzenStrings`
      для ru-культуры, остальные — дефолт Radzen.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/render-stack/stack-choice-and-theme-token
    kind: extends
  - target: presentation/layout/assembled-slot-plane
    kind: complements
  - target: data/types/dashflow-type-system
    kind: complements
  - target: host/host/ui-copy-ssot
    kind: complements
  - target: compiler/stdlib/presentation-presets
    kind: complements
  - target: presentation/viewer/local-overrides
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Export/ExportDashSpecPlugin.cs
        member: ExportDashSpecPlugin
      role: enforces
      invariants: [radzen-table.export-stays-card-export-plugin]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/TablePresentation.cs
        member: TablePresentation.FromProperties
      role: enforces
      invariants: [radzen-table.frozen-columns-is-spec-key]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/PropertySchemas.fs
        member: frozen_columns
      role: enforces
      invariants: [radzen-table.frozen-columns-is-spec-key]
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/RadzenCardViz.razor
        member: RadzenCardViz
      role: subject
      invariants: [radzen-table.frozen-columns-is-spec-key]
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.Radzen/Components/TypedTableGrid.razor
        member: TypedTableGrid
      role: enforces
      invariants:
        - radzen-table.copy-per-column
        - radzen-table.picking-and-reorder-are-viewer-interaction
        - radzen-table.frozen-columns-is-spec-key
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.Radzen/RadzenVizScripts.razor
        member: RadzenVizScripts
      role: subject
      invariants: [radzen-table.copy-per-column]
    - anchor:
        family: code
        file: plugins/viz/DashSpec.Plugin.Viz.Radzen/Resources/RadzenRuLocalizer.cs
        member: RadzenRuLocalizer.Get
      role: enforces
      invariants: [radzen-table.radzen-strings-localized-by-plugin]
---

**Устарело:** упоминания собственной (self-made) таблицы — её рендерера в коде нет, таблицу рисует Radzen DataGrid.

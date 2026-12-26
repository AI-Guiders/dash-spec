---
type: ADR
schema_version: 2
title: "Chart chrome merge (`chrome { use … }`)"
description: >-
  Именованные пресеты chart chrome — юниты `module presentation <id>` (`*.ds`), попадающие в
  документ импортом `presentations`; на diagram module они подключаются явным блоком
  `chrome … use <пресет> … end chrome`; итоговый chrome собирается детерминированным merge:
  пресет → inline → умолчания host.
status: accepted
implementation: >-
  Состояние на сегодня. Порядок merge исполняет `ChartChromeProperties.Merge`: пресет по `use`
  (презентации из `SpecLibrary`) → inline-свойства блока `presentation` карточки → умолчания
  в решателях семейств. Presentation-ключи kind-блока diagram (legacy) runtime больше не
  читает: карточка получает их только из блока `presentation`/`chrome` или пресета. Chrome
  юнита diagram сливается с блоком карточки в `CardDiagramResolver.Resolve` (блок карточки
  важнее). Разбор: блоки `presentation` и `chrome` юнита diagram — функция `parseChartChrome`
  (`UnitFragment.fs`), блок `presentation` карточки — `PropertySchemas.presentation`
  (`CardParser.fs`); пресеты — юниты `module presentation <id>`, импорт —
  `import presentations from <Namespace>` (`language/document/import-namespaces`). Класса
  `PresentationModuleParser` нет; форм `include chrome`, `include presentation` и `!include`
  в парсере нет. Пресеты юнитов попадают в библиотеку через `SpecLibraryComposer.Load` →
  `SpecLibrary.FromModuleDocument` (сначала презентации, затем определения diagram).
language: ru-RU
tags: [dashspec, adr, presentation]

dod:
  domain: presentation
  object: card
  decision: chart-chrome-merge

boundaries:
  why: >-
    Chart chrome (`height`, `legend`, `y_max`, `scale_value`, `color_mode`, …) жил в трёх
    местах: inline в `diagram` kind block (legacy), `include presentation "file.dashpresentation"`
    на уровне `.dashdiagram`, `presentation { use = … }` на уровне `card`. Неявный merge через
    `include presentation` на diagram module смешивал регистрацию пресета и подключение —
    сложно читать и отлаживать (особенно цепочки parent + override, как
    `bar_utilization_percent` → `bar_horizontal_320`).
  when: >-
    Применяется к chart chrome диаграммы и карточки. Не входит: переименование
    `PresentationBlock` в модели (внутреннее имя сохранено); глобальный dashboard-level chart
    chrome defaults; автоматическая миграция старых spec в CI (миграция diagram modules —
    ручная).
  where:
    include:
      - src/DashSpec.Modeling.Parse/Import/UnitFragment.fs
      - src/DashSpec.Execution.Core/Parsing/SpecLibraryComposer.cs
      - src/DashSpec.Execution.Runtime/ChartChromeProperties.cs
      - src/DashSpec.Execution.Runtime/CardChromeResolver.cs
      - src/DashSpec.Execution.Runtime/ChartPresentation.cs
      - tests/DashSpec.Core.Tests/ChartRuntimeTests.cs
      - tests/DashSpec.Core.Tests/DashboardParseTests.cs
    exclude: []

decision:
  what: >-
    Именованные пресеты chart chrome — юниты `module presentation <id>` (`*.ds`, `namespace`);
    они попадают в документ импортом `import presentations from <Namespace>`
    (`language/document/import-namespaces`). Подключение на diagram module — блок
    `chrome … use <пресет> … end chrome`: `chrome` на уровне diagram module — синоним chart
    `presentation` (не путать с `card chrome` для `bound_filters`). Порядок merge для итогового
    chart chrome на карточке: library preset (chrome use / presentation use) → inline overrides в
    chrome/presentation block (diagram module или card) → host defaults (percent cap 100 при
    `scale_value=percent`). Legacy-ключи в diagram kind block runtime не читаются. Блок
    `override for <diagram_id>` на карточке (с подблоком `presentation`) — по-прежнему поверх
    chrome юнита diagram. На `card` блок по-прежнему `presentation`
    (`presentation/card/transform-diagramlibrary`); `chrome` на card — только card shell
    (`bound_filters`, `title`, `fold`, `slot_expand`). `SpecLibraryComposer` загружает module
    chart chrome presets до module diagram definitions.
  trade_off: >-
    Presentation-ключи живут только в блоке `presentation`/`chrome` и пресетах; старые
    diagram kind block с такими ключами больше не влияют на вид и требуют переноса в блок
    `presentation`/`chrome`.

alternatives: []

invariants:
  - id: chart-chrome.presets-in-presentation-modules
    rule: >-
      Именованные пресеты chart chrome объявляются юнитом `module presentation <id>` (`*.ds`)
      и попадают в документ импортом `presentations` (`language/document/import-namespaces`).
    enforcement: manual
  - id: chart-chrome.connect-via-chrome-use
    rule: >-
      На diagram module chart chrome подключается блоком `chrome … use … end chrome`; `chrome`
      там — синоним chart `presentation`; форм `include chrome` и `include presentation` нет —
      они удалены вместе с `!include` (`language/document/import-namespaces`).
    enforcement: manual
  - id: chart-chrome.merge-order
    rule: >-
      Merge: library preset → inline overrides блока chrome / presentation → host defaults;
      presentation-ключи diagram kind block runtime не читает.
    enforcement: test
  - id: chart-chrome.card-level-block-is-presentation
    rule: >-
      На `card` блок называется `presentation`; `chrome` на card — только card shell
      (`bound_filters`, `title`, `fold`, `slot_expand`); override карточки поверх chrome юнита
      diagram.
    enforcement: manual
  - id: chart-chrome.presets-loaded-before-diagrams
    rule: >-
      `SpecLibraryComposer` загружает module chart chrome presets до module diagram definitions.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/card/transform-diagramlibrary
    kind: complements
  - target: language/document/import-namespaces
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartChromeProperties.cs
        member: ChartChromeProperties.Merge
      role: enforces
      invariants: [chart-chrome.merge-order]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CardChromeResolver.cs
        member: CardChromeResolver.ResolveChartPresentation
      role: enforces
      invariants: [chart-chrome.merge-order]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/ChartPresentation.cs
        member: ChartPresentation.FromProperties
      role: enforces
      invariants: [chart-chrome.merge-order]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Import/UnitFragment.fs
        member: parseChartChrome
      role: enforces
      invariants: [chart-chrome.connect-via-chrome-use]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Import/UnitFragment.fs
        member: parsePresentationBlock
      role: subject
      invariants: [chart-chrome.presets-in-presentation-modules]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Core/Parsing/SpecLibraryComposer.cs
        member: SpecLibraryComposer
      role: enforces
      invariants: [chart-chrome.presets-loaded-before-diagrams]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/ChartRuntimeTests.cs
        member: CardChromeResolver_merges_library_presets
      role: enforces
      invariants: [chart-chrome.merge-order]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DashboardParseTests.cs
        member: MatrixPresentation_reads_visible_rows_from_chrome_preset_and_series_fallback
      role: enforces
      invariants: [chart-chrome.merge-order]
---

## Именованные пресеты — юнит `module presentation <id>`

```text
module presentation bar_utilization_percent
namespace Demo.Presentations

color_mode = single
default = "#60a5fa"
scale_value = percent
y_max = 100
```

Импорт презентаций в заголовке модуля отчёта:

```text
import presentations from Demo.Presentations
```

Образцы в дереве: юнит — `src/DashSpec.Execution.Core/stdlib/presentation/bar_horizontal_360.ds`,
импорт — `from DashSpec.Std import presentations` (`samples/demo/demo-soak.ds`).

## Подключение на diagram module — `chrome … use … end chrome`

```text
module diagram demo_stakeholder_utilization_bar
namespace Demo.Diagrams

chrome
  use bar_utilization_percent
end chrome

bar
  category = app_name
  value = utilization_pct
end bar
```

`chrome` на уровне **diagram module** — синоним chart `presentation` (не путать с
`card chrome` для `bound_filters`). Образец — `samples/demo/diagrams/dau-donut.ds`.

Сейчас: форм `include chrome "file"`, `include presentation "file"` и `!include` в парсере нет —
они удалены решением `language/document/import-namespaces`; пресет подключается только блоком
`chrome` (или `presentation`) с `use`.

## Порядок merge (runtime)

Для итогового chart chrome на карточке:

```text
library preset (chrome use / presentation use)
  → inline overrides в chrome/presentation block (diagram module или card)
  → host defaults (percent cap 100 при scale_value=percent)
```

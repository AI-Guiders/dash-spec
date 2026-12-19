---
type: ADR
schema_version: 2
title: "Chart chrome merge (`chrome { use … }`)"
description: >-
  Именованные пресеты chart chrome живут в `.dashpresentation`, а на diagram module они
  подключаются явным блоком `chrome { use … }`; итоговый chrome собирается детерминированным
  merge: пресет → inline → legacy-ключи → умолчания host.
status: accepted
implementation: >-
  Порядок merge исполняет `ChartChromeProperties.Merge`: пресет по `use` (презентации из
  `SpecLibrary`) → inline-свойства блока `presentation` / `chrome` → legacy-ключи из kind-блока
  diagram (список legacy-ключей в коде шире названных в решении: добавлены ключи таблиц и
  сетки); кап 100 для percent — в `ChartPresentation.FromProperties`. C#-класса
  `PresentationModuleParser` больше нет: блоки `presentation` и `chrome` на модуле разбирает
  F#-функция `parseChartChrome`, презентации — `parsePresentationBlock` (`UnitFragment.fs`).
  Форм `include chrome` и `include presentation` в парсере не найдено — импорт презентаций
  идёт через `ImportKind.Presentations`.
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
    Именованные пресеты живут в `.dashpresentation` и регистрируются в library spec-модуле
    (`!include "presentations/*.dashpresentation"`); каждый файл регистрирует preset по
    `@presentation <id>` (как `@diagram` для diagrams). Подключение на diagram module —
    `chrome { use … }`: `chrome` на уровне diagram module — синоним chart `presentation` (не
    путать с `card chrome` для `bound_filters`). Алиасы: `chrome … end chrome` — chart chrome
    block; `include chrome "file"` = `include presentation "file"`; `include presentation
    "file"` — deprecated, парсится как раньше. Порядок merge для итогового chart chrome на
    карточке: library preset (chrome use / presentation use) → inline overrides в
    chrome/presentation block (diagram module или card) → legacy keys в diagram kind block
    (deprecated) → host defaults (percent cap 100 при `scale_value=percent`). Card override
    `card override for <diagram_id> presentation …` — по-прежнему поверх diagram module chrome.
    На `card` блок по-прежнему `presentation` (`presentation/card/transform-diagramlibrary`);
    `chrome` на card — только card shell (`bound_filters`, extension blocks).
    `SpecLibraryComposer` загружает module chart chrome presets до module diagram definitions.
  trade_off: >-
    На время миграции у одного подключения остаются два имени — `chrome` и deprecated
    `include presentation`; миграция diagram modules выполняется вручную.

alternatives: []

invariants:
  - id: chart-chrome.presets-in-presentation-modules
    rule: >-
      Именованные пресеты chart chrome объявляются в `.dashpresentation` по `@presentation <id>`
      и регистрируются в library spec-модуле.
    enforcement: manual
  - id: chart-chrome.connect-via-chrome-use
    rule: >-
      На diagram module chart chrome подключается блоком `chrome { use … }`; `chrome` там —
      синоним chart `presentation`; `include presentation` deprecated, но парсится как раньше.
    enforcement: manual
  - id: chart-chrome.merge-order
    rule: >-
      Merge: library preset → inline overrides блока chrome / presentation → legacy keys в
      diagram kind block → host defaults.
    enforcement: test
  - id: chart-chrome.card-level-block-is-presentation
    rule: >-
      На `card` блок называется `presentation`; `chrome` на card — только card shell
      (`bound_filters`, extension blocks); card override поверх diagram module chrome.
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
  - target: language/document/file-includes-and-stdlib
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

## Именованные пресеты — в `.dashpresentation`

```text
@presentation bar_utilization_percent

include presentation "bar-horizontal-320.dashpresentation"

color_mode = single
default = "#60a5fa"
scale_value = percent
y_max = 100
```

Регистрация в library spec-модуля:

```text
!include "presentations/*.dashpresentation"
```

Каждый файл регистрирует preset по `@presentation <id>` (как `@diagram` для diagrams).

## Подключение на diagram module — `chrome { use … }`

```text
@diagram demo_stakeholder_utilization_bar

chrome
  use bar_utilization_percent
end chrome

bar
  category = app_name
  value = utilization_pct
end bar
```

`chrome` на уровне **diagram module** — синоним chart `presentation` (не путать с
`card chrome` для `bound_filters`).

Алиасы:

| Синтаксис | Значение |
|-----------|----------|
| `chrome … end chrome` | chart chrome block |
| `include chrome "file"` | `include presentation "file"` |
| `include presentation "file"` | **deprecated**, парсится как раньше |

## Порядок merge (runtime)

Для итогового chart chrome на карточке:

```text
library preset (chrome use / presentation use)
  → inline overrides в chrome/presentation block (diagram module или card)
  → legacy keys в diagram kind block (deprecated)
  → host defaults (percent cap 100 при scale_value=percent)
```

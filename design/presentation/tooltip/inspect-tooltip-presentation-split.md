---
type: ADR
schema_version: 2
title: "Tooltip as entity (content only)"
description: >-
  Tooltip — отдельная сущность только с содержанием (`variables` + строка `tooltip`); способ
  показа (list / inline / kv) задаётся слоями `inspect` и `show`, а не tooltip.
status: accepted
implementation: >-
  Реализовано в F#: `@tooltip` разбирает `UnitProjector.parseTooltipInlineBody`, блок `inspect`
  (`use` / `label` / `as` / `split`) — `InspectPresentationParser.parse`; старые свойства
  heatmap (`tooltip`, `tooltip_time`, `tooltip_format`, `tooltip_split`, `tooltip_as`)
  запрещены (`DiagramParser.bannedTooltipPropertyKeys`). C#-класса `TooltipModuleParser`
  больше нет, `FormatCellTooltip` удалён. `SpecResolveExporter` по-прежнему выгружает ключи
  `tooltip_format` и `tooltip_split` — производно от разрешённой презентации. Теста на запрет
  старых ключей не найдено.
language: ru-RU
tags: [dashspec, adr, presentation]

dod:
  domain: presentation
  object: tooltip
  decision: inspect-tooltip-presentation-split

boundaries:
  why: >-
    Tooltip смешивал что (колонки, склейка) и как (`tooltip_format` / `tooltip_split` / label в
    том же heatmap-блоке). Разделение: tooltip решает содержание; способ показа (список,
    inline, kv, …) — другой слой. Дух именования: в `variables` слоты называешь как удобно;
    строка подставляет `{слоты}`.
  when: >-
    Применяется к содержанию tooltip (`@tooltip`) и к способу показа при inspect / select
    (`inspect`, `show`). Не входит: `format` / `split` / `label` на tooltip entity; EBNF и
    настраиваемые маркеры `{ }`; expressions в строке; tooltip не решает table vs list.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Diagram/**
      - src/DashSpec.Modeling.Parse/Document/UnitProjector.fs
      - src/DashSpec.Modeling.Parse/BlockSyntax.fs
      - src/DashSpec.Execution.Runtime/MatrixPresentation.cs
      - src/DashSpec.Surface.Blazor/Services/Presentation/CardSelectionPresenter.cs
      - tests/DashSpec.Core.Tests/UnitBridgeHeaderTests.cs
      - tests/DashSpec.Core.Tests/DashboardParseTests.cs
    exclude: []

decision:
  what: >-
    Три слоя: measure — что на осях / в ячейке (`heatmap` → `x` `y` `value`); tooltip — что
    показать при inspect / select (`@tooltip` → `variables` + `tooltip = "…"`); present / act —
    как показать + действия (`inspect`, `on click { show below as list … }`). Tooltip не задаёт
    list / inline / table — это делают present-эффекты и inspect chrome. Tooltip = только
    content: `variables` — слот → SQL column, имена авторские; `tooltip` — interpolated string
    → текст (или `null`, если пусто); shorthand `source = peak_apps` ≡ один слот +
    `tooltip = "{value}"`. На `@tooltip` нет `format`, `split`, `label`. `{unknown}` → ошибка;
    SELECT = RHS использованных слотов; пустой render → нет inspect payload. Как показать —
    `inspect` (hover / popover: `use tooltip`, опционально `label`, `as list|inline`, `split`)
    или `show below as …` (sticky detail: уже есть `list` / `plain` / `kv` —
    `presentation/card-click/bounded-interactions`; `split` — сюда же, если source = tooltip).
    Default при `use tooltip` без `as`: Host может взять `list`, если в show / inspect задан
    `split`, иначе `inline`; канон — явный `as` предпочтительнее. Merge: diagram `inspect` →
    card `inspect` override. Breaking change без legacy: heatmap `tooltip` / `tooltip_time` /
    `tooltip_format` / `tooltip_split` / `as` на tooltip-колонке убираются сразу — parse error,
    без synthesizer и без transitional release; спеки мигрируют в том же ship (единственный
    потребитель — demo). Pipeline: parse `@tooltip` (content) + `inspect` / `show`
    (presentation) → resolve → SELECT → render string per cell → Host применяет present-правила
    к raw text; Core-магия `FormatCellTooltip` (time + перевод строки) убирается.
  trade_off: >-
    Смена без переходного релиза: старые свойства heatmap сразу стали ошибкой разбора, и
    единственный потребитель (demo) мигрировал в том же ship.

alternatives: []

invariants:
  - id: tooltip.content-only
    rule: >-
      `@tooltip` содержит только `variables` и строку `tooltip`; `format`, `split`, `label` на
      tooltip entity нет.
    enforcement: test
  - id: tooltip.unknown-slot-is-error
    rule: >-
      `{unknown}` в строке tooltip — ошибка; SELECT состоит из RHS использованных слотов;
      пустой render не создаёт inspect payload.
    enforcement: manual
  - id: tooltip.how-to-show-lives-in-inspect-or-show
    rule: >-
      List / inline / table задаёт `inspect` или `show`; tooltip этого не решает.
    enforcement: manual
  - id: tooltip.default-list-when-split
    rule: >-
      При `use tooltip` без `as` Host берёт `list`, если в show / inspect задан `split`, иначе
      `inline`; явный `as` предпочтительнее.
    enforcement: test
  - id: tooltip.legacy-heatmap-props-are-parse-error
    rule: >-
      Heatmap `tooltip`, `tooltip_time`, `tooltip_format`, `tooltip_split` и `as` на
      tooltip-колонке — parse error; synthesizer и transitional release нет.
    enforcement: manual
  - id: tooltip.card-inspect-overrides-diagram
    rule: >-
      `inspect` диаграммы переопределяется `inspect` карточки.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/diagram/column-as
    kind: complements
  - target: presentation/card/transform-diagramlibrary
    kind: complements
  - target: host/host/presentation-layering
    kind: complements
  - target: language/document/file-includes-and-stdlib
    kind: complements
  - target: presentation/card-click/bounded-interactions
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/UnitProjector.fs
        member: parseTooltipInlineBody
      role: enforces
      invariants:
        - tooltip.content-only
        - tooltip.unknown-slot-is-error
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/UnitProjector.fs
        member: TooltipDefinition
      role: subject
      invariants: [tooltip.content-only]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Diagram/InspectPresentationParser.fs
        member: InspectPresentationParser.parse
      role: enforces
      invariants:
        - tooltip.how-to-show-lives-in-inspect-or-show
        - tooltip.default-list-when-split
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Diagram/InspectPresentationParser.fs
        member: InspectPresentationParser.merge
      role: enforces
      invariants: [tooltip.card-inspect-overrides-diagram]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Diagram/DiagramTypes.fs
        member: InspectPresentation
      role: subject
      invariants: [tooltip.how-to-show-lives-in-inspect-or-show]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Diagram/DiagramParser.fs
        member: bannedTooltipPropertyKeys
      role: enforces
      invariants: [tooltip.legacy-heatmap-props-are-parse-error]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/MatrixPresentation.cs
        member: MatrixPresentation
      role: enforces
      invariants: [tooltip.default-list-when-split]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Services/Presentation/CardSelectionPresenter.cs
        member: CardSelectionPresenter
      role: enforces
      invariants: [tooltip.how-to-show-lives-in-inspect-or-show]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/UnitBridgeHeaderTests.cs
        member: Tooltip_unit_from_the_demo_parses
      role: enforces
      invariants: [tooltip.content-only]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DashboardParseTests.cs
        member: MatrixPresentation_defaults_tooltip_format_to_list_when_inspect_has_split
      role: enforces
      invariants: [tooltip.default-list-when-split]
---

## Три слоя

| Слой | Отвечает на | Примеры |
|------|-------------|---------|
| **Measure** | что на осях / в ячейке | `heatmap` → `x` `y` `value` |
| **Tooltip** | **что** показать при inspect/select | `@tooltip` → `variables` + `tooltip = "…"` |
| **Present / act** | **как** показать + действия | `inspect` · `on click { show below as list … }` |

Tooltip **не** задаёт list/inline/table. Это делают present-эффекты / inspect chrome.

## Синтаксис

### `@tooltip` — только content

```text
@tooltip peak_hosts

variables
  peak_time = peak_bucket_hhmm
  hosts = peak_users_by_host
end variables

tooltip = "{peak_time}\n{hosts}"
```

| Поле | Смысл |
|------|--------|
| `variables` | слот → SQL column; имена — авторские |
| `tooltip` | interpolated string → текст (или `null`, если пусто) |

Shorthand: `source = peak_apps` ≡ один слот + `tooltip = "{value}"`.

### `inspect` / `show` — как показать

```text
inspect
  use tooltip peak_hosts
  label = "Одновременно в пике"
  as list
  split = "; "
end inspect
```

Или только через click (без hover chrome):

```text
on click
  show below as list from tooltip split "; "
end click
```

| Где | Что |
|-----|-----|
| `inspect` | hover/popover: `use tooltip`, опционально `label`, `as list\|inline`, `split` |
| `show below as …` | sticky detail: уже есть `list` / `plain` / `kv` (`presentation/card-click/bounded-interactions`); `split` — сюда же, если source = tooltip |

### Wiring (diagram)

```text
@diagram demo_peak_concurrent_heatmap

include tooltip "../../tooltips/peak-hosts.dashtooltip"

heatmap
  x = usage_date
  y = app_name
  value = peak_concurrent_proxy
end heatmap

inspect
  use tooltip peak_hosts
  label = "Одновременно в пике"
  as list
  split = "; "
end inspect
```

Регистрация tooltip: `!include "*.dashtooltip"` · `include tooltip` · inline в module.

## Pipeline

Parse `@tooltip` (content) + `inspect`/`show` (presentation) → resolve → SELECT → render string
per cell → Host применяет **present**-правила к raw text.

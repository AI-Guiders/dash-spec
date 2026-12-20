---
type: ADR
schema_version: 2
title: "Tooltip as entity (content only)"
description: >-
  Tooltip — отдельная сущность только с содержанием (`variables` + строка `tooltip`); способ
  показа (list / inline / kv) задаётся слоями `inspect` и `show`, а не tooltip.
status: accepted
implementation: >-
  Реализовано в F#: тултип разбирает `TooltipProjector` (`UnitProjector.fs`: юнит `module tooltip
  <id>`, inline `tooltip <id>` в карточке и модуле диаграммы; `parseTooltipInlineBody`), блок
  `inspect` (`use` / `label` / `as` / `split`) — `InspectPresentationParser.parse`, слияние —
  `InspectPresentationParser.merge`; C#-класса `TooltipModuleParser` и `FormatCellTooltip` нет.
  Корень `@tooltip`, `!include "*.dashtooltip"` и `include tooltip` удалены: тултипы импортируются
  как юниты. `SpecResolveExporter` по-прежнему выгружает ключи `tooltip_format` и `tooltip_split` —
  производно от разрешённой презентации. Запрета старых свойств heatmap в коде нет: набор
  `bannedTooltipPropertyKeys` в `DiagramParser` объявлен, но не применяется (проверка
  `rejectLegacyTooltipProperties` снята коммитом f8078dc0) — см. абзац «Изменено по коду» в теле.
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
      - src/DashSpec.Modeling.Parse/PropertyBlockParser.fs
      - src/DashSpec.Modeling.Parse/Import/UnitFragment.fs
      - tests/DashSpec.Core.Tests/UnitBridgeHeaderTests.cs
      - tests/DashSpec.Core.Tests/DashboardParseTests.cs
    exclude: []

decision:
  what: >-
    Три слоя: measure — что на осях / в ячейке (`heatmap` → `x` `y` `value`); tooltip — что
    показать при inspect / select (юнит `module tooltip <id>` или inline `tooltip <id>` →
    `variables` + `tooltip = "…"`); present / act —
    как показать + действия (`inspect`, `on click { show below as list … }`). Tooltip не задаёт
    list / inline / table — это делают present-эффекты и inspect chrome. Tooltip = только
    content: `variables` — слот → SQL column, имена авторские; `tooltip` — interpolated string
    → текст (отсутствующая строка при `variables` — ошибка разбора, не `null`); shorthand
    `source = peak_apps` ≡ один слот + `tooltip = "{value}"`. На тултипе нет `format`, `split`,
    `label`. `{unknown}` → ошибка;
    SELECT = RHS использованных слотов; пустой render → нет inspect payload. Как показать —
    `inspect` (hover / popover: `use tooltip`, опционально `label`, `as list|inline`, `split`)
    или `show below as …` (sticky detail: уже есть `list` / `plain` / `kv` —
    `presentation/card-click/bounded-interactions`; `split` — сюда же, если source = tooltip).
    Default при `use tooltip` без `as`: Host может взять `list`, если в show / inspect задан
    `split`, иначе `inline`; канон — явный `as` предпочтительнее. Merge: diagram `inspect` →
    card `inspect` override. Старые свойства heatmap (`tooltip`, `tooltip_time`, `tooltip_format`,
    `tooltip_split`) в коде не запрещены и никем не читаются — heatmap принимает свойства
    расширения; synthesizer и transitional release нет (см. абзац «Изменено по коду» в теле).
    Pipeline: parse тултипа (content) + `inspect` / `show`
    (presentation) → resolve → SELECT → render string per cell → Host применяет present-правила
    к raw text; Core-магия `FormatCellTooltip` (time + перевод строки) убрана.
  trade_off: >-
    Смена без переходного релиза: старые свойства heatmap сразу стали ошибкой разбора, и
    единственный потребитель (demo) мигрировал в том же ship.

alternatives: []

invariants:
  - id: tooltip.content-only
    rule: >-
      Тултип (юнит `module tooltip <id>` или inline `tooltip <id>`) содержит только `variables` (или
      `source`) и строку `tooltip`; `format`, `split`, `label` на tooltip entity нет.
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
  - id: tooltip.legacy-heatmap-props-are-not-read
    rule: >-
      Старые свойства heatmap (`tooltip`, `tooltip_time`, `tooltip_format`, `tooltip_split`) никем
      не читаются: heatmap принимает свойства расширения, ключ с суффиксом `_as` (`tooltip_as`)
      отклоняется как неизвестное свойство; synthesizer и transitional release нет.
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
        file: src/DashSpec.Modeling.Parse/PropertyBlockParser.fs
        member: projectPropertiesFromAst
      role: exception
      invariants: [tooltip.legacy-heatmap-props-are-not-read]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/UnitProjector.fs
        member: validatePlaceholders
      role: enforces
      invariants: [tooltip.unknown-slot-is-error]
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

Примеры ниже — в синтаксисе на момент решения; действующая форма — см.
`language/syntax/single-unit-file-type`. Сейчас: корень `@tooltip <id>` — юнит `module tooltip <id>`
(`samples/demo/tooltips/peak-apps.ds`), внутри карточки или модуля диаграммы — inline `tooltip <id>`;
`!include "*.dashtooltip"` и `include tooltip` удалены — тултипы импортируются как юниты
(`from <Namespace> import { tooltips }`, `samples/demo/demo-soak.ds`).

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

**Изменено по коду (отдельного решения нет).** Было: heatmap `tooltip` / `tooltip_time` /
`tooltip_format` / `tooltip_split` / `as` на tooltip-колонке убираются сразу — parse error; строка
`tooltip` — текст или `null`, если пусто. Стало: парсер старые свойства не запрещает — набор
`bannedTooltipPropertyKeys` в `DiagramParser.fs` объявлен, но не применяется (проверка
`rejectLegacyTooltipProperties` снята коммитом f8078dc0); heatmap принимает свойства расширения
(`AllowExtensionProperties = true` в `DiagramKindRegistry.fs`,
`PropertyBlockParser.projectPropertiesFromAst`), поэтому `tooltip`, `tooltip_time`, `tooltip_format`,
`tooltip_split` читаются как свойства расширения и никем не используются, а ключ с суффиксом `_as`
(`tooltip_as`) отклоняется как неизвестное свойство; synthesizer и transitional release нет. Тултип
без строки `tooltip = "…"` при `variables` — ошибка разбора (`TooltipProjector.projectFromMembers`),
а не `null`.

## Pipeline

Parse `@tooltip` (content) + `inspect`/`show` (presentation) → resolve → SELECT → render string
per cell → Host применяет **present**-правила к raw text.

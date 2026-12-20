---
type: ADR
schema_version: 2
title: "Rich text — Creole-subset (не PlantUML engine)"
description: >-
  Акцент в статическом тексте spec (заголовок карточки, подписи осей, legend) оформляется
  собственным лёгким подмножеством Creole: текст HTML-кодируется целиком, поверх добавляются
  только безопасные inline-теги, сырой HTML запрещён.
status: accepted
implementation: >-
  Реализовано: `CreoleSubset.ToHtml` (`src/DashSpec.Execution.Runtime/CreoleSubset.cs`) рендерит
  компонент `RichTextView` (`DashSpec.Presentation`) — и только он. Сверх таблицы синтаксиса
  поддержана запись `` `code` `` для `<code>`; содержимое `<color:…>` / `<back:…>` обрабатывается
  рекурсивно (внутри работают `**`, `//` и т. п.); неизвестный цвет оставляет тег закодированным
  текстом. Whitelist имён цветов — black, white, blue, red, green, orange, gray, grey, silver,
  yellow (все переводятся в hex). `RichTextView` стоит в заголовке карточки и в подписях min/max
  легенды матрицы (`DashboardCardView.razor`), а также в сообщении об отсутствии данных у
  карточных компонентов матрицы и Radzen. Подписи осей из `*_as` через `CreoleSubset` не проходят —
  эта часть решения не внедрена. Тест `CreoleSubset_to_html` (`DashboardParseTests.cs`) покрывает
  кодирование, `**`, `//` и `<color:blue>` → hex; отклонение сырого HTML и невалидного цвета
  тестами не покрыто.
language: ru-RU
tags: [dashspec, adr, language]

dod:
  domain: language
  object: rich-text
  decision: creole-subset

boundaries:
  why: >-
    PlantUML использует встроенный Creole для подписей, но движок — Java, вывод в SVG
    (`Sheet` / `Stripe`), без standalone-библиотеки; полная совместимость потребовала бы
    `plantuml.jar` или портирования половины PlantUML. В DashSpec уже есть PlantUML-подобный
    `as "Label"`. Дизайнерам иногда нужен акцент в статическом тексте spec: заголовок карточки,
    подписи осей, legend — без разметки в данных SQL.
  when: >-
    Применяется к статическим полям spec из whitelist: заголовок карточки,
    `legend { min max title }`, `diagram … as "…"` (`*_as`). Не парсится: значения осей и
    tooltip из SQL, `peak_apps`, числа в ячейках — только `LabelFormat`. Ограничения (v0.3):
    без списков `*`, без иконок `<&code>`, без прочего Markdown (кроме записи `` `code` ``);
    inline-разметка вкладывается только внутрь `<color:…>` / `<back:…>`.
  where:
    include:
      - src/DashSpec.Execution.Runtime/CreoleSubset.cs
      - src/DashSpec.Presentation/Components/RichTextView.razor
      - src/DashSpec.Execution.Runtime/MatrixPresentation.cs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardCardView.razor
      - tests/DashSpec.Core.Tests/DashboardParseTests.cs
    exclude: []

decision:
  what: >-
    Свой лёгкий парсер `CreoleSubset.ToHtml` — не PlantUML Creole 1:1: HTML-encode всего текста,
    затем безопасные inline-теги: `**bold**` → `<strong>`, `//italics//` → `<em>`,
    `""mono""` → `<code>`, `` `code` `` → `<code>`, `__underline__` → `<u>`, `--strike--` → `<s>`,
    `<color:blue>…</color>` → `<span style="color:…">`, `<back:orange>…</back>` →
    `<span style="background:…">` (содержимое цветового тега обрабатывается рекурсивно). Цвет —
    `#rgb` / `#rrggbb` или whitelist имён (`blue`, `red`, `green`, `orange`, `gray`, `grey`,
    `black`, `white`, `silver`, `yellow`); сырой HTML из spec запрещён. Host: компонент
    `RichTextView` рендерит `MarkupString` из `CreoleSubset.ToHtml` — в заголовке карточки,
    legend heatmap, подписях осей из `*_as`. Плейсхолдеры `{min}` / `{max}` в legend
    подставляются до Creole.
  trade_off: >-
    Свой парсер вместо готового движка: поддерживаются только перечисленные inline-конструкции;
    новые конструкции Creole — расширение `CreoleSubset` и тесты, не registry.

alternatives:
  - id: plantuml-creole-engine
    option: PlantUML Creole engine.
    why: Java, SVG pipeline, нет NuGet.
  - id: markdown-markdig
    option: Markdown (Markdig).
    why: Другой синтаксис; сохраняется PlantUML-метафора с `as`.
  - id: creole-on-db-tooltip
    option: Creole на tooltip из БД.
    why: Это данные, не spec; остаётся `tooltip_format = list`.
  - id: full-plantuml-html-creole
    option: Полный HTML Creole PlantUML.
    why: XSS, сложность.

invariants:
  - id: creole.encode-then-safe-inline-tags
    rule: >-
      Весь текст HTML-кодируется, затем добавляются только безопасные inline-теги.
    enforcement: test
  - id: creole.raw-html-forbidden
    rule: >-
      Сырой HTML из spec запрещён и не попадает в разметку.
    enforcement: manual
  - id: creole.color-whitelist
    rule: >-
      Цвет — только `#rgb` / `#rrggbb` или имя из whitelist (`black`, `white`, `blue`, `red`,
      `green`, `orange`, `gray`, `grey`, `silver`, `yellow`).
    enforcement: manual
  - id: creole.only-whitelisted-static-fields
    rule: >-
      Creole парсится только в статических полях spec (заголовок карточки, legend, `*_as`);
      данные из SQL и числа в ячейках проходят только через `LabelFormat`.
    enforcement: manual
  - id: creole.legend-placeholders-before-creole
    rule: >-
      Плейсхолдеры `{min}` / `{max}` в legend подставляются до Creole.
    enforcement: manual
  - id: creole.new-constructs-extend-creoleset-with-tests
    rule: >-
      Новые конструкции Creole добавляются расширением `CreoleSubset` с тестами, не через
      registry.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/diagram/column-as
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/CreoleSubset.cs
        member: CreoleSubset.ToHtml
      role: enforces
      invariants:
        - creole.encode-then-safe-inline-tags
        - creole.raw-html-forbidden
        - creole.color-whitelist
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/MatrixPresentation.cs
        member: MatrixPresentation.FormatLegendTemplate
      role: enforces
      invariants: [creole.legend-placeholders-before-creole]
    - anchor:
        family: code
        file: src/DashSpec.Presentation/Components/RichTextView.razor
        member: RichTextView
      role: subject
      invariants: [creole.only-whitelisted-static-fields]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardCardView.razor
        member: DashboardCardView
      role: subject
      invariants: [creole.only-whitelisted-static-fields]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/DashboardParseTests.cs
        member: CreoleSubset_to_html
      role: enforces
      invariants: [creole.encode-then-safe-inline-tags]
---

**Не внедрено:** разметка Creole в подписях осей `*_as` и в заголовке легенды; через `CreoleSubset` идут только подписи минимума и максимума легенды и статические поля карточки.

## Синтаксис

| Синтаксис | HTML |
|-----------|------|
| `**bold**` | `<strong>` |
| `//italics//` | `<em>` |
| `""mono""` | `<code>` |
| `__underline__` | `<u>` |
| `--strike--` | `<s>` |
| `` `code` `` | `<code>` |
| `<color:blue>…</color>` | `<span style="color:…">` |
| `<back:orange>…</back>` | `<span style="background:…">` |

Цвет: `#rgb` / `#rrggbb` или whitelist имён (black, white, blue, red, green, orange, gray, grey,
silver, yellow — в коде переводятся в hex). Сырой HTML из spec **запрещён**: текст кодируется
целиком, неизвестный цвет оставляет тег закодированным текстом.

## Whitelist полей (где парсится Creole)

| Поле | Пример |
|------|--------|
| `card id as "…"` title | `№2 **Peak apps** per user` |
| `legend { min max title }` | `max = "макс. **{max}**"` |
| `diagram … as "…"` (`*_as`) | `value = x as "//Разных// ПО"` |

Сейчас: `CreoleSubset.ToHtml` вызывает только `RichTextView`; компонент стоит в заголовке карточки
и в подписях min/max легенды матрицы (`DashboardCardView.razor`), а также в сообщении об
отсутствии данных у карточных компонентов матрицы и Radzen. Подписи осей из `*_as` через
`CreoleSubset` не проходят — эта часть решения не внедрена.

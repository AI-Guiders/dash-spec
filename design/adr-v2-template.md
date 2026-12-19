---
type: Template
title: "Шаблон архитектурного решения ADR v2 (DOD)"
description: "Шаблон DashSpec для решений OKF с адресацией Domain/Object/Decision и структурированными границами, решением, альтернативами и инвариантами."
tags: [template, adr, dod, dashspec]
language: ru-RU
---
# Шаблон архитектурного решения ADR v2 (DOD)

Один файл — одно решение. Адрес документа — `design/<domain>/<object>/<decision>.md`;
`domain`, `object` и `decision` совпадают со значениями в `dod`.
`domain` — область, к которой относится изменение: одна из семи областей, названных по главам
`docs/ARCHITECTURE_RU.md` (`language`, `compiler`, `data`, `presentation`, `plugins`, `host`,
`quality`). `object` — объект кода, который меняется из-за решения, названный как в коде.
Это адреса решений (DOD); словарь команд (DOI: Domain / Object / Intent) к ним не применяется.
Поля `id` / `aliases` не добавляются, старые числовые имена не используются.

```yaml
---
type: ADR
schema_version: 2
title: "<краткий заголовок решения>"
description: >-
  <Одно предложение: что решено и для чего.>
status: draft # draft | accepted | superseded | deprecated
language: ru-RU # BCP-47 locale
tags: [dashspec, adr, <domain>]

dod:
  domain: <domain>
  object: <object>
  decision: <decision-slug>

boundaries:
  why: >-
    <Какая проблема и какие ограничения привели к решению.>
  when: >-
    <Когда применяется решение; условия, при которых оно не применяется.>
  where:
    include: [src/<area>/**]
    exclude: [src/<area>/Migrations/**]

decision:
  what: >-
    <Однозначное решение.>
  trade_off: >-
    <Принятый компромисс и его цена.>

alternatives:
  - id: <semantic-alternative-id>
    option: <Рассмотренный вариант>
    why: >-
      <Почему этот вариант не выбран.>

invariants:
  - id: <semantic-invariant-id>
    rule: >-
      <Проверяемое правило.>
    enforcement: test # manual | linter | static-analysis | test

supersedes: []
superseded_by: []
depends_on: []
implementation_after: [] # DOD/OKF ADRs whose implementation must precede this one
related:
  - target: <DOD concept id or OKF Concept ID, without .md>
    kind: constrains # constrains | extends | complements | alternative-to

code_correspondence:
  anchors:
    - anchor:
        family: code # code | xml | navigation
        file: src/<area>/<file>
        member: <type-or-member>
      role: enforces # enforces | subject | exception
      invariants: [<semantic-invariant-id>]
---
```

## Правила заполнения

- Все адреса и ссылки используют `Domain/Object/Decision` или OKF Concept ID — не порядковые номера.
- `implementation_after` перечисляет DOD/OKF ADR, реализация которых должна предшествовать реализации текущего ADR. Это порядок внедрения, не техническая зависимость (`depends_on`); цепочки должны быть ацикличны.
- `status` описывает жизненный цикл решения. Если нужно указать состояние реализации,
  используй отдельное поле `implementation`; не кодируй реализацию в `status`.
- Длинные YAML-значения пиши folded-блоком `>-` и переноси строки примерно по 90–100 знаков.
- Идентификаторы альтернатив и инвариантов должны описывать смысл, а не порядковый номер.
- `code_correspondence` указывает места, которые исполняют решение или проверяют его;
  не добавляй фиктивные якоря, если соответствующего кода или теста нет.
- Структурированное решение не дублируй прозой в теле. Добавляй Markdown ниже шапки
  только для материала, который нельзя выразить этими полями (например, диаграммы или примеры).
- Историю изменения и дату решения даёт git; не добавляй дату ради дублирования `git log`.

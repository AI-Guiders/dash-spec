---
type: Note
title: "Visual Tree — контракт ролей между спекой и стеком (сверка с каноном)"
status: "draft"
date: 2026-11-03
tags: [dashspec, note, render-stack, layout, filters]
language: ru
relates:
  - presentation/render-stack/stack-choice-and-theme-token
  - presentation/layout/assembled-slot-plane
  - plugins/viz/vertical-viz-plugins
  - presentation/filter/widget-plugins
---

# DASHSPEC-NOTE-visual-tree-role-contract

Черновик модели, нарисованный оператором 2026-11-03 в разборе «чья это шкура» (кейс: flatpickr-календарь фильтров, невидимые опции комбобокса на navy). NOTE отвечает на вопрос «существует ли Visual Tree как артефакт» сверкой с каноном; из неё потом собирается ADR-поправка к [presentation/render-stack/stack-choice-and-theme-token](presentation/render-stack/stack-choice-and-theme-token.md) (его Open #5).

## 1. Ответ: дерево существует — это канон, а не новая архитектура

Модель оператора `DashSpec → VisualTree → RenderStack → Web Page` **ложится на принятый канон почти буква в букву**:

| Уровень модели | Канон | Где |
|---|---|---|
| DashSpec | документ + wiring-граф: семантика, намерение | [data/dataflow/unified-graph-flow-and-routing](data/dataflow/unified-graph-flow-and-routing.md) |
| **VisualTree** | **`SlotPlane` — собранная слотовая плоскость, SSOT визуальной композиции**; «дерево несёт намерение (что: семьи, слоты, виджеты, тема-токен)» | [presentation/layout/assembled-slot-plane](presentation/layout/assembled-slot-plane.md), `slot-plane.assembled-once-per-revision`; [presentation/render-stack/stack-choice-and-theme-token](presentation/render-stack/stack-choice-and-theme-token.md), `decision` |
| RenderStack | «стек решает всё визуальное»: компоненты, CSS, хром, тема своим пониманием слова | [presentation/render-stack/stack-choice-and-theme-token](presentation/render-stack/stack-choice-and-theme-token.md), `render-stack.stack-owns-visual`, `render-stack.theme-is-token` |
| Web Page | один язык стека-хозяина, гости изолированы в слотах | [presentation/render-stack/stack-choice-and-theme-token](presentation/render-stack/stack-choice-and-theme-token.md), `render-stack.one-owner-per-surface` |

Цитата-якорь (оператор, 2026-10-22, [presentation/render-stack/stack-choice-and-theme-token](presentation/render-stack/stack-choice-and-theme-token.md), `boundaries.why`): *«хост даёт дерево, рендер целиком решает, как и что рендерить. В дереве уже есть тип семьи»* — постановка старше этой записки на две недели; NOTE её **проясняет, не придумывает**.

## 2. Артефакт дерева сегодня — из чего собран (фрагменты, не один файл)

1. **`SlotPlane`** ([presentation/layout/assembled-slot-plane](presentation/layout/assembled-slot-plane.md), `slot-plane.assembled-once-per-revision`): собирается один раз на bootstrap (`SlotPlaneBuilder`), несёт структуру — слоты, доски по маршрутам, эффективные раскладки per viewport-класс; «плоскость — структура, а не контейнер сущностей», жильцы — узлы графа документа как есть.
2. **Семейные payload'и** (`CardRenderResult`): `Chart` / `Matrix` / `Table` / `Gantt` / `Number` — семантические данные семьи, ноль визуалии; рендерер стека интерпретирует.
3. **Виджет-роли фильтров**: `widget = combobox | day | chips | range` в спеке (`FilterParser`) — роль названа словом на уровне дерева.

Оператору на полях (2026-11-03): «фрагменты» выше — не про незавершённость. `SlotPlane` собирается **один раз на bootstrap** (`ReportSpecBootstrap` → `SlotPlaneBuilder.Build`) и дальше **неизменна при рендере** — сессия накладывает выбор поверх, плоскость не трогается ([presentation/layout/assembled-slot-plane](presentation/layout/assembled-slot-plane.md), `slot-plane.session-is-overlay`). «Фрагменты» — про то, что модель оператора «VisualTree» ложится на **три разных артефакта** (плоскость + payload'и семей + виджет-роли фильтров), а не один файл-дерево.

**Один артефакт — уже он.** Возражение оператора (2026-11-03): «система выкатывает стеку всё, что ему нужно — расчёты, размеры, вложенность, кто какие функции несёт → стек выбирает компонент → страница; мы для этого и выносили сборку на компилятор, чтобы рендер не считал». Ответ: так и устроено, и **один артефакт уже есть — сама плоскость**. Со стековой точки зрения это не «три фрагмента», а одно дерево: плоскость несёт структуру и вложенность, жильцы-узлы несут семантику (семья/kind/виджет-роль читаются стеком с жильца). Ноль расчётов раскладки на рендере — инвариант [presentation/layout/assembled-slot-plane](presentation/layout/assembled-slot-plane.md), `slot-plane.assembled-once-per-revision`.

Единственное, что **принципиально не прекомпилируется** — семейные данные: payload'и зависят от значений фильтров рантайма (запрос в БД на каждое изменение), это данные, не раскладка; «рендер не считает» относилось к расчётам структуры, и они вынесены.

Остаётся единственный реальный зазор между «один артефакт» и моделью: функции роли жильца сегодня **выводятся стеком из внутренностей узла** (семья/kind/виджет), а не декларированы на нём явно. Превратить вывод в чтение явного контракта — и есть ADR-поправка (п. ниже).

Дырка против модели оператора одна, но она именно та: **роль не несёт контракта функций** («date-input обязан уметь culture-парсинг») — роль это слово, а реализация у фильтров жёсткая (оба стека рендерят компоненты Filter.Builtins, маппинга роль→реализация на стек нет). Это в точности **Open #5 [presentation/render-stack/stack-choice-and-theme-token](presentation/render-stack/stack-choice-and-theme-token.md)**: «граница filter-плагин vs стек: что несёт плагин (семантика, bind-контракт, тексты) и что стек (компоненты, CSS)».

## 3. Аудит кода против модели (2026-11-03)

| Кусок | По модели | Сейчас | Вердикт |
|---|---|---|---|
| RadzenCardViz / Chart / DataGrid / RadialGauge | стек исполняет и красит | так | ✅ |
| rviz/css viz-плагинов | skin уровня стека (плагин = член семьи стека) | так | ✅ |
| Фильтрный css (`toolbar-chrome`, `card-filter-chrome`) | нейтральная структура: **0** стековых переменных, **0** цветов (grep) | красится каскадом | ✅ образец |
| Фикс комбобокса (`color: inherit` + currentColor) | разметка нейтральна, красит стек через каскад | случайно образцовый | ✅ |
| `flatpickr.min.css` в плагине | чужой слой: стоковая светлая шкура | нарушение границы | ❌ |
| ECharts-guest css: 11 ссылок `--rz-*` | гость внутри семьи Radzen-стека | знает токены хозяина | ⚠ развилка (см. §4.3) |

## 4. Открытые вопросы (сузено после сверки)

1. ~~Существует ли VisualTree~~ — **решено** (§1–2): существует, `SlotPlane` + payload'и + виджет-роли; пробел — не существование, а **контракт функций роли**.
2. **Контракт ролей фильтров** (= Open #5 [presentation/render-stack/stack-choice-and-theme-token](presentation/render-stack/stack-choice-and-theme-token.md), наш кейс): роль `date-input` обязана уметь culture-парсинг — кто это декларирует (плагин) и кто связывает с реализацией (стек). Формулировка контракта → снятие вопроса.
3. **Токены гостей** — закрыто оператором (2026-11-03): гость семьи может знать токены хозяина. Смысл стека — единый CSS стека; CSS меняется по необходимости, гости потребляют его переменные. Нейтральный токен-контракт не нужен (и совпадает с Rejected «общая палитра-контракт» [presentation/render-stack/stack-choice-and-theme-token](presentation/render-stack/stack-choice-and-theme-token.md), alternative `shared-palette-contract`). Ссылки ECharts-guest на `--rz-*` — не отклонение, а потребление CSS семьи.
4. **Шкура flatpickr**: по модели — стеку (темы стека красят `.flatpickr-calendar`); плагину остаётся структурный css. Механика — после ADR по п.2.
5. SelfMade-стек: модель покрывает («другой набор компонентов»), миграция стандартная.

## 5. Порядок

NOTE → обсуждение оператором → ADR-поправка к [presentation/render-stack/stack-choice-and-theme-token](presentation/render-stack/stack-choice-and-theme-token.md) (закрывает его Open #5 контрактом ролей) → механика: шкура flatpickr в темы стека (п.4), опции комбобокса уже по канону (§3).

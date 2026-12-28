---
type: ADR
schema_version: 2
title: "Author navigation surface — `report` → `section` → `page` → `card` → `view` → `diagram`"
description: >-
  Навигационная поверхность автора — два не смешиваемых дерева: контент (report → section → page →
  card → view → diagram) и chrome/ввод (widgets); `section` — раздел отчёта, `page` — лист внутри
  раздела, а `widget` — только контрол взаимодействия.
status: accepted
implementation: >-
  Уточнение статуса оригинала: «grammar + composer: planned; Host: align incrementally». На момент
  переезда в коде есть: `section` (разбирается как блок вкладки — `ReportBodyParser`,
  `SectionParser`), вложенный `page` (`DocumentProjector`), `phase`, `goto tab | page | entry`,
  `focus <phase>`, слияние модулей `DashboardComposer.mergeSectionModules`, боковая навигация
  `DashboardSidebar`. Не найдены: блок `navigation { initial section = … }`, `presentation
  viewport`; правила анализатора (bind на необъявлённый фильтр и др.) в коде не проверялись — в
  `CardParser` есть только `validateCardFilterBinding`; `phase` по-прежнему разбирается
  (миграция `phase` → `page` не завершена). Фазы оригинала: P0 — решение, решение о composed view
  и author guide; P1 — composer: section/page + navigation, view slots; P2 — миграция демо,
  phase → page; P3 — portal soak, отказ от синтетической навигации вкладок.
language: ru-RU
tags: [dashspec, adr, report]

dod:
  domain: language
  object: report
  decision: author-navigation-surface

boundaries:
  why: >-
    Продукт изначально задумывался как декларативный отчёт в git → Host рисует то, что описано
    (`language/document/authoring-layers`). На практике авторы и агенты сталкиваются с другой
    моделью: `page` в DSL (`language/report/scale-pages-gates-and-suites`) — по факту раздел отчёта
    (№1, Сводка), а не «лист» внутри раздела; `tab` — одновременно вкладка soak, тип файла `@tab`,
    merge-модуль (`language/document/tab-modules`) и синтетическая вкладка в рантайме;
    `phase browse | detail` — отдельная ось, хотя по смыслу это листы внутри одного раздела;
    переключатели в UI используют один визуальный паттерн для разных уровней. Исполнитель, который
    уже знает, что хочет («отчёт → раздел → лист → KPI/график»), вынужден держать карту платформы.
    Это не задача автора — признак размытой навигационной поверхности.
  when: >-
    Применяется к авторской поверхности навигации отчёта и к её словам (`section`, `page`, `card`,
    `view`, `diagram`, `widget`). `section` в author DSL — навигация отчёта; не путать с `group` на
    сетке карточек. Слово «визуал» в разговоре — весь UI (toolbar, card, widgets); в грамматике
    отдельного keyword `visual` нет.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Document/ReportBodyParser.fs
      - src/DashSpec.Modeling.Parse/Document/SectionParser.fs
      - src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
      - src/DashSpec.Modeling.Parse/Document/DashboardComposer.fs
      - src/DashSpec.Modeling.Parse/Card/CardParser.fs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardSidebar.razor
    exclude: []

decision:
  what: >-
    Две плоскости, не смешивать. A. Дерево контента (данные → картинка): report → section → page →
    card → view → diagram. `report` — один сценарий в catalog entry (заголовок / смена entry);
    `section` — раздел отчёта (№1, №2, Сводка…), явный узел в composed tree; `page` — лист внутри
    раздела (browse / detail), явный узел в composed tree; `card` — плитка на layout-сетке (title,
    interior board, `on click`, `views`), ячейка сетки; `view` — один вывод данных на card (`data` +
    `diagram`: KPI, chart, table…), несколько — `diagram ref` / `views`, переключатель только если
    объявлен `views`; `diagram` — пресет kind + колонок (`@diagram`, `.dashdiagram`). B. Chrome /
    ввод (widgets): слоты toolbar, card-head, filter row — widget = `combobox`, `day`, `top`,
    `button`, `icon`…; Host рисует только объявленные widget-слоты, и они не входят в цепочку
    `view → diagram`. `card` ≠ `view`: card — контейнер на bracket-board, внутри 1..N view-слотов;
    фильтры сценария — объявления `filter` на page/section, на toolbar — widget-слоты, а `view`
    делает только `bind` и filter UI не объявляет. Для demo stakeholder четыре сценария заказчика —
    четыре `section` в одном `report`; `phase browse | detail` → `page` под одним `section`;
    legacy top-level `page peak_util` → `section peak_util` + `page main`. С author surface уходят:
    `@tab` как тип корня файла (становится composition: import / catalog / host bundle), `tab …
    dashspec` в parent (merge в composer), `standalone { }` (composer: embed vs entry); top-level
    `page` мигрирует в `section`, `phase` — в `page`. Иерархия author tree совпадает с блоками
    card; отдельный keyword «между card и diagram» не вводим — это уже `view`. Анализатор (author
    guardrails): `bind` на filter, не объявленный на report / section / page, — error; тот же
    filter на view-local / card-local и на page/section — error; `navigation.show = hidden` —
    только из spec/composer, не из Host.
  trade_off: ""

alternatives:
  - id: screen-as-section-keyword
    option: "`screen` как имя верхнего уровня навигации"
    why: >-
      ассоциация с монитором / UI-frame, не с содержанием отчёта.
  - id: tab-as-section-keyword
    option: "`tab` как имя верхнего уровня навигации"
    why: >-
      занято composition / soak (`language/document/tab-modules`).
  - id: group-as-section-keyword
    option: "`group` как имя верхнего уровня навигации"
    why: >-
      уже визуальная группировка на layout (`group { }` в `.dashlayout`, GroupBox) и секция каталога
      (`group` в `.dashcatalog`, `language/report/scale-pages-gates-and-suites`).
  - id: visual-keyword
    option: Отдельное keyword `visual` в грамматике.
    why: >-
      не вводится, чтобы не путать с «всё на экране».

invariants:
  - id: author-nav.section-is-report-division
    rule: >-
      Ключевое слово верхнего уровня навигации внутри report — `section` (раздел отчёта); `page` —
      лист внутри раздела; они не смешиваются с `group` — визуальной группировкой layout и секцией
      каталога.
    enforcement: manual
  - id: author-nav.two-planes-not-mixed
    rule: >-
      Дерево контента (report → section → page → card → view → diagram) и chrome/ввод (widgets) —
      две плоскости; widget-слоты не входят в цепочку `view → diagram`.
    enforcement: manual
  - id: author-nav.widget-is-control-only
    rule: >-
      `widget` — только контрол взаимодействия (фильтр, chrome); KPI / график / таблица / heatmap —
      `view` + `diagram`, не widget; отдельного keyword `visual` нет.
    enforcement: manual
  - id: author-nav.card-holds-views
    rule: >-
      `card` — контейнер на bracket-board с 1..N view-слотами; `view` — один вывод данных (`data` +
      `diagram`); переключатель появляется только если объявлен `views`.
    enforcement: manual
  - id: author-nav.bind-target-declared-in-scope
    rule: >-
      `bind` на filter, не объявленный на report / section / page, — error; тот же filter на
      view-local / card-local и на page/section — error.
    enforcement: manual
  - id: author-nav.hidden-navigation-from-spec-only
    rule: >-
      `navigation.show = hidden` задаётся только из spec/composer, не из Host.
    enforcement: manual
  - id: author-nav.phase-migrates-to-page
    rule: >-
      `phase browse | detail` мигрирует в `page` под одним `section`; top-level `page` — в
      `section`.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/document/tab-modules
    kind: complements
  - target: language/document/authoring-layers
    kind: complements
  - target: language/report/scale-pages-gates-and-suites
    kind: complements
  - target: language/card/display-vocabulary-no-as
    kind: complements
  - target: presentation/card/chrome-contributor-family
    kind: complements
  - target: language/card/structured-card-and-report-composition
    kind: extends
  - target: plugins/viz/vertical-viz-plugins
    kind: extends
  - target: presentation/filter/widget-plugins
    kind: complements
  - target: presentation/card-interior/multi-slot
    kind: complements
  - target: presentation/layout/unified-slot-plane
    kind: complements
  - target: host/host/shell-composed-view
    kind: extends

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/ReportBodyParser.fs
        member: ReportBodyParser.tryParseStatement
      role: enforces
      invariants:
        - author-nav.section-is-report-division
        - author-nav.phase-migrates-to-page
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DocumentProjector.fs
        member: DocumentProjector
      role: enforces
      invariants: [author-nav.section-is-report-division]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardParser.fs
        member: CardParser.parseViewBlock
      role: enforces
      invariants:
        - author-nav.card-holds-views
        - author-nav.two-planes-not-mixed
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardParser.fs
        member: CardParser.validateCardFilterBinding
      role: subject
      invariants: [author-nav.bind-target-declared-in-scope]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DashboardComposer.fs
        member: DashboardComposer.mergeSectionModules
      role: subject
      invariants: [author-nav.section-is-report-division]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Dashboard/DashboardSidebar.razor
        member: DashboardSidebar
      role: subject
      invariants: [author-nav.two-planes-not-mixed]
---

Ниже — текст на момент решения (`@tab` как тип корня файла, `tab … dashspec` в родителе,
`.dashdiagram`). Действующая форма: корень — `module section <id>` / `module dashboard <id>`,
подключение вкладки — импорт `sections` и строка `section <id> as "…"` в `report`, диаграмма — юнит
`module diagram <id>` (`language/document/tab-modules`, `language/document/import-namespaces`).

## Дерево контента и навигация в UI

```text
report
  section
    page
      card
        view
          diagram
```

| Уровень | Смысл | Навигация в UI |
|---------|--------|----------------|
| **report** | Один сценарий в catalog entry | Заголовок / смена entry |
| **section** | Раздел отчёта (№1, №2, Сводка…) | Явный узел в composed tree |
| **page** | Лист внутри раздела (browse / detail) | Явный узел в composed tree |
| **card** | Плитка на layout-сетке: title, interior board, `on click`, `views` | Ячейка сетки |
| **view** | Один вывод данных на card: `data` + `diagram` (KPI, chart, table, …); несколько — `diagram ref` / `views` (`presentation/card-interior/multi-slot`) | Переключатель только если объявлен `views` |
| **diagram** | Пресет kind + колонок (`@diagram`, `.dashdiagram`) | Нет |

## Сегодня в DSL и его роль

| Сегодня в DSL | Роль |
|---------------|------|
| `view { diagram … }` | **view** — привязка diagram + data на card |
| `diagram ref main` / `data for drill` | отдельные **view**-слоты в interior (`presentation/card-interior/multi-slot`) |
| `show { widget = day }` | **widget** (контрол) |
| `@diagram` в файле | **diagram** (переиспользуемый пресет) |
| `datasource view demo.v_*` | SQL **view** — другое слово, слой **data** |

## Что уходит с author surface

| Конструкция | Судьба |
|-------------|--------|
| `@tab` как тип корня файла | **Composition**: import / catalog / host bundle |
| `tab … dashspec` в parent | Merge в composer |
| `standalone { }` | Composer: embed vs entry |
| `page` (top-level, `language/report/scale-pages-gates-and-suites`) | **Migrate** → `section` |
| `phase` | **Migrate** → `page` |

## Grammar (целевой скелет)

```text
report "Сводка"
  navigation
    initial section = peak_util
    initial page = main
  end navigation

  filters
    filter period_start
      show
        label = "Период"
        widget = day
      end show
    end filter
  end filters

  section peak_util
    page main
      toolbar period_grain, period_start, app_name, chart_top
      include layout "…"
      card kpi_over_limit
        data … bind … end data
        view
          diagram demo_stakeholder_kpi_over_limit
        end view
      end card
    end page
  end section
end report
```

Иерархия author tree совпадает с блоками
`language/card/structured-card-and-report-composition`: `data` / **view** / `layout` / `chrome`
на card.

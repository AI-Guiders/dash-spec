---
type: ADR
schema_version: 2
title: "Контракт ролей фильтров — skin уходит стеку, реализации становятся замещаемыми"
description: >-
  Роль фильтрового виджета одна — `selector` над доменом кандидатов; автор задаёт только намерение
  плотности (`density = inline | collapsed`), виджет остаётся структурой и поведением, а его skin
  красит стек; реализации роли регистрируются с контрактом и замещаемы.
status: accepted
implementation: >-
  Уточнение из шапки оригинала: «partial». На момент переезда в коде есть: роль `selector` с
  доменом (`values` / `dates` / `numbers`) и skin (`cascade` / `own`) в дескрипторе
  `FilterWidgetContributorDescriptor` (`IDashSpecContributorRegistry.AddFilterWidget`,
  `FilterWidgetsBuiltinPlugin`); `density` разбирается в `FilterParser` и хранится в
  `FilterDefinition.Density`, legacy `widget =` читается как density (chips → inline,
  combobox/select → collapsed); цвета flatpickr-календаря красит `theme-dark.css` стека Radzen; у
  стека Radzen есть собственные контролы `RadzenSelectorValues`, `RadzenDateInput`,
  `RadzenRangeDateInput`. Расхождения с текстом решения: регистрация идёт по
  `(widgetId, kinds, role, domain, skin)` и `RegisterFilterWidgetComponent(widgetId, type)`, а не
  `RegisterFilterWidgetComponent(role, domain, contract, type)`; словарь функций контракта
  (`single/multi`, `search`, `culture-parse`, `range-grammar`, `limit`) отдельным типом не найден;
  per-stack биндинги не отложены, а сделаны через `IRenderStack.Controls`
  (`FilterSelectorComponent`, `FilterDateInputComponent`, `FilterRangeInputComponent`), а не через
  `FilterWidgetBindings`; у `day` / `range` skin остаётся `own`; тестов с именами по density,
  widget или skin в `tests` не найдено. Эталон паттерна, на который ссылается оригинал, — опции
  комбобокса (`color: inherit` + currentColor-подсветки), коммит `6833505` (в коде не сверял).
language: ru-RU
tags: [dashspec, adr, filter]

dod:
  domain: presentation
  object: filter
  decision: widget-role-contract

boundaries:
  why: >-
    Закрывает Open #5 решения о выборе стека и theme-токене
    (`presentation/render-stack/stack-choice-and-theme-token`) — «граница filter-плагин vs стек»;
    кейс, доведённый до боли живым экраном: календарь фильтра «Период» остался в стоковой светлой
    шкуре на navy-теме, а опции комбобокса были невидимы (чёрный текст кнопок на navy — кнопки не
    наследуют цвет, плагинный css не задавал цвет опций вовсе). Сегодня
    (`presentation/filter/widget-plugins` работает как записано) в спеке смешаны роль и тип виджета
    (расщепление — оператор, 2026-11-03): `widget = combobox | chips | select | day | range` назван
    ролью, но это типы, и они неоднородны: `combobox | chips | select` — чистое выражение (как
    показать выбор — дело стека), `day | range` — полукровная функция (что юзер может выразить).
    Настоящая роль — функциональная: `selector`, `date-input`, `top-n`. `widget =` — фильтровый
    аналог умершего per-diagram `render`: авторская подсказка реализации, место которой — маппинг
    стека; словарь захардкожен в `FilterParser`, не реестр. Реестр id → компонент уже
    федеративный: `FilterWidgetRegistry` резолвит id из `contributors.FilterWidgetComponents`, а
    `FilterWidgetHost` — тонкий `DynamicComponent`-слот. Остаётся три разрыва против модели
    VisualTree: роль — слово без контракта функций; реестр глобальный, не per-stack; шкура едет
    внутри компонента — flatpickr css (стоковая светлая) грузится плагином, то есть визуал ниже
    уровня VisualTree, нарушение «CSS задаётся тем, кто рендерит».
  when: >-
    Применяется к фильтровым виджетам: контракт роли, регистрация реализаций, skin и авторская
    поверхность фильтра (`density`). Минимальная форма: контракт регистрируется рядом с
    компонентом, skin уходит стеку через каскад, per-stack биндинги отложены до второго живого
    потребителя. Срок миграции `own`-шкурок не назначается до боли — порядок задаёт
    `presentation/card-click/eventsource-handler`.
  where:
    include:
      - src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
      - src/DashSpec.Abstractions/Viz/IRenderStack.cs
      - src/DashSpec.Composition/Plugins/FilterWidgetRegistry.cs
      - plugins/filter/DashSpec.Plugin.Filter.Builtins/Plugins/FilterWidgetsBuiltinPlugin.cs
      - plugins/filter/DashSpec.Plugin.Filter.Builtins/Components/FilterWidgetHost.razor
      - src/DashSpec.Modeling.Parse/Filter/FilterParser.fs
      - src/DashSpec.Modeling.Parse/Filter/FilterTypes.fs
      - plugins/stack/DashSpec.Stack.Radzen/wwwroot/css/theme-dark.css
      - plugins/stack/DashSpec.Stack.Radzen/wwwroot/css/theme-light.css
      - plugins/stack/DashSpec.Stack.Radzen/Components/RadzenDateInput.razor
      - plugins/stack/DashSpec.Stack.Radzen/Components/RadzenRangeDateInput.razor
    exclude: []

decision:
  what: >-
    Роль одна — `selector`: выбор значения(й) из набора кандидатов (оператор, 2026-11-03: «date-input
    — это тоже selector, только даты»; top-n рендерится тем же выбором числа). Роль параметризуется
    доменом кандидатов (`values` — строки из поля, `dates` — календарь, `numbers` — лимит выборки) и
    функциями на контракте: `single/multi`, `search`, `culture-parse` + `range-grammar` +
    `day/range`-режим (для домена дат — функциональная часть бывших типов живёт здесь), `limit`
    (числа). Регистрация реализации — `RegisterFilterWidgetComponent(role, domain, contract, type)`;
    грамматика дефолтов остаётся в Core (`presentation/filter/widget-plugins`). Выражение роли —
    каскад трёх инстансов (вместо смерти `widget =` одним махом): стек задаёт дефолтное выражение
    роли своим языком; автор задаёт намерение плотности, не компонент —
    `selector { density = inline | collapsed }` («юзер видит варианты без открытия» vs «компактно»):
    это намерение (что юзер может сделать), не выбор компонента, потому остаётся в спеке;
    пользователь — царь: персональное предпочтение выражения селекторов (чипы/комбобокс/…)
    перекрывает автора и дефолт стека — тот же механизм, что пер-юзер тема (кука + пикер), с
    прецедентом `LargeFieldFilterLayout` (scroll/expand) в настройках представления. Переходно:
    `widget = combobox` читается как `density = collapsed`, `widget = chips` — как `density =
    inline`; миграция спек — замена строк на density. Skin — уровень стека (правило владения):
    компонент виджета — структура + поведение, нейтральная разметка; красит каскад темы стека
    (`inherit`, переменные стека — потребление CSS семьи допустимо). Календарь: flatpickr
    `.min.css` остаётся структурным (позиционирование/сетка), цвета поверхностей и текста
    переезжают в темы стека (`theme-dark.css` / `theme-light.css` Radzen-стека красят
    `.flatpickr-calendar`); SelfMade красит своими токенами. Per-stack биндинги отложены (не
    отклонены): `IRenderStack` + опциональный `FilterWidgetBindings` (роль + домен → реализация
    стека, фолбэк — глобальная регистрация) — форма записана, запуск когда появится второй живой
    потребитель. Первый кандидат проверен по API (blazor.radzen.com, 2026-11-04): RadzenDatePicker —
    `DateOnly` через TValue, `Culture`/`DefaultCulture`/`UICulture`, `DateFormat`, `Min/Max`,
    `Immediate`; `RadzenDateRangePicker` закрывает домен range — то есть биндинг Radzen-стека
    `selector/dates` → Radzen-компоненты готов, включая culture-функцию контракта. Следствие: на
    Radzen-стеке flatpickr становится незадействованным, и шкура-миграция календаря для этого стека
    может не понадобиться вовсе; flatpickr остаётся реализацией стеков без своего date-компонента, и
    его шкура там — дело того стека.
  trade_off: >-
    Минимальная форма: per-stack биндинги отложены до второго живого потребителя, а legacy-слова
    `widget =` остаются переходным чтением density (спеки мигрируют заменой строк).

alternatives:
  - id: filters-on-stack-components
    option: Посадить фильтры на компоненты стека (RadzenDatePicker/ComboBox в виджетах).
    why: >-
      рвёт «виджеты одни, стеки разные» (`presentation/filter/widget-plugins`): семантика (культура,
      bind, топы) размазалась бы по чужим компонентам; домен доменом, визуал стековым (оператор,
      2026-11-03).
  - id: neutral-token-contract-for-guests
    option: Нейтральный токен-контракт для гостей (`--ds-*` поверх `--rz-*`).
    why: >-
      совпадает с отвергнутой «общей палитрой-контрактом»
      (`presentation/render-stack/stack-choice-and-theme-token`): гость семьи потребляет CSS хозяина;
      стек меняет CSS по необходимости (оператор, 2026-11-03).
  - id: flatpickr-skin-in-plugin-with-dark-variant
    option: Оставить flatpickr-шкуру в плагине с dark-вариантом.
    why: >-
      плагин красит = нарушение границы; dark-вариант в плагине умножал бы шкуры вместо передачи
      владения.

invariants:
  - id: filter-role.single-role-selector
    rule: >-
      Роль фильтрового виджета одна — `selector`; она параметризуется доменом кандидатов
      (`values` / `dates` / `numbers`) и функциями контракта.
    enforcement: manual
  - id: filter-role.author-sets-density-not-component
    rule: >-
      Автор задаёт намерение плотности (`density = inline | collapsed`), не компонент; legacy
      `widget =` читается как density (combobox/select → collapsed, chips → inline), явная density
      выигрывает.
    enforcement: manual
  - id: filter-role.skin-owned-by-stack
    rule: >-
      Компонент виджета — структура + поведение; skin (цвета поверхностей и текста) задаёт стек
      каскадом темы, плагин шкуру не красит.
    enforcement: manual
  - id: filter-role.registry-resolves-implementation
    rule: >-
      Реестр id → компонент федеративный: реализацию роли ставит плагин, реестр поверхности выбирает
      компонент по роли, домену и density.
    enforcement: manual
  - id: filter-role.user-preference-overrides-author
    rule: >-
      Персональное предпочтение выражения селекторов перекрывает автора и дефолт стека — тот же
      механизм, что пер-юзер тема.
    enforcement: manual
  - id: filter-role.unknown-widget-word-fails
    rule: >-
      Неизвестное `widget =` слово — ошибка парсера с перечнем зарегистрированных ролей.
    enforcement: manual
  - id: filter-role.calendar-theming-without-plugin-change
    rule: >-
      Календарь «Периода» читаем в `dark` и `light` на Radzen-стеке; смена theme-токена меняет
      календарь без правок плагина.
    enforcement: manual
  - id: filter-role.new-stack-needs-no-builtin-change
    rule: >-
      Новый per-stack потребитель фильтров подключается биндингом без правок Filter.Builtins.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: presentation/render-stack/stack-choice-and-theme-token
    kind: extends
  - target: presentation/filter/widget-plugins
    kind: extends
  - target: plugins/plugin-kernel/families-and-microkernel-host
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
        member: FilterWidgetContributorDescriptor
      role: subject
      invariants:
        - filter-role.single-role-selector
        - filter-role.skin-owned-by-stack
    - anchor:
        family: code
        file: plugins/filter/DashSpec.Plugin.Filter.Builtins/Plugins/FilterWidgetsBuiltinPlugin.cs
        member: FilterWidgetsBuiltinPlugin.RegisterContributors
      role: enforces
      invariants:
        - filter-role.single-role-selector
        - filter-role.registry-resolves-implementation
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/FilterWidgetRegistry.cs
        member: FilterWidgetRegistry.ResolveComponentType
      role: enforces
      invariants:
        - filter-role.registry-resolves-implementation
        - filter-role.author-sets-density-not-component
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/FilterWidgetRegistry.cs
        member: FilterWidgetRegistry.IsKnownWidget
      role: subject
      invariants: [filter-role.unknown-widget-word-fails]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Filter/FilterParser.fs
        member: FilterParser.parse
      role: enforces
      invariants: [filter-role.author-sets-density-not-component]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Filter/FilterTypes.fs
        member: Density
      role: subject
      invariants: [filter-role.author-sets-density-not-component]
    - anchor:
        family: code
        file: plugins/stack/DashSpec.Stack.Radzen/wwwroot/css/theme-dark.css
        member: .flatpickr-calendar
      role: enforces
      invariants:
        - filter-role.skin-owned-by-stack
        - filter-role.calendar-theming-without-plugin-change
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Viz/IRenderStack.cs
        member: IRenderStackControlsSpecification
      role: enforces
      invariants: [filter-role.new-stack-needs-no-builtin-change]
    - anchor:
        family: code
        file: plugins/stack/DashSpec.Stack.Radzen/Components/RadzenDateInput.razor
        member: RadzenDateInput
      role: enforces
      invariants: [filter-role.new-stack-needs-no-builtin-change]
    - anchor:
        family: code
        file: plugins/filter/DashSpec.Plugin.Filter.Builtins/Components/FilterWidgetHost.razor
        member: FilterWidgetHost
      role: subject
      invariants: [filter-role.registry-resolves-implementation]
---

## Отсылка к модели VisualTree

Три разрыва против модели VisualTree (роль без контракта функций; глобальный, не per-stack реестр;
шкура внутри компонента) закрывает это решение. Сама модель была описана в черновой заметке
«контракт ролей VisualTree» (2026-11-03); заметка удалена как закрытая этим решением и осталась
в истории git.

## Открытые вопросы

1. Состав слов контракта (`culture-parse`, …) — зафиксировать при первой реализации реестра
   контрактов; минимальный старт — `skin: cascade|own` на существующих шести виджетах.
2. Срок миграции `own`-шкурок — не назначается до боли (порядок —
   `presentation/card-click/eventsource-handler`).

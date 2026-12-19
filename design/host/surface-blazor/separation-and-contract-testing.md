---
type: ADR
schema_version: 2
title: "Surface.Blazor — full separation and contract testing"
description: >-
  Платформа (компиляция и сессия отчёта) полностью отделена от Surface.Blazor (ASP.NET-зритель) и
  проверяется контрактными тестами, которые не ссылаются ни на одну сборку поверхности.
status: accepted
implementation: >-
  Проект `src/DashSpec.Surface.Blazor` существует; `ReportSession` и `ReportSpecBootstrap`
  вынесены из Host в Execution, `IReportCompiler` оборачивает F#-компилятор (`DashSpecCompiler`),
  L2-тесты лежат в `tests/DashSpec.Execution.Compilation.Tests` — шаги B2 и B4 выполнены.
  Расхождения с текстом: `IReportSession`, `IDashboardSession : IReportSession` и
  `CardRenderResult` объявлены в `src/DashSpec.Viz/Platform/`, а не в `DashSpec.Abstractions`;
  `IReportCompiler` — в отдельном проекте `DashSpec.Compiler.Contract`; `ReportBootstrapResult` —
  в `src/DashSpec.Execution.Runtime/Platform/`. Старые имена не удалены:
  `IDashboardSpecLoader : IReportSpecBootstrap` и `DashboardSessionService` в Surface.Blazor,
  `DashboardSpecLoader` в `src/DashSpec.Host/Services/Loading/`; типа `LoadedDashboard` нет.
  `DashSpec.Host` остаётся отдельным проектом
  рядом с Surface.Blazor, а не только алиасом деплоя. Проектов с именем `DashSpec.Platform.*`
  нет — слои платформы носят имена Modeling.Parse, Execution.Compilation, Execution.Runtime,
  точка входа DI — `ReportPlatformServiceCollectionExtensions.AddDashSpecReportPlatform`.
  Правило «платформа без AspNetCore / Host» держат архитектурные тесты `LayerDependencyTests`
  (`Execution_Compilation_must_not_reference_AspNetCore`,
  `Execution_Runtime_must_not_reference_AspNetCore`, `Execution_Runtime_must_not_reference_Host`);
  анализатора в `src/DashSpec.Analyzers` нет, ссылку на `DashSpec.Presentation` эти тесты не
  проверяют; `DashSpec.Abstractions` по-прежнему ссылается на `Microsoft.AspNetCore.App`.
  L3 есть: `tests/DashSpec.Platform.Session.Tests` (`HeadlessReportSessionContractTests`,
  `ReportSessionBootstrapTests`); L4 `DashSpec.Surface.Blazor.Tests` не найден (был
  необязательным).
language: ru-RU
tags: [dashspec, adr, surface-blazor]

dod:
  domain: host
  object: surface-blazor
  decision: separation-and-contract-testing

boundaries:
  why: >-
    `host/surface-blazor/as-plugins-bff` (фазы S0–S3) описывает поверхности как плагины. На момент
    решения `DashSpec.Host` всё ещё владел сессией отчёта (`DashboardSessionService`,
    `IDashboardSession`), загрузкой и компиляцией спеки (`DashboardSpecLoader` →
    `IReportSpecBootstrap` / `IReportCompiler` + `SpecLibraryComposer`), оркестрацией рендера
    (`CardRenderService`) и Blazor-UI (`DashSpec.Presentation`, страницы, circuit). Контракты
    жили под `DashSpec.Host.Services.Abstractions` и ссылались на типы Host (`LoadedDashboard`,
    `SpecLoadOptions`), что блокировало: тестирование поведения платформы без ASP.NET / Blazor /
    EF; подмену Surface.Bff или Studio без копирования внутренностей Host; зависимость
    репозиториев продуктов от стабильного API «компиляция + сессия», а не от раскладки Host.
    `language/document/import-namespaces` добавляет фронт компилятора (`DashSpecCompiler`, индекс
    `dashspec.toml`) — это платформа, а не Blazor-деплой.
  when: >-
    Применяется к разделению платформы (компиляция и сессия) и Surface.Blazor, а также к тому, как
    платформа тестируется. Не покрывается (B0–B3): HTTP Surface.Bff (S2 решения
    `host/surface-blazor/as-plugins-bff`); Studio desktop; навязывание Blazor партнёрам; вынос
    viz-плагинов из деплоя Surface. Только на Surface.Blazor остаются: catalog webhook, WitDB
    control center (`host/control-center/witdb-settings`); slash-UI командной плоскости
    (`presentation/commands/filter-command-palette`); file watchers девелоперской перезагрузки
    (могут дёргать reload-хук `IReportCompiler`); Windows-служба, Kestrel, статические файлы.
  where:
    include:
      - src/DashSpec.Execution.Runtime/Session/ReportSession.cs
      - src/DashSpec.Execution.Runtime/Platform/ReportBootstrapResult.cs
      - src/DashSpec.Execution.Compilation/Bootstrap/ReportSpecBootstrap.cs
      - src/DashSpec.Execution.Compilation/Compiler/ReportCompiler.cs
      - src/DashSpec.Compiler.Contract/IReportCompiler.cs
      - src/DashSpec.Viz/Platform/IReportSession.cs
      - src/DashSpec.Viz/Platform/IDashboardSession.cs
      - src/DashSpec.Surface.Blazor/DashSpec.Surface.Blazor.csproj
      - tests/DashSpec.Platform.Session.Tests/HeadlessReportSessionContractTests.cs
      - tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
    exclude: []

decision:
  what: >-
    Платформа (компиляция и сессия) полностью отделяется от Surface.Blazor; платформа проверяется
    контрактными тестами, которые не ссылаются ни на одну сборку поверхности. Три слоя.
    Слой платформы (проектов с именем `DashSpec.Platform.*` в коде нет): Modeling.Parse (F#) —
    `DashSpecCompiler`, индекс импорта, диагностика;
    Execution.Compilation — сборка библиотеки, resolve; Execution.Runtime — `ReportSession`
    (реализация), bootstrap спеки, refresh; Abstractions — `IReportSession`, `IReportCompiler`,
    wire-DTO; in-proc only, без ASP.NET. `DashSpec.Surface.Blazor` — ASP.NET host, SignalR
    circuit, DI glue, catalog/git-операции; ссылается на Platform, Presentation RCL и Viz-плагины.
    `DashSpec.Surface.Bff` (позже, опционально) — HTTP/OpenAPI над тем же `IReportSession`.
    Правила: проекты платформы не ссылаются на `Microsoft.AspNetCore.*`,
    `DashSpec.Presentation`, `DashSpec.Host`; `DashSpec.Surface.Blazor` не вызывает
    `DashSpecParser.Parse` напрямую — только `IReportCompiler` / API загрузки сессии платформы.
    Контрактная поверхность переезжает в Abstractions с переименованием (`IDashboardSession` →
    `IReportSession`; `IDashboardSpecLoader` → `IReportBootstrap` или метод `IReportCompiler`;
    `LoadedDashboard` → `ReportBootstrapResult`; `CardRenderResult` → Abstractions.Session или
    Abstractions.Render) — поэтапно, старые имена deprecated. Ответственность сессии
    семантически не меняется: загрузка каталога/спеки, состояние фильтров, резолв коннекторов,
    производство payload рендера карточки (не Blazor-разметка); `DashSpecCompiler.compile`
    (F#) остаётся в Modeling.Parse, C#-адаптер `IReportCompiler` — в Execution.Compilation, индекс
    `dashspec.toml` читает только компиляция. Тестовые слои L1–L4 не требуют Blazor, браузера и
    SQL продукта; L3 — цель независимости: сессия платформы тестируется против фейков
    `IDataSourceConnector`, без `WebApplicationFactory`, если тестируется не Surface.
    Контрактные тесты используют `tests/Fixtures/import-project/` и `samples/demo/`.
    Репозитории продуктов находятся вне CI dash-spec и гоняют собственный контрактный набор
    против опубликованных пакетов платформы; интеграция — через NuGet/ссылки на платформу и
    собственный `dashspec.toml`, без специфичных для продуктов примеров в сэмплах. Порядок: B4
    может идти параллельно с B2; миграция продуктов на `import` (B5) — после B2, чтобы продукт не
    зависел от внутренностей Host.
  trade_off: >-
    Переезд контрактов поэтапный: на время перехода старые имена остаются как deprecated.
    Миграция продуктов на `import` ждёт выделения платформы (B5 после B2), а не наоборот.

alternatives: []

invariants:
  - id: surface-separation.platform-no-aspnet-no-host
    rule: >-
      Проекты платформы не ссылаются на `Microsoft.AspNetCore.*`, `DashSpec.Presentation` и
      `DashSpec.Host`.
    enforcement: test
  - id: surface-separation.surface-uses-compiler-port
    rule: >-
      `DashSpec.Surface.Blazor` не вызывает `DashSpecParser.Parse` напрямую — только
      `IReportCompiler` / API загрузки сессии платформы.
    enforcement: manual
  - id: surface-separation.contracts-in-abstractions
    rule: >-
      Контрактная поверхность платформы (`IReportSession`, bootstrap- и render-порты, payload-DTO)
      объявлена в Abstractions и не ссылается на типы Host.
    enforcement: manual
  - id: surface-separation.session-produces-payload-not-markup
    rule: >-
      Сессия отвечает за payload рендера карточки, а не за Blazor-разметку.
    enforcement: manual
  - id: surface-separation.l3-against-fakes
    rule: >-
      Сессия платформы тестируется контрактами против фейков `IDataSourceConnector` — без Blazor,
      браузера и `WebApplicationFactory` (кроме тестов самой Surface).
    enforcement: test

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: host/surface-blazor/platform-surfaces-viewer-split
    kind: complements
  - target: host/surface-blazor/as-plugins-bff
    kind: complements
  - target: language/document/import-namespaces
    kind: complements
  - target: compiler/modeling-execution/split-fsharp
    kind: complements
  - target: host/control-center/witdb-settings
    kind: complements
  - target: presentation/commands/filter-command-palette
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/Session/ReportSession.cs
        member: ReportSession
      role: enforces
      invariants:
        - surface-separation.session-produces-payload-not-markup
        - surface-separation.l3-against-fakes
    - anchor:
        family: code
        file: src/DashSpec.Viz/Platform/IReportSession.cs
        member: IReportSession
      role: subject
      invariants: [surface-separation.contracts-in-abstractions]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Runtime/Platform/ReportBootstrapResult.cs
      role: subject
      invariants: [surface-separation.contracts-in-abstractions]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/Bootstrap/ReportSpecBootstrap.cs
        member: ReportSpecBootstrap
      role: subject
      invariants: [surface-separation.l3-against-fakes]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/Compiler/ReportCompiler.cs
        member: ReportCompiler
      role: enforces
      invariants: [surface-separation.surface-uses-compiler-port]
    - anchor:
        family: code
        file: src/DashSpec.Compiler.Contract/IReportCompiler.cs
        member: IReportCompiler
      role: enforces
      invariants: [surface-separation.surface-uses-compiler-port]
    - anchor:
        family: code
        file: src/DashSpec.Viz/Platform/IDashboardSession.cs
        member: IDashboardSession
      role: exception
      invariants: [surface-separation.contracts-in-abstractions]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/DashSpec.Surface.Blazor.csproj
      role: subject
      invariants: [surface-separation.platform-no-aspnet-no-host]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
        member: Execution_Runtime_must_not_reference_AspNetCore
      role: enforces
      invariants: [surface-separation.platform-no-aspnet-no-host]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
        member: Execution_Runtime_must_not_reference_Host
      role: enforces
      invariants: [surface-separation.platform-no-aspnet-no-host]
    - anchor:
        family: code
        file: tests/DashSpec.Architecture.Tests/LayerDependencyTests.cs
        member: Execution_Compilation_must_not_reference_AspNetCore
      role: enforces
      invariants: [surface-separation.platform-no-aspnet-no-host]
    - anchor:
        family: code
        file: tests/DashSpec.Platform.Session.Tests/HeadlessReportSessionContractTests.cs
        member: IReportSession_headless_load_filter_and_render_with_fake_renderer
      role: enforces
      invariants: [surface-separation.l3-against-fakes]
    - anchor:
        family: code
        file: tests/DashSpec.Platform.Session.Tests/ReportSessionBootstrapTests.cs
        member: ReportSession_loads_via_bootstrap_and_mutates_date_filter
      role: enforces
      invariants: [surface-separation.l3-against-fakes]
---

## 1. Три слоя (нормативно)

```text
┌─ DashSpec.Platform.* ─────────────────────────────────────────────┐
│  Modeling.Parse (F#) — DashSpecCompiler, import index, diagnostics │
│  Execution.Compilation — library compose, resolve                    │
│  Execution.Runtime — ReportSession (impl), spec bootstrap, refresh │
│  Abstractions — IReportSession, IReportCompiler, wire DTOs (evolve) │
└────────────────────────────┬──────────────────────────────────────┘
                             │ in-proc only; no ASP.NET
┌─ DashSpec.Surface.Blazor ─┴───────────────────────────────────────┐
│  ASP.NET host, SignalR circuit, DI glue, catalog/git ops (viewer)   │
│  References: Platform + Presentation RCL + Viz plugins            │
└────────────────────────────┬──────────────────────────────────────┘
                             │ optional later
┌─ DashSpec.Surface.Bff ───┴──────────────────────────────────────┐
│  HTTP/OpenAPI over same IReportSession (as-plugins-bff S2)        │
└───────────────────────────────────────────────────────────────────┘
```

## 2. Контрактная поверхность (Abstractions)

Сейчас (по коду): проектов `DashSpec.Platform.*` нет — слои платформы называются
`DashSpec.Modeling.Parse`, `DashSpec.Execution.Compilation`, `DashSpec.Execution.Runtime`;
`IReportSession` и `IDashboardSession` объявлены в `src/DashSpec.Viz/Platform/`, `CardRenderResult` — в
`src/DashSpec.Viz/`; `IReportCompiler` — в `src/DashSpec.Compiler.Contract`,
`ReportBootstrapResult` — в `src/DashSpec.Execution.Runtime/Platform/`.

Переезд с переименованием (поэтапно; старые имена deprecated):

| Сегодня (Host) | Цель (Abstractions) |
|----------------|---------------------|
| `IDashboardSession` | `IReportSession` |
| `IDashboardSpecLoader` | `IReportBootstrap` или метод на `IReportCompiler` |
| `LoadedDashboard` | `ReportBootstrapResult` (без пространства имён Host) |
| `CardRenderResult` | переезд в Abstractions.Session или Abstractions.Render |

Ответственность **compile**:

| API | Владелец |
|-----|----------|
| `DashSpecCompiler.compile` (F#) | Modeling.Parse — C#-адаптер `IReportCompiler` в Execution.Compilation |
| индекс проекта `dashspec.toml` | Modeling.Parse.Project — читает только compile |

## 3. Карта пакетов (целевой sln)

| Package | Role |
|---------|------|
| `DashSpec.Modeling.Parse` | F# compiler pipeline |
| `DashSpec.Execution.Compilation` | C# bridge, `SpecLibraryComposer`, `IReportCompiler` |
| `DashSpec.Execution.Runtime` | `ReportSession` implementation (extract from Host) |
| `DashSpec.Abstractions` | `IReportSession`, bootstrap/render ports, payload DTOs |
| `DashSpec.Surface.Blazor` | **New** — текущий viewer `DashSpec.Host` + `Program.cs` |
| `DashSpec.Host` | **Alias deploy** — thin meta-package or renamed entry (transition: Host → Surface.Blazor) |
| `DashSpec.Presentation` | Blazor RCL only; referenced by Surface.Blazor |

## 4. Contract testing

| Layer | Project (direction) | Proves |
|-------|---------------------|--------|
| **L1 — Language** | `DashSpec.Modeling.Parse.Tests` | Parse, import header, index, `compileReportModule` |
| **L2 — Compile** | `DashSpec.Execution.Compilation.Tests` | `IReportCompiler` on `samples/demo`, golden document id / wiring graph |
| **L3 — Session** | `DashSpec.Platform.Session.Tests` (new) | `IReportSession` with **fake connector** + in-memory spec text; filter mutate; render payload hash |
| **L4 — Surface** | `DashSpec.Surface.Blazor.Tests` / E2E | DI wiring, one smoke page (optional) |

Контрактные тесты могут использовать `tests/Fixtures/import-project/` и `samples/demo/`
(`import` + индекс `dashspec.toml`).

## 5. Поэтапная поставка

| Phase | Deliverable | Proof |
|-------|-------------|-------|
| **B0** | Это решение + analyzer rule: Platform → no AspNetCore | Build graph |
| **B1** | `IReportSession` + types in `Abstractions`; Host implements via type forward / adapter | Host tests green |
| **B2** | `ReportSession` + `ReportSpecBootstrap` in `Execution.Runtime`; Host deletes duplicate logic | L3 session tests |
| **B3** | `DashSpec.Surface.Blazor` project; Host references it or rename | Same E2E |
| **B4** | `IReportCompiler` wraps F# `DashSpecCompiler`; loader uses index | **Done** — L2 `Execution.Compilation.Tests` (`samples/demo`, `Fixtures/import-project`) |
| **B5** | Product migration: `dashspec.toml` + `import` (product repo only) | product soak parse in product CI |

Порядок относительно `language/document/import-namespaces`: B4 может идти параллельно с B2;
миграция продуктов (B5) — после B2.

Сейчас — правило B0 («Platform → no AspNetCore») держат архитектурные тесты `LayerDependencyTests`
(анализатора нет); B2 — `ReportSession` и `IReportSpecBootstrap` живут в `Execution.Runtime`, класс
`ReportSpecBootstrap` — в `Execution.Compilation`.

---
type: ADR
schema_version: 2
title: "Навигация по якорям ADR в VS Code — расширение над библиотекой якорей экосистемы"
description: >-
  VS Code-расширение читает якоря и соответствия из markdown-корпуса DashSpec (YAML
  code_correspondence, скобочный провод, ссылки) и ходит по ним в обе стороны — ADR ↔ код,
  документ ↔ документ — через библиотеки якорей и соответствий экосистемы, без ScriptableIde
  и без второго диалекта грамматики.
status: draft
language: ru-RU
tags: [dashspec, adr, anchors, vscode]

dod:
  domain: quality
  object: anchors
  decision: vscode-anchor-navigation

boundaries:
  why: >-
    Корпус ADR уже несёт 1363 якоря `code_correspondence` (809 .cs, 479 .fs, 54 .razor и
    прочие) и скобочный провод `[F:…;M:…]`/`[F:…;L:…]`. Агенту место в коде открывает CDP,
    человеку — нечем: «открыл ADR → клик по якорю → место в коде» отсутствует. Готовая
    библиотека якорей уже есть в экосистеме (`AIGuiders.Platform.LanguageIntelligence.Anchors`,
    `AIGuiders.Platform.Execution.LanguageIntelligence.Relations`, языковые резолверы C#/XML);
    плагину остаётся тонкая оболочка над ней. Возможностей у библиотек больше, чем «якорь →
    строка»: те же якоря несут family `navigation` (Command/Go/Solution) и family `doc`, а
    `Execution.Documentation.Correspondence.*` даёт прямой и обратный маппинг код ↔ ADR
    (WorkspaceForwardMap, DocReverseAnchorResolver, CorrespondenceResolver) — можно бегать по
    ссылкам и в обе стороны. `Cdp.ScriptableIde` для этого оверкилл — это IDE-сессионный слой,
    а не контракт якорей.
  when: >-
    Применяется к расширению VS Code и локальному процессу-резолверу для markdown-документов
    `design/**/*.md`, `docs/**/*.md` с любым носителем, понятным библиотеке: YAML
    `code_correspondence.anchors[]`, инлайн скобочный провод `[F:…;M:…]`, `[F:…;L:…]`, `T:`,
    navigation-якоря и family `doc`. Не заменяет CDP-инструменты для агентов; не вводит
    собственную грамматику якорей; сам код не правит (переход, подсветка, диагностика).
  where:
    include:
      - tools/vscode-dashspec-anchors/**
      - tools/dashspec-anchors/**
    exclude:
      - design/**
      - src/**

decision:
  what: >-
    Две части. (1) Расширение VS Code (`tools/vscode-dashspec-anchors/`, TS): сканирует
    открытые/рабочие markdown-документы на якоря, рисует ссылки/DocumentLink и CodeLens,
    по клику отдаёт резолверу пару (якорь, файл) и открывает полученную строку/колонку.
    (2) Локальный резолвер (`tools/dashspec-anchors/`, C# console, stdio JSON) собирается на
    пакетах экосистемы: `AIGuiders.Platform.LanguageIntelligence.Anchors` (BracketAnchorWire —
    parse/classify/format скобочного провода через BracketReader: family code/xml/navigation и
    алиасы осей), `AIGuiders.Platform.Execution.LanguageIntelligence.Relations`
    (BracketAnchorRouter, IBracketAnchorLanguageResolver, CodeEditResolveAxes — оси F/M/L/K/S/T),
    `AIGuiders.Platform.Execution.Language.CSharp.Relations` (Roslyn, CSharpBracketAnchorResolve)
    и `AIGuiders.Platform.Execution.Language.Xml.Relations` (XmlBracketAnchorResolve). YAML-якорь
    ADR v2 (family/file/member) проецируется в те же оси CodeEditResolveAxes — оба носителя
    идут одним путём. Расширение не разбирает грамматику и не ищет символы само: только
    вызов резолвера. Тот же резолвер отдаёт остальные возможности без новой грамматики:
    family `navigation` (`NavResolveAxes`, `BracketAnchorWire`) — переходы по навигационным
    якорям/ссылкам; `Execution.Documentation.Correspondence.*` (`CorrespondenceResolver`,
    `WorkspaceForwardMap`, `DocReverseAnchorResolver`, `CorrespondenceDocResolve`) — вперёд
    файл → ADR и обратно код → ADR; `Execution.Documentation.Relations.DocSymbolAnchorResolver`
    — family `doc` (Type/Package/Member). В v1 расширение включает клик по code/xml-якорю и
    `L:`-коридору; остальные оси — те же вызовы по мере надобности. F# `M:` в v1 честно
    остаётся неразрешённым (пакета F#-резолвера в экосистеме нет,
    `AIGuiders.Platform.Language.Fsharp` пуст) — фаза 2 на FCS-семантике, не текстовый матч;
    `L:` (коридор строк) работает для любого файла сразу.
  trade_off: >-
    Нужны две части установки (расширение + сборка резолвера) и .NET на машине разработчика;
    зато одна грамматика якорей с CDP, семантическое разрешение через Roslyn/XML и ноль
    дублирования правил в TS.

alternatives:
  - id: scriptableide-host
    option: Строить резолвер на `Cdp.ScriptableIde` (как это делает CDP).
    why: >-
      Оверкилл: тянет IDE-сессионный слой ради DocumentLink-провайдера; якорям нужен только
      разбор провода и локальный семантический резолв, которые уже лежат в пакетах Anchors/Relations.
  - id: ts-regex-resolver
    option: Реализовать разбор провода и поиск символов в самом расширении (TS/regex).
    why: >-
      Второй диалект грамматики якорей и текстовый матч вместо семантики — расходится с CDP
      и ломает правило одного языка якорей.
  - id: csharp-lsp-only
    option: Ограничиться переходом через C# Dev Kit / OmniSharp LSP.
    why: >-
      Не понимает якоря как якоря (member/line/diagnostics-форму), не покрывает XML/razor,
      не даёт кликабельных ссылок прямо в ADR-документе.

invariants:
  - id: anchors.single-grammar-source
    rule: >-
      Расширение и резолвер не парсят и не форматируют скобочный провод и не резолвят
      символы собственным кодом — разбор, классификация семей и разрешение идут из пакетов
      AIGuiders.Platform.LanguageIntelligence.Anchors и ...Execution.LanguageIntelligence.Relations
      (и языковых резолверов); в TS нет второй реализации грамматики.
    enforcement: review
  - id: anchors.no-scriptableide-dependency
    rule: >-
      Резолвер якорей не ссылается на Cdp.ScriptableIde и не поднимает IDE-сессию.
    enforcement: review
  - id: anchors.correspondence-and-nav-from-library
    rule: >-
      Обратный/прямой маппинг код ↔ документ и навигационные оси идут из
      `Execution.Documentation.Correspondence.*` и `...LanguageIntelligence.Relations`; своих
      карт соответствий, парсинга ссылок и nav-провода в расширении нет.
    enforcement: review
  - id: anchors.yaml-and-wire-same-path
    rule: >-
      YAML-якорь code_correspondence и инлайн скобочный провод разрешаются одним путём —
      через BracketAnchorRouter и CodeEditResolveAxes; отдельного разбора YAML-якорей в обход
      осей нет.
    enforcement: test
  - id: anchors.no-text-match-for-symbols
    rule: >-
      Разрешение member/символа семантическое (Roslyn C#/XML, фаза 2 — FCS для F#); текстовая
      игла T: — только явная ось, не запасной способ поиска символов.
    enforcement: review

supersedes: []
superseded_by: []
depends_on: []
related: []
code_correspondence:
  anchors: []
---

## Носители якорей

| Носитель | Пример | Кто разбирает |
|---|---|---|
| YAML ADR v2 | `code_correspondence.anchors[].anchor {family, file, member}` | резолвер: проекция в `CodeEditResolveAxes` |
| Скобочный провод | `[F:file.cs;M:Foo]`, `[F:file.fs;L:42]`, `T:` | `BracketAnchorWire` (через `BracketReader`) |
| Скобочный провод navigation | оси `Command:`/`Go:`/`Solution:` (`NavResolveAxes`) | `BracketAnchorWire` + `BracketAnchorRouter` |
| Соответствие doc ↔ code | YAML `code_correspondence`, ссылки ADR | `Execution.Documentation.Correspondence.*` |

## Почему библиотека, а не ScriptableIde

- `AIGuiders.Platform.LanguageIntelligence.Anchors` — `BracketAnchorWire`: parse/classify/format
  провода, `Family:` и алиасы осей, family `code/xml/navigation`.
- `AIGuiders.Platform.Execution.LanguageIntelligence.Relations` — `BracketAnchorRouter`,
  `IBracketAnchorLanguageResolver`, `CodeEditResolveAxes`, `AnchorTextResolution`.
- `AIGuiders.Platform.Execution.Language.CSharp.Relations` — `CSharpBracketAnchorResolve`
  (локальный Roslyn-парс, без MSBuild) и его resolver.
- `AIGuiders.Platform.Execution.Language.Xml.Relations` — `XmlBracketAnchorResolve`.
- `AIGuiders.Platform.Execution.Documentation.Correspondence.{Core,Resolve,Reverse,Workspace}` —
  `CorrespondenceResolver` (вперёд: файл → фича/ADR), `DocReverseAnchorResolver` (обратно:
  тело ADR → код), `CorrespondenceDocResolve` (логические пути доков).
- `Execution.Documentation.Relations.DocSymbolAnchorResolver` — якоря family `doc` по
  каталогу символов.

## Фазы

| Фаза | Объём |
|---|---|
| v1 | VS Code: документы + ссылки/CodeLens, резолвер на C#/XML якорях, `L:` для любых файлов |
| v2 | F# `M:` на FCS-семантике; navigation-якоря и family `doc`; обратный маппинг код → ADR; Visual Studio VSIX на том же резолвере; диагностика битого якоря |

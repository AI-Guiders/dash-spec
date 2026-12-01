---
type: ADR
id: DASHSPEC-ADR-0144
title: "Эмиттеры книг документации (IDocBookEmitter) по образцу эмиттеров вьюх и тонкий рендер портала без CRUD-таблиц RadzenDataGrid"
status: "Proposed"
date: 2026-11-27
tags: [dashspec, adr, architecture, documentation, emitters, portal, doxygen, mkdocs]
language: ru-RU
relates:
  - DASHSPEC-ADR-0112
  - DASHSPEC-ADR-0138
  - DASHSPEC-ADR-0140
  - DASHSPEC-ADR-0142
  - DASHSPEC-ADR-0143
  - DASHSPEC-ADR-0145
---

# DASHSPEC-ADR-0144: Эмиттеры книг документации (`IDocBookEmitter`) и книжный рендер портала

## Context

Во всех подсистемах `DashSpec` действует единый паттерн **«Типизированный подграф в ядре → Подключаемый эмиттер → Тонкий стек рендера»** (`document.DataFlow` → `ManagedViewsEmitter` / `SqlDialectResolver`; `document.WiringGraph.RowTypes` → `TypedRowsCompiler`; `SlotPlane` → `IRenderStack`).

В портале документации (`RadzenDocPortal.razor`, ~720 строк) этот паттерн был нарушен: страницы книги собирались вручную в Razor из CRUD-компонентов админки (`RadzenPanelMenu`, `RadzenDataGrid`, `RadzenBadge`) с десятками условных ветвлений `if`. Из-за этого левое дерево разваливалось на многострочные переносы, а таблицы символов и проза выглядели как табличный CRUD, а не как книга документации.

## Decision

1. **Контракт эмиттеров книги документации (`IDocBookEmitter`):**
   Поверх скомпилированной книги (`DashSpecCompiledBook` + `ResolvedDocumentation` + `WiringGraph`) вводятся целевые эмиттеры:
   - **`HtmlDocBookEmitter`:** на этапе компиляции книги превращает каждый узел (главу, подсекцию, символ, таблицу его дочерних узлов `Children`, сигнатуру, теги и ссылки `ReferencedSymbols`) в готовый книжный HTML (`RenderedHtml`) и список секций оглавления (`TocEntries`).
   - **`MarkdownDocBookEmitter` / `DoxygenDocBookEmitter` (`dsc doc --format markdown | mkdocs | doxygen`):** эмитирует ту же книгу из того же графа для внешних корпоративных порталов документации (Doxygen, MkDocs Material).
2. **Тонкий рендер трёх слотов (`[ tree:2 article:7 toc:2 ]`) в `DashSpec.Plugin.Portal.{Radzen,Builtins}`:**
   - Из портала полностью удаляются `RadzenDataGrid`, `RadzenPanelMenu` и технические капсовые бейджи (`DOXYGEN_DOC`, `PAGE OVERVIEW`).
   - Слот `tree` рендерит компактное дерево навигации `.dox-nav-*` (по умолчанию раскрыта только активная ветка; счётчик узлов выводится отдельным бейджем `.dox-nav-count` справа).
   - Слот `article` выводит готовый `RenderedHtml` выбранного узла (и `<DashSpecEmbeddedReport />`, если у страницы задан `report`).
   - Слот `toc` рендерит готовый список `TocEntries` текущего узла без дублирования заголовка `<h1>`.

## Consequences

- `RadzenDocPortal.razor` и `BuiltinsDocPortal.razor` сокращаются в несколько раз и освобождаются от бизнес-логики обхода графа и десятков `if`.
- Внутренний портал `/help` и внешний CLI `dsc doc` используют единую систему эмиттеров `IDocBookEmitter`.

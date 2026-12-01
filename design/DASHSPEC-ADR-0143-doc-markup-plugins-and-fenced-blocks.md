---
type: ADR
id: DASHSPEC-ADR-0143
title: "Плагинный конвейер нотаций разметки документации (DocMarkupBridge, Markdig, KaTeX) и диспетчеризация fenced-блоков"
status: "Accepted"
date: 2026-11-27
tags: [dashspec, adr, architecture, documentation, plugins, markdig, katex, latex, fenced-blocks]
language: ru-RU
relates:
  - DASHSPEC-ADR-0005
  - DASHSPEC-ADR-0138
  - DASHSPEC-ADR-0142
  - DASHSPEC-ADR-0144
  - DASHSPEC-ADR-0145
---

# DASHSPEC-ADR-0143: Плагинный конвейер нотаций разметки (`DocMarkupBridge`, `Markdig`, `KaTeX`) и fenced-блоки

## Context

Внутри `///`-комментариев и модулей `module documentation <id>` используются вложенные нотации — **Markdown**, **математические формулы LaTeX** (`$...$`, `$$...$$`, ` ```math `) и **примеры кода** (` ```ds `, ` ```sql `).

Самописный `CreoleSubset` склеивал многострочные списки (`- ...`) в одну строку и не поддерживал таблицы, fenced-блоки и математические формулы LaTeX. При этом ядро `DashSpec.Modeling.Parse` должно оставаться свободным от сторонних пакетов разметки, а обработка модулей должна происходить один раз на этапе компиляции (по аналогии с мостом клавиатурных нотаций `HotkeyGestureNormalizer.registerExternalParser`).

## Decision

1. **Compile-time мост `DocMarkupBridge` в `DashSpec.Modeling.Parse`:**
   - В `DashSpecDocumentation.fs` вводится точка расширения `DocMarkupBridge.registerExternalCompiler`, которая во время `UnitImport` преобразует текст докблока (после разрешения `@text(key)` из `module texts`) в скомпилированный `RenderedHtml` на узле `DashSpecSymbolDoc`.
2. **Поддержка прозы и fenced-блоков внутри `page ... end page` и `section ... end section`:**
   - В `module documentation <id>` допускается запись многострочной прозы и fenced-блоков непосредственно внутри тел `page` и `section`, чтобы автору методологии не приходилось предварять каждую строку большой формулы префиксом `///`.
3. **Диспетчеризация fenced-блоков (` ```<tag> ... ``` `) по плагинам нотаций:**
   - **` ```math `, ` ```latex `, ` ```tex `** (а также `$$...$$` и инлайновые `$...$`) → обрабатываются математическим плагином (`KaTeX`) и компилируются в `<div class="dox-math-block math">...</div>` / `<span class="dox-math-inline math">...</span>`;
   - **` ```ds `, ` ```dashspec `** → подсвечиваются встроенным классификатором токенов `DashSpecSyntaxClassifier` (`DashSpec.Modeling.Parse.Syntax`) по грамматике языка `DashSpec`;
   - **` ```mermaid `** → блоки графов потоков и связей;
   - **` ```sql `, ` ```toml `, ` ```bash `** → кодовые блоки с бейджем языка.
4. **Render-time подключение через `IDashSpecPlugin`:**
   - Плагин разметки и математики регистрирует конвейер `Markdig` (`UseAdvancedExtensions()` + `UseMathematics()`) и монтирует `HeadComponent` / `ScriptsComponent` с ассетами `KaTeX`.

## Consequences

- Модули обрабатываются плагинами разметки (`Markdig`, `KaTeX`, `DashSpecSyntaxClassifier`) один раз при компиляции в `document.ResolvedDocumentation`.
- Ядро `DashSpec.Modeling.Parse` остаётся чистым от внешних зависимостей.

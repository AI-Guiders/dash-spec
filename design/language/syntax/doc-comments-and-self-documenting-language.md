---
type: ADR
schema_version: 2
title: "Документирующие комментарии (/// Markdown Doc Comments), i18n через module texts и генератор самодокументируемой спецификации (dsc doc & /help)"
description: >-
  Документация объявления пишется Markdown-комментарием `///` над ним, попадает из единого AST в
  типизированную модель с переводами через `module texts` и оттуда — в `/help`, CLI `dsc doc` и
  подсказки Studio, без дублирования между ними.
status: accepted
implementation: >-
  Реализовано: TokenKind.DocComment (Lexing/TokenKind.fs) и разбор `///` в лексере
  (Lexing/DashSpecLexer.fs; там же подстановка `@text(...)`); DashSpecAst.collectLeadingDocs
  (Syntax/DashSpecAst.fs) привязывает непрерывные строки `///` к следующему не-trivia узлу
  контейнера — не только к перечисленным в тексте видам узлов; пустая строка сбрасывает
  накопленный комментарий. Модель DashSpecSymbolDoc — Syntax/DocumentationTypes.fs (Target, Title,
  Namespace, Signature, Markdown, Children и др.), экстрактор DashSpecDocumentationExtractor
  (`extractFromTree`, `extractFromText`, `indexBySymbol`) — Syntax/DashSpecDocumentation.fs;
  документация модуля и импортированных юнитов сохраняется в DashboardDocument.Documentation и
  SectionModuleContent.Documentation (Document/DocumentTypes.fs, Document/DashboardComposer.fs);
  компиляцию отчёта ведут DocumentProjector и DashboardComposer. Локализация —
  DocumentationGrammarChildren.resolveLocalizedMarkdown (`<kind>.<id>.doc`, `<id>.doc`,
  `@text(...)`). Модель читают CLI `dsc doc` (src/DashSpec.Cli/Program.cs), генератор
  DashSpecDocGenerator (BuildStdlibCatalog, BuildWorkspaceCatalog, BuildDocumentationBook,
  RenderMarkdown), DashSpecEditorIntelligence.GetCompletions и
  StudioGraphAndLspBuilder.BuildHoverInfoAsync. Не внедрено: страница `/help`
  (src/DashSpec.Surface.Blazor/Components/Pages/Help.razor) — статический текст с вкладками
  «Пользователь» и «Администратор»; документацию из DashSpecDocGenerator она не читает. Тест на
  книгу документации есть (`Stdlib_hotkeys_and_manual_compile_into_documentation_book`,
  tests/DashSpec.Execution.Compilation.Tests/ReportCompilerTests.cs; каталоги — в
  DashSpecAssembledDiagnosticsTests.cs); тестов на лексер `///`, collectLeadingDocs и
  локализацию документации не найдено.
language: ru-RU
tags: [dashspec, adr, language, syntax, documentation, markdown, stdlib, i18n]

dod:
  domain: language
  object: syntax
  decision: doc-comments-and-self-documenting-language

boundaries:
  why: >-
    1) Потребность в самодокументируемом языке и каталогах отчётов. DashSpec уже описывает сам
    себя через встроенные декларативные модули `stdlib` (`stdlib/units/units.ds`,
    `stdlib/transforms/**/*.ds`, `stdlib/presentation/*.ds`, `stdlib/types/*.ds`,
    `stdlib/rules/rules.ds`, `stdlib/monitoring/*.ds`), а пользовательские каталоги состоят из
    модульных `.ds`-файлов (`types`, `flow`, `diagram`, `layout`, `section`, `dashboard`). Однако
    комментарии `//` и `/* ... */` оставались безымянным синтаксическим мусором (`trivia`), не
    попадающим ни в конвейер компиляции, ни в Studio LSP (Hover / Completion), ни в
    пользовательскую справку `/help`. 2) Markdown вместо XML и связка с `module texts` для
    мультиязычности (i18n). XML-разметка (`<summary>`) избыточна для декларативного языка
    спецификаций: авторы и аналитики пишут документацию на чистом Markdown. В DashSpec уже есть
    штатный механизм локализации через `module texts` (`language = "ru-RU"` / `"en-US"`), где по
    ключу цели (`target | label`) переопределяются заголовки и сообщения правил. Документирующие
    комментарии должны органично поддерживать переводы через `module texts` без дублирования
    `.ds`-модулей.
  when: >-
    Применяется к документированию объявлений языка — модулей stdlib и пользовательских
    `.ds`-модулей — и к показу этой документации в `/help`, CLI `dsc doc` и Studio.
  where:
    include:
      - src/DashSpec.Modeling.Parse/Lexing/DashSpecLexer.fs
      - src/DashSpec.Modeling.Parse/Lexing/TokenKind.fs
      - src/DashSpec.Modeling.Parse/Syntax/DashSpecAst.fs
      - src/DashSpec.Modeling.Parse/Syntax/DashSpecDocumentation.fs
      - src/DashSpec.Modeling.Parse/Syntax/DocumentationTypes.fs
      - src/DashSpec.Modeling.Parse/Syntax/DocumentationGrammarChildren.fs
      - src/DashSpec.Modeling.Parse/Document/DashboardComposer.fs
      - src/DashSpec.Execution.Compilation/DashSpecDocGenerator.cs
      - src/DashSpec.Execution.Compilation/DashSpecEditorIntelligence.cs
      - src/DashSpec.Cli/Program.cs
      - src/DashSpec.Surface.Blazor/Components/Pages/Help.razor
      - src/DashSpec.Presentation/Components/RichTextView.razor
      - plugins/DashSpec.Plugin.Studio/Services/StudioGraphAndLspBuilder.cs
      - tests/DashSpec.Execution.Compilation.Tests/ReportCompilerTests.cs
    exclude: []

decision:
  what: >-
    1) Лексер и поверхностное синтаксическое дерево. В `TokenKind` вводится отдельный вид токена
    `TokenKind.DocComment`: три слэша `///` в начале строки (но не `////`) распознаются как
    `DocComment`; `//` и `////` остаются обычным `TokenKind.LineComment`. Для грамматики и
    парсеров блоков `DocComment` остаётся прозрачным (`isTrivia = true`), поэтому документирующие
    комментарии пишутся над любым объявлением без изменения грамматических правил. В `DashSpecAst`
    функция `collectLeadingDocs (root: DashSpecAstNode)` обходит дерево контейнеров и собирает
    непрерывно идущие строки `DocComment` перед каждым семантическим узлом контейнера
    (`ModuleDeclaration`, `BlockDeclaration`, `CardReference`, `TypeFieldDeclaration`,
    `PropertyAssignment`, `PortDeclaration`, `TableRowDeclaration` и другими узлами членов),
    очищая префикс `///` и склеивая строки в чистый Markdown-блок. 2) Локализация (i18n) документации через `module texts`, два способа: внешнее
    переопределение — в таблицах `module texts` любая цель вида `<kind>.<id>.doc` или `<id>.doc`
    задаёт локализованный Markdown-текст документации для соответствующего языка интерфейса;
    встроенная ссылка — если внутри `///` встречается `@text(some.key)`, резолвер документации
    подставляет значение `some.key` из активного `module texts` для выбранной культуры. 3) Встраивание в конвейер
    компиляции: в `DashSpec.Modeling.Parse.Syntax` добавляется типизированная модель
    документации `DashSpecSymbolDoc` (`Target`, `Kind`, `Id`, `Title`, `Namespace`, `Signature`,
    `Markdown`, `Children : DashSpecSymbolDoc[]`) и экстрактор `DashSpecDocumentationExtractor`; при
    компиляции отчёта (`DocumentProjector` / `DashboardComposer`) извлечённая документация
    модуля и его импортированных юнитов сохраняется прямо в скомпилированный
    `DashboardDocument.Documentation : IReadOnlyDictionary<string, DashSpecSymbolDoc>`. 4)
    Генератор документации `DashSpecDocGenerator`: `BuildStdlibCatalog` собирает полную
    самодокументируемую модель по всем встроенным ресурсам `stdlib/**/*.ds`; `BuildWorkspaceCatalog`
    — по всем `.ds`-модулям пользовательского каталога; `RenderMarkdown` рендерит чистый
    Markdown-документ с оглавлением, таблицами полей/портов/параметров и описаниями из `///`. CLI
    `dsc doc [<dir>] [--stdlib] [--out <file.md>] [--lang <ru-RU|en-US>]` генерирует
    Markdown-справочник по `stdlib` и/или указанному каталогу в консоль или файл. Интерактивная
    страница `/help` (`DashSpec.Surface.Blazor`): вкладки «Справочник языка (Stdlib)» и «Каталог
    отчётов» рендерят документацию динамически из `DashSpecDocGenerator` (через `<RichTextView />` и
    карточки символов) — справка по языку и по текущему каталогу всегда актуальна. Studio LSP:
    `StudioGraphAndLspBuilder.BuildHoverInfoAsync` и `DashSpecEditorIntelligence.GetCompletions`
    подтягивают Markdown-документацию (`///`) и сигнатуру символа — для `stdlib` (трансформации,
    пресеты, виды модулей) и для пользовательских модулей, типов, потоков, карточек и фильтров.
  trade_off: ""

alternatives:
  - id: xml-doc-comments
    option: XML-разметка (`<summary>`) в документирующих комментариях.
    why: >-
      Избыточна для декларативного языка спецификаций: авторы и аналитики пишут документацию на
      чистом Markdown.

invariants:
  - id: doc-comments.triple-slash-is-doc-comment
    rule: >-
      Три слэша `///` в начале строки (но не `////`) — `TokenKind.DocComment`; `//` и `////`
      остаются обычным `LineComment`.
    enforcement: manual
  - id: doc-comments.transparent-to-grammar
    rule: >-
      `TokenKind.DocComment` — trivia: грамматика и парсеры блоков его не видят, документацию
      можно писать над любым объявлением.
    enforcement: manual
  - id: doc-comments.i18n-via-module-texts
    rule: >-
      Локализация документации — через `module texts`: цель `<kind>.<id>.doc` или `<id>.doc`
      либо ссылка `@text(<key>)` внутри `///`; без дублирования `.ds`-модулей и без изменения
      синтаксиса модулей.
    enforcement: manual
  - id: doc-comments.single-source-of-truth
    rule: >-
      `/help`, CLI `dsc doc` и подсказки Studio читают одну модель документации из AST и
      конвейера компиляции; дублирования между ними нет.
    enforcement: manual
  - id: doc-comments.docs-stored-in-compiled-document
    rule: >-
      Извлечённая документация сохраняется в скомпилированном документе
      (`DashboardDocument.Documentation`) вместе с документацией импортированных юнитов.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/syntax/unified-graph-pipeline-and-typed-ast
    kind: extends
  - target: language/construct/pluggable-compiler-microkernel-and-value-types
    kind: extends
  - target: compiler/modeling-execution/split-fsharp
    kind: complements
  - target: language/document/import-namespaces
    kind: complements
  - target: language/syntax/declarative-syntax-grammar-graph
    kind: complements
  - target: compiler/stdlib/presentation-presets
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Lexing/DashSpecLexer.fs
        member: DashSpecLexer
      role: enforces
      invariants: [doc-comments.triple-slash-is-doc-comment]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Lexing/TokenKind.fs
        member: DocComment
      role: subject
      invariants:
        - doc-comments.triple-slash-is-doc-comment
        - doc-comments.transparent-to-grammar
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/DashSpecAst.fs
        member: DashSpecAst.collectLeadingDocs
      role: enforces
      invariants: [doc-comments.transparent-to-grammar]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/DashSpecDocumentation.fs
        member: DashSpecDocumentationExtractor.extractFromTree
      role: enforces
      invariants: [doc-comments.single-source-of-truth]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/DashSpecDocumentation.fs
        member: DashSpecDocumentationExtractor.indexBySymbol
      role: subject
      invariants: [doc-comments.docs-stored-in-compiled-document]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Syntax/DocumentationGrammarChildren.fs
        member: DocumentationGrammarChildren
      role: enforces
      invariants: [doc-comments.i18n-via-module-texts]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Document/DashboardComposer.fs
        member: DashboardComposer
      role: subject
      invariants: [doc-comments.docs-stored-in-compiled-document]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/DashSpecDocGenerator.cs
        member: DashSpecDocGenerator.BuildStdlibCatalog
      role: enforces
      invariants: [doc-comments.single-source-of-truth]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/DashSpecDocGenerator.cs
        member: DashSpecDocGenerator.RenderMarkdown
      role: enforces
      invariants: [doc-comments.single-source-of-truth]
    - anchor:
        family: code
        file: src/DashSpec.Cli/Program.cs
        member: Doc
      role: subject
      invariants: [doc-comments.single-source-of-truth]
    - anchor:
        family: code
        file: src/DashSpec.Surface.Blazor/Components/Pages/Help.razor
        member: Help
      role: subject
      invariants: [doc-comments.single-source-of-truth]
    - anchor:
        family: code
        file: src/DashSpec.Presentation/Components/RichTextView.razor
        member: RichTextView
      role: subject
      invariants: [doc-comments.single-source-of-truth]
    - anchor:
        family: code
        file: src/DashSpec.Execution.Compilation/DashSpecEditorIntelligence.cs
        member: DashSpecEditorIntelligence.GetCompletions
      role: subject
      invariants: [doc-comments.single-source-of-truth]
    - anchor:
        family: code
        file: plugins/DashSpec.Plugin.Studio/Services/StudioGraphAndLspBuilder.cs
        member: StudioGraphAndLspBuilder.BuildHoverInfoAsync
      role: subject
      invariants: [doc-comments.single-source-of-truth]
    - anchor:
        family: code
        file: tests/DashSpec.Execution.Compilation.Tests/ReportCompilerTests.cs
        member: Stdlib_hotkeys_and_manual_compile_into_documentation_book
      role: enforces
      invariants: [doc-comments.single-source-of-truth]
---

## Цели локализации в `module texts`

| Цель | Что задаёт |
|------|------------|
| `transform.round.doc` | Документация трансформации `round` для языка интерфейса этой таблицы |
| `card.working_set_chart.doc` | Документация карточки |
| `type.TelemetryQueryRow.doc` | Документация типа |
| `unit.section.doc` | Документация вида юнита |
| `@text(some.key)` внутри `///` | Встроенная ссылка на ключ из активного `module texts` |

## CLI

```text
dsc doc [<dir>] [--stdlib] [--out <file.md>] [--lang <ru-RU|en-US>]
```

Сейчас: страница `/help` (`src/DashSpec.Surface.Blazor/Components/Pages/Help.razor`) — статический
текст с вкладками «Пользователь» и «Администратор»; динамический справочник из
`DashSpecDocGenerator` на ней не внедрён — модель документации читают CLI `dsc doc` и Studio
(Hover, Completion).

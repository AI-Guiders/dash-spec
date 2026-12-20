---
type: ADR
schema_version: 2
title: "Phrase templates and document scopes"
description: >-
  A plugin declares a phrase pattern with typed slots for a fixed document scope; Core matches
  phrase lines with its own matcher, and the document skeleton stays Core.
status: accepted
implementation: >-
  Implemented. `PhraseScopes`, `PhraseTemplateDescriptor`, `PhraseSlotDescriptor` and
  `ScopeContributorDescriptor` are in DashSpec.Abstractions (`PhraseTemplateDescriptors.cs`);
  plugins register through `IDashSpecContributorRegistry.AddPhraseTemplate` and
  `AddScopeContributor`; `ScopeBuiltinPlugin` registers the built-in scopes `card`, `card.on_click`
  and `card.extension` — there is no `report` scope contributor, and the constant
  `PhraseScopes.Button = "card.button"` is declared but used by no contributor or template.
  `PhraseLineReader.readLineTokens` and `PhraseTemplateMatcher.tryMatchAny` match lines (the first
  matching template wins); `invoke` / `run` and a matched phrase parse into
  `CardClickEffect.InvokeHandler(handlerId, args)`. Scope contributors are metadata: no parser
  reads them; scope ids, templates and handlers are exported by
  `DashSpecContributorRegistry.BuildCapabilities` to `/diagnostics/capabilities`. Parse-time
  checks exist for an unknown `invoke` / `run` handler (`CardClickParser.validateKnownHandler`
  against the registered handlers) and for an unrecognized phrase in an `on click` block; the lint
  rules of the text (unknown phrase, ambiguous template overlap, handler not in
  `extensions { use }`) are not in the code. Tests — `PhraseTemplateTests`.
language: en-US
tags: [dashspec, adr, phrase]

dod:
  domain: language
  object: phrase
  decision: templates-and-scopes

boundaries:
  why: >-
    Extension plugins register blocks and handlers, but line-level UX (`run`, custom phrases)
    needs a SpecFlow-style surface: a plugin declares a pattern, and Core matches phrase lines
    inside fixed scopes — without a plugin-owned lexer. The plugin-kernel decision
    (plugins/plugin-kernel/families-and-microkernel-host) rejects full node ownership (a
    `ReportScopePlugin` that replaces the Core `report`): the document skeleton stays Core, and
    plugins extend the contents of known containers.
  when: >-
    Applies to phrase and effect lines inside whitelisted scopes. In v1 only the built-in scopes
    exist; new top-level containers (e.g. `report { actions { … } }`) require a scope contributor
    plugin plus an ADR and are rare.
  where:
    include:
      - src/DashSpec.Abstractions/Plugins/PhraseTemplateDescriptors.cs
      - src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
      - src/DashSpec.Modeling.Parse/Phrase/PhraseTemplateMatcher.fs
      - src/DashSpec.Modeling.Parse/Phrase/PhraseLineReader.fs
      - src/DashSpec.Modeling.Parse/Card/CardClickParser.fs
      - src/DashSpec.Composition/Plugins/Builtins/ScopeBuiltinPlugin.cs
      - src/DashSpec.Composition/Plugins/DashSpecContributorRegistry.cs
      - tests/DashSpec.Core.Tests/PhraseTemplateTests.cs
    exclude: []

decision:
  what: >-
    Document scopes are the Core skeleton: each scope is a container in which phrase and effect
    lines are recognized — `card` for the card container, `card.on_click` for
    `on click … end click`, `card.extension` for extension blocks on the card; the Core `report`
    containers are planned as a scope, and no `report` scope contributor is registered. A plugin
    registers a pattern, its slots and a handler for a scope; the Core `PhraseTemplateMatcher`
    matches the phrase line, with no custom tokenizer. Slots are `{name}` and `{name}?` (optional);
    there are no expressions. `invoke` and `run` are first-class inside `on click … end click` and
    both parse into `CardClickEffect.InvokeHandler(handlerId, args)`. The scope-contributor family
    is metadata in v1: `ScopeContributorDescriptor` documents the container and its Core keywords
    and is exported to `/diagnostics/capabilities`; parse hooks for new containers are a
    follow-up.
  trade_off: ""

alternatives:
  - id: plugin-owned-lexer
    option: Plugin-owned lexer.
    why: >-
      Greenspun; inconsistent specs.
  - id: full-card-scope-plugin
    option: A full `CardScopePlugin` owning `card { }`.
    why: >-
      Breaks the predictable skeleton.
  - id: arbitrary-regex-per-plugin
    option: Arbitrary regex `(.*)` per plugin.
    why: >-
      A zoo of patterns; typed slots only.
  - id: phrase-lines-anywhere
    option: Phrase lines anywhere in the file.
    why: >-
      Scope whitelist only.

invariants:
  - id: phrase-template.core-matcher-no-plugin-lexer
    rule: >-
      Phrase lines are matched by the Core `PhraseTemplateMatcher` against the plugin's pattern; a
      plugin owns no lexer.
    enforcement: manual
  - id: phrase-template.scope-whitelist
    rule: >-
      Phrase lines are recognized only inside whitelisted scopes; a phrase line elsewhere in the
      file is not matched.
    enforcement: manual
  - id: phrase-template.typed-slots-only
    rule: >-
      Slots are `{name}` and `{name}?` of a slot kind; there are no expressions and no arbitrary
      regex per plugin.
    enforcement: manual
  - id: phrase-template.skeleton-stays-core
    rule: >-
      The document skeleton stays Core: a plugin does not own a Core container such as `card { }`;
      a new top-level container requires a scope contributor plugin plus an ADR.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/extension-block/plugins
    kind: extends
  - target: plugins/plugin-kernel/families-and-microkernel-host
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Phrase/PhraseTemplateMatcher.fs
        member: PhraseTemplateMatcher.tryMatchAny
      role: enforces
      invariants:
        - phrase-template.core-matcher-no-plugin-lexer
        - phrase-template.typed-slots-only
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardClickParser.fs
        member: CardClickParser
      role: subject
      invariants: [phrase-template.scope-whitelist]
    - anchor:
        family: code
        file: src/DashSpec.Abstractions/Plugins/PhraseTemplateDescriptors.cs
        member: PhraseScopes
      role: subject
      invariants: [phrase-template.scope-whitelist]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/Builtins/ScopeBuiltinPlugin.cs
        member: ScopeBuiltinPlugin
      role: enforces
      invariants: [phrase-template.skeleton-stays-core]
    - anchor:
        family: code
        file: tests/DashSpec.Core.Tests/PhraseTemplateTests.cs
        member: PhraseTemplateTests
      role: enforces
      invariants: [phrase-template.core-matcher-no-plugin-lexer]
---

## Document scopes (Core skeleton)

| Scope id | Container | Phrase / effect lines |
|----------|-----------|------------------------|
| `card` | `card <id> as "…"` | Core keywords of the card in the descriptor: `bind`, `diagram`, `datasource`, `on click`, `place`, `presentation` (metadata; `datasource` is not parsed on a card) |
| `card.on_click` | `on click … end click` | `show`, `set`, `add`, `drill`, `goto`, `focus`, `invoke`, `run`, plugin phrases |
| `card.extension` | extension blocks on card | generic `{ key = value }` ([language/extension-block/plugins](../extension-block/plugins.md)) |
| `report` | — | planned for the Core report containers; no `report` scope contributor is registered |

New top-level containers (e.g. `report { actions { … } }`) — **scope contributor** plugin + ADR;
rare.

## Phrase templates (plugin)

Plugin registers **pattern + slots + handler** for a scope:

```csharp
registry.AddPhraseTemplate(new PhraseTemplateDescriptor(
    "card_export",
    "csv_export",
    PhraseScopes.OnClick,
    "export card as {format} with delimiter {delimiter}",
    [new("format", PhraseSlotKind.Ident), new("delimiter", PhraseSlotKind.String)]));
```

Core **PhraseTemplateMatcher** matches a phrase line (no custom tokenizer). Slots: `{name}`,
`{name}?` (optional). **No expressions.**

## Core invoke / run (first-class)

Inside `on click … end click` (form verified by `tests/DashSpec.Core.Tests/PhraseTemplateTests.cs`):

```text
card c as "C"
on click
invoke drill_down(from = y, target = user_name)
run csv_export(format = csv, delimiter = ";")
export card as csv with delimiter ";"
end click
```

Parse → `CardClickEffect.InvokeHandler(handlerId, args)` for all three lines: `invoke` / `run`
take the handler id and named arguments, a phrase line takes them from the plugin template. An
unknown handler (when handlers are registered) and an unrecognized phrase are parse errors
(`CardClickParser`).

## Scope-contributor family (metadata v1)

`ScopeContributorDescriptor(PluginId, ScopeId, ContainerKeyword, ParentScopeId, CoreKeywords)`
documents the container and its Core keywords; no parser reads scope contributors. Scope ids,
templates and handlers are exported by `DashSpecContributorRegistry.BuildCapabilities` to
`/diagnostics/capabilities` (the text named `/dev/capabilities`). **Parse hooks for new
containers** — follow-up; v1 built-in scopes only. The constant `PhraseScopes.Button`
(`card.button`) is declared but used by no contributor or template.

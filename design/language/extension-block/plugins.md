---
type: ADR
schema_version: 2
title: "Extension blocks and plugins"
description: >-
  New keyword blocks and runtime logic come from extension plugins — a keyword plus a schema plus
  a handler, parsed generically by Core — instead of new card-level keywords in the Core grammar.
status: accepted
implementation: >-
  Implemented in part and under other names. There is no `IExtensionBlockPlugin`,
  `ExtensionBlockRegistry`, `IExtensionHostBuilder`, `IInteractionHandler` or `IActionPlugin`: a
  plugin registers an extension block, an interaction handler and an action handler through
  `IDashSpecContributorRegistry` (`AddExtensionBlock`, `AddInteractionHandler`, `AddActionHandler`),
  and the owned keywords form `ExtensionBlockKeywords` (default: `views`). The module block
  `extensions { use … }` and `extension <id> import from "<path>"` are parsed by
  `ModuleExtensionsParser`; the `[[extensions.load]]` manifest section was not found in the code.
  `set`, `goto`, `show`, `invoke` and `run` are core keywords of the `on click` scope, `invoke` /
  `run` parse into the `InvokeHandler` effect, and interaction handlers are registered by the
  built-in `OnClickDefaultPlugin`. Not found in the code: the lint rules, `extension.manifest.json`
  and the `/dev/capabilities` page. The `dotnet new dashspec-extension` template exists.
language: en-US
tags: [dashspec, adr, extension-block]

dod:
  domain: language
  object: extension-block
  decision: plugins

boundaries:
  why: >-
    The block grammar (language/document/authoring-layers) already assumes a block dispatcher: a
    new keyword is a new handler, and all handlers were hard-wired in Core/Host. In parallel,
    connectors were a DLL plus a TOML manifest (`[[plugins.load]]`) with a loader in Host; viz was
    `IVizPlugin` plus a registry with a monolithic render `switch` in Host
    (host/host/solid-ports-viz-registry); click was bounded effects `show` / `set` / `goto` in the
    Core parser (presentation/card-click/bounded-interactions), and the grammar grew with every
    UX variant. A way was needed to add new keyword blocks and runtime logic (buttons, export,
    custom selection) without a PR to the Core parser and without bloating the DSL into a
    mini-language: for a `logic` block one writes a Logic Plugin, and Host stays an orchestration
    shell.
  when: >-
    Applies to adding new keyword blocks and runtime logic without a PR to the Core parser and
    without bloating the DSL into a mini-language. Out of scope: hot reload of extension DLLs
    (non-goal for v1, same as connectors); `code = "…"` in the spec; extension blocks for
    `filter` / `datasource` (the data layer stays in Core for SQL compile and lint); a
    plugin-provided lexer or parser for a free sub-DSL.
  where:
    include:
      - src/DashSpec.Abstractions/Plugins/IDashSpecContributorRegistry.cs
      - src/DashSpec.Composition/Plugins/DashSpecContributorRegistry.cs
      - src/DashSpec.Modeling.Parse/Card/ExtensionBlockParser.fs
      - src/DashSpec.Modeling.Parse/Card/CardParser.fs
      - src/DashSpec.Modeling.Parse/Card/ModuleExtensionsParser.fs
      - src/DashSpec.Host/Plugins/DashSpecPluginLoader.cs
      - src/DashSpec.Surface.Blazor/Components/Dashboard/CardExtensionChrome.razor
    exclude: []

decision:
  what: >-
    Thin core, thick extensions: the document skeleton, data and query, navigation wiring (`set`,
    `goto`) and presentation data stay in Core; UX / actions (`buttons`, custom `on click`,
    `export`) and render backends are supplied by extension plugins, and Core gets no new
    card-level keyword without an ADR. An extension block is a keyword plus a schema plus a
    handler: Core parses `{ key = value … }` and nested `{ }` generically, the plugin supplies
    schema and semantics — never its own lexer or parser for a sub-DSL. Load and use are
    separate: a plugin is loaded from the TOML manifest and enabled per module by
    `extensions { use <id> }`; `import from "path"` is a dev override, and in committed specs it
    is a lint warning (CI may fail). Host does not grow a `switch` per block: it loads DLLs
    through a loader, dispatches through the registry and invokes handlers through ports, not
    concrete types. `set` / `goto` of `on click` remain built-in; the presentation effects
    (`show`, later `invoke <handler-id>`) move to a built-in extension. Product work is tiers
    A–C; a diagram kind (tier D) is an explicit platform change, not "just a plugin".
  trade_off: >-
    Consistency between product-specific extensions is harder to keep than with one Core grammar.
    This is a deliberate choice: the zoo of plugins is the responsibility of the team that
    connected them; the platform provides a contract, lint and discoverability, not one mega-DSL.

alternatives:
  - id: plugin-custom-tokenizer
    option: Plugin custom tokenizer / CSX.
    why: >-
      A mini-language of its own and a lint nightmare.
  - id: unlimited-keywords-without-use
    option: Unlimited keywords without `use`.
    why: >-
      Silent dependency on whatever DLL the host loaded.
  - id: every-interaction-in-core-grammar
    option: Every interaction in the Core grammar.
    why: >-
      The growth path of the click-interaction decision
      (presentation/card-click/bounded-interactions).
  - id: extension-blocks-for-filter-datasource
    option: "`extension` blocks for `filter` / `datasource`."
    why: >-
      The data layer stays in Core for SQL compile and lint.

invariants:
  - id: extension-block.core-keywords-need-adr
    rule: >-
      Core does not get new card-level keywords without an ADR; product teams add extension block
      plugins instead.
    enforcement: manual
  - id: extension-block.generic-parse-only
    rule: >-
      Core reads an extension block generically (`{ key = value … }` and nested `{ }`) with no
      plugin-specific tokenizer; the plugin supplies schema and semantics, not a grammar.
    enforcement: manual
  - id: extension-block.one-owner-per-keyword
    rule: >-
      One plugin owns one `BlockKeyword`; a duplicate registration is a startup error.
    enforcement: manual
  - id: extension-block.opt-in-use
    rule: >-
      A loaded plugin is active for a report only through `extensions { use <id> }`; there are no
      unlimited keywords without `use`.
    enforcement: manual
  - id: extension-block.no-arbitrary-paths-in-committed-specs
    rule: >-
      In production, extension DLLs come from the manifest whitelist only; `import from` in a
      committed spec is a lint warning (CI may fail).
    enforcement: manual
  - id: extension-block.no-code-in-spec
    rule: >-
      There is no `code = "…"` in the spec.
    enforcement: manual

supersedes: []
superseded_by: []
depends_on: []
related:
  - target: language/document/authoring-layers
    kind: extends
  - target: presentation/card-click/bounded-interactions
    kind: extends
  - target: plugins/viz/render-plugins
    kind: extends
  - target: data/connectors/as-plugins
    kind: extends
  - target: host/host/solid-ports-viz-registry
    kind: complements
  - target: language/card/display-vocabulary-no-as
    kind: complements
  - target: plugins/plugin-kernel/families-and-microkernel-host
    kind: complements

code_correspondence:
  anchors:
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/ExtensionBlockParser.fs
        member: ExtensionBlockParser.parse
      role: enforces
      invariants: [extension-block.generic-parse-only]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/CardParser.fs
        member: validateExtensionBlock
      role: subject
      invariants: [extension-block.generic-parse-only]
    - anchor:
        family: code
        file: src/DashSpec.Composition/Plugins/DashSpecContributorRegistry.cs
        member: DashSpecContributorRegistry.AddExtensionBlock
      role: enforces
      invariants: [extension-block.one-owner-per-keyword]
    - anchor:
        family: code
        file: src/DashSpec.Modeling.Parse/Card/ModuleExtensionsParser.fs
        member: ModuleExtensionsParser.parse
      role: enforces
      invariants: [extension-block.opt-in-use]
    - anchor:
        family: code
        file: src/DashSpec.Host/Plugins/DashSpecPluginLoader.cs
        member: DashSpecPluginLoader
      role: subject
      invariants: [extension-block.no-arbitrary-paths-in-committed-specs]
---

Примеры ниже — в синтаксисе на момент решения (`@tab … {`, `wiring { }`, `card … { }`); действующая
форма — `module dashboard <id>` / `module section <id>`, `connect { … }`, `card … end card`
(`language/document/authoring-layers`).

## Core and plugins: what stays where

| Слой | Остаётся в Core (stable) | Extension plugin (DLL) |
|------|--------------------------|-------------------------|
| Document skeleton | `@kind id`, `runtime`, `configuration`, `wiring`, `report` | — |
| Data & query | `filter`, `bind`, `datasource`, diagram **kind registry** (`line`, `bar`, …) | optional `IDiagramKindExtension` (tier C, rare) |
| Navigation wiring | `set <filter> from x\|y\|value`, `goto tab\|page` | — |
| Presentation data | `presentation`, `transform series`, library presets | — |
| UX / actions | built-in defaults only | `buttons`, custom `on click`, `export`, … |
| Render backend | built-in viz ids | `IVizRenderer` / `IVizPlugin` ([plugins/viz/render-plugins](../../plugins/viz/render-plugins.md)) |

Core **не** получает новые card-level keywords без ADR. Product teams добавляют **extension block
plugins**.

## Extension block = keyword + schema + handler

DLL реализует **`IExtensionBlockPlugin`** (Abstractions):

```csharp
public interface IExtensionBlockPlugin
{
    /// <summary>Stable plugin id, e.g. "acme-export".</summary>
    string Id { get; }

    /// <summary>DSL keyword this plugin owns, e.g. "buttons", "on click".</summary>
    string BlockKeyword { get; }

    /// <summary>Where the block may appear (Card, Report, Module, …).</summary>
    IReadOnlyList<ExtensionBlockScope> AllowedScopes { get; }

    /// <summary>Property/nested-block schema (same model as DiagramKindRegistry PropertySpec).</summary>
    IReadOnlyList<ExtensionBlockSpec> Schema { get; }

    /// <summary>Semantic validation after generic parse (cross-refs, required props).</summary>
    void Validate(ExtensionBlockNode node, ExtensionValidationContext ctx);

    /// <summary>Register host services, render fragments, action handlers.</summary>
    void Configure(IExtensionHostBuilder host);
}
```

**Generic parse:** Core `PropertyBlockParser` / block dispatcher читает `{ key = value … }` и
вложенные `{ }` **без** plugin-specific tokenizer. Plugin задаёт **schema + semantics**, не
произвольную грамматику.

## Load vs use

| Phase | Where | Meaning |
|-------|-------|---------|
| **Load** (deployment) | TOML manifest from `runtime { manifest = "…" }` | DLL on disk, plugin id, optional block keywords |
| **Enable** (authoring) | `extensions { … }` in module | opt-in: какие loaded plugins активны для этого report |

### TOML manifest (prod)

```toml
[[extensions.load]]
id = "acme-interactions"
assembly = "acme.Product.DashSpec.Interactions.dll"

[[extensions.load]]
id = "acme-export"
assembly = "acme.Product.DashSpec.Export.dll"
```

Paths resolve like connector plugins: `connectors/` / `extensions/` under Host base dir, or
rooted path in manifest.

### DSL module (author opt-in)

```text
@tab stakeholder {
  runtime { manifest = "demo-runtime.toml" }
  configuration { … }
  extensions {
    use acme-interactions
    use acme-export
  }
  wiring { … }
  report { … }
}
```

### Dev override (local path)

```text
extensions {
  extension buttons import from "plugins/acme.DashSpec.Buttons.dll"
  use acme-buttons
}
```

- **`import from "path"`** — dev / local override; **не** обязателен в prod spec.
- **`use <id>`** — enable plugin already loaded from manifest.
- Prod: только `use <id>`; arbitrary paths in committed `.dashspec` — **lint warning** (CI may
  fail).

Shorthand (optional v1.1):

```text
extensions {
  import buttons from "plugins/Buttons.dll"   # id inferred from plugin.Id
}
```

## Parse pipeline

```text
1. Read module skeleton → collect extensions { import | use }
2. Merge with TOML [[extensions.load]] → ExtensionPluginLoader (like ConnectorPluginLoader)
3. Build ExtensionBlockRegistry (keyword → plugin, id → plugin)
4. ParseBlockBody: known core keyword → core handler
                       known extension keyword → generic ExtensionBlockParser
                       unknown → error (+ hint: loaded extensions list)
5. Validate: core rules + plugin.Validate per ExtensionBlockNode
6. Compose IR → Host dispatches Configure() at startup + runtime handlers
```

If `extensions { import … }` appears **inside** module, loader runs **before** full parse of
`report` (prepass on module body or two-pass). Tab modules that only `use` ids from manifest —
single pass.

## Host role (minimal change per extension)

Host **не** ветвится `switch` на каждый новый block. Вместо этого:

| Concern | Host |
|---------|------|
| Load DLL | `ExtensionPluginLoader` |
| Registry | `ExtensionBlockRegistry` |
| Parse dispatch | Core calls registry |
| UI/runtime | `IExtensionHostBuilder` — register `RenderFragment`, `IInteractionHandler`, `IActionHandler` |
| Page orchestration | `DashboardPageController` invokes handlers through ports, not concrete types |

Новый block `buttons` → новая DLL + строка в manifest; **Host PR не нужен** (после v1
infrastructure).

Viz and action handlers may be registered **by the same extension plugin** or separate
`IVizPlugin` / `IActionPlugin` implementations in one assembly.

## Relationship to `on click`

The core navigation of the click-interaction decision
([presentation/card-click/bounded-interactions](../../presentation/card-click/bounded-interactions.md))
— `set`, `goto` — remains built-in: report wiring, lint without plugins.

**Presentation effects** (`show below list data from tooltip`, …) migrate to the **built-in
extension** `dashspec-on-click` (in-process, default enabled):

| v1 (today) | v2 (this decision) |
|------------|--------------------|
| `CardClickParser` hardcoded `show`/`set`/`goto` | `set`/`goto` — Core; `show`/`invoke` — extension handler |
| Grammar in Core | Same syntax; handler in `DashSpec.Extensions.OnClick` built-in DLL or in-process registration |

Products may **`use`** a custom interaction plugin and replace the default selection UX without
new Core keywords.

Syntax evolution (optional, same family as
[language/card/display-vocabulary-no-as](../../language/card/display-vocabulary-no-as.md)):

```text
on click {
  invoke selection-list
  set user_name from y
  goto page detail
}
```

`invoke <handler-id>` — extension effect; maps to the registered `IInteractionHandler`.

## Extension tiers (DX)

| Tier | Example | Core change | Plugin work |
|------|---------|-------------|-------------|
| **A** Action / chrome | `buttons { button export { … } }` | none | `IExtensionBlockPlugin` + `IActionHandler` |
| **B** Interaction | custom selection strip, drill panel | none | `IInteractionHandler` + optional block |
| **C** Viz backend | sparkline render | none | `IVizRenderer` ([plugins/viz/render-plugins](../../plugins/viz/render-plugins.md)) |
| **D** Diagram kind | sankey bindings | **ADR + kind registry** | `IDiagramKindExtension` co-developed with Core |

Default product work is **A–C**. Tier D — explicit platform change, not «just a plugin».

## Consistency and the «zoo»

Platform **does not** guarantee uniform UX across arbitrary third-party extensions. It **does**
guarantee:

1. **Keyword ownership** — one plugin per `BlockKeyword`; duplicate registration → startup error.
2. **Schema export** — each plugin embeds or ships `extension.manifest.json` (id, keyword,
   schema, version, abstractions semver).
3. **`dashspec lint`** — unknown block, missing `use`, schema violations, prod `import from` in
   git.
4. **`/dev/spec` + `/dev/capabilities` (dev)** — loaded plugins, keywords, handler ids.
5. **Abstractions semver** — plugins target `DashSpec.Abstractions` 1.x; Host/Core may stay 0.x.

**Governance (product team):**

- Prefer **one product extension assembly** (e.g. `acme.Product.DashSpec`) over N tiny DLLs until
  needed.
- Shared blocks (`buttons`, `export`) — internal package, not copy-paste per report.
- «Сделали зоопарк — сами виноваты» — acceptable; lint + catalog of **approved** extension ids for
  prod CI.

## Security

- No `code = "…"` in spec.
- Prod: extension DLLs from manifest whitelist only; no arbitrary `import from` in committed specs.
- Plugin `Configure` runs at Host startup with the same trust model as connector plugins
  ([data/connectors/as-plugins](../../data/connectors/as-plugins.md)).
- Hot reload extension DLL — **non-goal** v1 (same as connectors).

## Examples

### demo — export button (tier A)

```text
@tab stakeholder {
  runtime { manifest = "demo-runtime.toml" }
  extensions { use acme-export }
  report {
    card stakeholder_peak_apps {
      title = "№2 …"
      extensions {
        buttons {
          button csv {
            label = "Export CSV"
            on click run csv-export
          }
        }
      }
      on click { invoke selection-list }
      diagram demo_stakeholder_peak_apps_heatmap
      …
    }
  }
}
```

`buttons` block exists only when `acme-export` (or a plugin registering keyword `buttons`) is
enabled.

### Built-in default — no extra `use`

If Host registers the built-in `dashspec-on-click`, cards keep:

```text
on click {
  show below list data from tooltip selectable
  set usage_date from x
  goto tab detail
}
```

until migrated to the `invoke` form.

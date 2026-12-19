# DashSpec plugins

Host loads **capability plugins** — export, drill-down, selection chrome, extra diagram kinds — through `dash-spec.toml` and optional module opt-in (`extensions { use … }`). See [plugins/plugin-kernel/families-and-microkernel-host](../design/plugins/plugin-kernel/families-and-microkernel-host.md) and [language/extension-block/plugins](../design/language/extension-block/plugins.md).

Plugins are **not** tied to a product or customer name. A plugin registers **handlers** and **blocks** by capability id:

| Kind | Example ids | Role |
|------|-------------|------|
| **Action handler** | `csv_export` | Button / chrome action (export, download, …) |
| **Interaction handler** | `selection_list`, `drill_down` | Click UX (list below cell, filter+navigate, …) |
| **Phrase template** | `export card as {format} …` | SpecFlow-style line in `on click { }` |
| **Diagram / viz** | `heatmap`, `chartjs` | Data family + renderer |

Core keeps thin wiring (`set … from`, `goto tab|page`). Presentation and chrome come from plugins.

## Quick start

1. Implement `IDashSpecPlugin` (references **only** `DashSpec.Abstractions`).
2. Register contributors: blocks, action handlers, interaction handlers, …
3. Add `[[plugins.load]]` + bundle entry in TOML.
4. Opt in per module:

```text
@tab overview {
  runtime { manifest = "runtime.toml" }
  extensions {
    use card_export
  }
  report "Overview" {
    card peak {
      on click { invoke drill_down; set user from y; goto tab detail }
      buttons {
        export { label = "CSV"; action = csv_export }
      }
    }
  }
}
```

Use **underscores** in ids (`card_export`, `drill_down`, `csv_export`). Unquoted hyphens in DSL are parsed as relative-day suffixes.

## Bundles and tiers

| Tier | Meaning |
|------|---------|
| `core` | Always loaded (`on_click_default`, `viz_chartjs`, `viz_matrix_canvas`, …) |
| `extended` | Optional capability DLLs (`card_export`, …) |
| `product` | Rare third-party / bespoke DLLs (same contract, your bundle) |

`active_bundle` in runtime TOML (`[plugins]` section of `*-runtime.toml`).

## Control Center sections

The `/admin` route and navigation shell belong to `DashSpec.Plugin.Admin`. Host settings and other
plugins contribute their own sections through the same `IDashSpecContributorRegistry` API; the
page reads that registry, so there is no second section catalog. Section ids are unique without
regard to case, and registration order controls navigation order and the default section.

In `RegisterContributors`, register a Blazor component and its navigation metadata:

```csharp
registry.AddControlCenterSection(new ControlCenterSectionDescriptor(
    Id,
    "retention",
    "Retention",
    "Retention settings for this plugin",
    typeof(RetentionSettingsSection)));
```

`ControlCenterSectionDescriptor.Parameters` is optional and supplies component parameters when
needed. The section component owns its service dependencies. Host keeps the shared settings store,
global access middleware, and HTTP composition; domain plugins own their operational endpoints.

## Shipped with this repo

| Plugin id | Tier | Handlers / blocks |
|-----------|------|-------------------|
| `diagram_builtin` | core | diagram kinds: line, bar, heatmap, … |
| `on_click_default` | core | `selection_list`, `drill_down` |
| `viz_chartjs` … `viz_gantt_timeline` | core | one plugin per `render` id (see [plugins/viz/vertical-viz-plugins](../design/plugins/viz/vertical-viz-plugins.md)); assembly `DashSpec.Plugin.Viz.Builtins` |
| `card_export` | extended | block `buttons`; action `csv_export` |
| `card_views` | extended | block `views`; action `switch_view`; segmented diagram toggle |
| `dashspec_diagnostics` | extended | HTTP `/diagnostics/*` — load timings, connector ping, capabilities, UI load trace |

## Author diagnostics (`dashspec_diagnostics`)

Opt-in via bundle (no `extensions { use … }` in spec — host-level only). Useful for spec authors and ops when a dashboard hangs on load.

Add to runtime TOML `[[plugins.bundles]]` (must be under `[plugins]`, not root `[[bundles]]`):

```toml
[plugins]
active_bundle = "demo"

[[plugins.bundles]]
name = "demo"
plugins = [..., "dashspec_diagnostics"]
```

| Endpoint | Description |
|----------|-------------|
| `GET /diagnostics/load` | Timed pipeline: parse, library, field options, optional card SQL (`?cards=true`, `?entry=overview`) |
| `GET /diagnostics/load/ping` | Connector smoke test |
| `GET /diagnostics/load/last` | Last Blazor UI load trace |
| `GET /diagnostics/load/history` | Recent UI load traces |
| `GET /diagnostics/capabilities` | Merged plugin capabilities (same as former `/dev/capabilities`) |

Implement `IDashSpecEndpointContributor` to expose HTTP from a plugin DLL; Host maps routes after startup via `MapPluginEndpoints`.

## Card chrome (`views`, `buttons`)

Host renders extension blocks registered with `AddCardChrome` — plugin declares block schema + action handlers; UI lives in Host (`CardExtensionChrome`).

```text
extensions { use card_views }

card peak {
  views {
    default = heatmap
  views {
    default = heatmap
    line { label = "Line"; diagram = peak_line }
    heatmap { label = "Heatmap"; diagram = peak_heatmap }
  }
  }
  diagram peak_heatmap
  …
}
```

## Filter widgets

Core parses `filter … widget chips|combobox|select|day|range|top`. Host `FilterWidgetHost` dispatches to plugin RCL components via `FilterWidgetRegistry` (presentation/filter/widget-plugins). Built-in `filter_widgets_builtin` in `plugins/filter/DashSpec.Plugin.Filter.Builtins`. Toolbar placement uses `.dashlayout` `scope toolbar` (presentation/layout/toolbar-ref-and-layout-board) — same board model as tab cards. Weighted cells `[ D:1 P:3 ]` and filter `place { … }` override board spans (presentation/layout/board-weights-and-filter-place).

```text
filter field app_name on dbo.v.app as "Products" widget chips
```

`GET /diagnostics/capabilities` (with `dashspec_diagnostics` in bundle) lists the merged registry.

## Authoring

```csharp
public sealed class CardExportPlugin : IDashSpecPlugin
{
    public string Id => "card_export";
    public PluginTier Tier => PluginTier.Extended;

    public void RegisterContributors(IDashSpecContributorRegistry registry)
    {
        registry.AddExtensionBlock(new ExtensionBlockContributorDescriptor(
            Id, "buttons", ["Card"], ["label", "action"]));
        registry.AddActionHandler(new ActionHandlerDescriptor(
            Id, "csv_export", "Export card rows as CSV"));
    }
}
```

Scaffold: `dotnet new dashspec-extension -n MyOrg.CardExport`

Copy DLL → Host `plugins/`, add manifest + bundle. No product branding required in ids — name the **capability**.

## Phrase templates (language/phrase/templates-and-scopes)

Plugin registers a **pattern + slots** for a document scope (e.g. `card.on_click`):

```csharp
registry.AddPhraseTemplate(new PhraseTemplateDescriptor(
    Id,
    "csv_export",
    PhraseScopes.OnClick,
    "export card as {format} with delimiter {delimiter}",
    [
        new PhraseSlotDescriptor("format", PhraseSlotKind.Ident),
        new PhraseSlotDescriptor("delimiter", PhraseSlotKind.String),
    ]));
```

Spec:

```text
on click {
  export card as csv with delimiter ";"
  invoke drill_down(from = y)
}
```

Document scopes (`card`, `card.on_click`, …) — Core skeleton; `scope_builtin` exports metadata to `/dev/capabilities`. See [language/phrase/templates-and-scopes](../design/language/phrase/templates-and-scopes.md).

## Action handlers (runtime)

Register handler metadata + optional `IDashSpecActionHandler` implementation:

```csharp
services.AddSingleton<IDashSpecActionHandler, CsvExportActionHandler>();
registry.AddActionHandler(new ActionHandlerDescriptor(Id, "csv_export", "Export card data as CSV"));
```

Chrome on card:

```text
extensions { use card_export }

buttons {
  export { label = "CSV"; action = csv_export }
}
```

Host `DashSpecActionDispatcher` executes the handler and can trigger browser download (table / matrix / chart → CSV). Unknown `action` / `invoke` ids fail at parse when Host supplies `KnownActionHandlers` / `KnownInteractionHandlers`.

## Viz display toggles (presentation/viz-axis/axis-presentation)

Matrix / heatmap card toolbars emit `toggle_viz_*` card actions (`value_labels`, `axis_labels_x/y` in diagram; session overrides via `ICardVizDisplayState`). Legacy `toggle_matrix_*` ids are still accepted. Register toolbar via `RegisterVizCardToolbar` on the viz plugin.

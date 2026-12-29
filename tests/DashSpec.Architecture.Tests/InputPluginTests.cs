using System.Globalization;
using DashSpec.Abstractions.Connectors;
using DashSpec.Abstractions.Data;
using DashSpec.Abstractions.Plugins;
using DashSpec.Abstractions.Viz;
using DashSpec.Abstractions.Viewer;
using DashSpec.Composition.Plugins;
using DashSpec.Execution.Compilation;
using DashSpec.Execution.Parsing;
using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Parse;
using DashSpec.Modeling.Parse.Card;
using DashSpec.Modeling.Parse.DataSource;
using DashSpec.Modeling.Parse.Diagram;
using DashSpec.Modeling.Parse.Filter;
using DashSpec.Plugin.Input;
using DashSpec.Plugin.Input.Components;
using DashSpec.Surface.Blazor.Components.Dashboard;
using DashSpec.Surface.Blazor.Composition;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FSharp.Core;
using Xunit;

using DashSpec.Compiler.Contract;

namespace DashSpec.Architecture.Tests;

/// <summary>
/// plugins/input/input-module: the Input plugin brings everything a settings screen needs — the module kind,
/// the data family <c>form</c> with its builder and renderer — and a form card reads its rows from a sink.
/// </summary>
public sealed class InputPluginTests
{
    private const string SinkId = "viewer_layer";

    private static readonly RowTypeSchema SinkSchema = new(
        "viewer_layer_row",
        [
            new RowFieldSchema("target", DashPrimitiveKind.String),
            new RowFieldSchema("property", DashPrimitiveKind.String),
            new RowFieldSchema("value", DashPrimitiveKind.String),
            new RowFieldSchema("input", DashPrimitiveKind.String),
            new RowFieldSchema("min", DashPrimitiveKind.Int),
            new RowFieldSchema("max", DashPrimitiveKind.Int),
            new RowFieldSchema("options", DashPrimitiveKind.String),
        ]);

    private static DashValue[] Row(
        string target,
        string property,
        string? value,
        string input,
        int? min = null,
        int? max = null,
        string options = "") =>
    [
        DashValue.FromString(target),
        DashValue.FromString(property),
        value is null ? DashValue.NullOf(DashPrimitiveKind.String) : DashValue.FromString(value),
        DashValue.FromString(input),
        min is { } low ? DashValue.FromInt(low) : DashValue.NullOf(DashPrimitiveKind.Int),
        max is { } high ? DashValue.FromInt(high) : DashValue.NullOf(DashPrimitiveKind.Int),
        DashValue.FromString(options),
    ];

    private static (InputDashSpecPlugin Plugin, DashSpecContributorRegistry Registry, IServiceCollection Services) Compose()
    {
        var plugin = new InputDashSpecPlugin();
        var registry = new DashSpecContributorRegistry();
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();
        plugin.ConfigureServices(services, configuration);
        registry.RegisterPlugin(plugin);
        return (plugin, registry, services);
    }

    private static IFamilyBuilder Builder(string family = "form")
    {
        Compose();
        Assert.True(DataFamilyBuilders.TryGet(family, out var builder), $"the {family} family has no builder");
        return builder;
    }

    private static FamilyBuildContext Context(TypedRowBatch rows, IReadOnlyDictionary<string, string>? properties = null) => new()
    {
        Card = new CardDefinition
        {
            Id = "settings",
            Title = "Settings",
            Diagram = new DiagramDefinition("form", properties ?? new Dictionary<string, string>(), null),
            DataSource = DataSourceDefinitionFactory.Create(DataSourceKind.Sink, SinkId),
        },
        Rows = rows,
        Filters = new FilterState(),
        FilterIndex = new Dictionary<string, FilterDefinition>(StringComparer.OrdinalIgnoreCase),
    };

    private static FamilyBuildContext Context(params DashValue[][] rows) =>
        Context(TypedRowBatch.Create(SinkSchema, rows));

    private static string Cell(TypedRowBatch batch, int row, string field) => batch[row].Get(field).AsString();

    private static string NewDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "input-root-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void DeleteDir(string dir)
    {
        try
        {
            Directory.Delete(dir, true);
        }
        catch (IOException)
        {
        }
    }

    /// <summary>Writes the modules a settings screen imports next to it and returns the screen's own text.</summary>
    private static string MyViewModule(string dir)
    {
        File.WriteAllText(Path.Combine(dir, "types.ds"), """
            module types my_view_types
            namespace Test.MyView.Types

            type ViewerLayerRow
              string target
              string property
              string value
              string input
              int min
              int max
              string options
            end type
            """);
        File.WriteAllText(Path.Combine(dir, "flows.ds"), """
            module flow my_view_flows
            namespace Test.MyView.Flows

            import types from Test.MyView.Types

            source layer: ViewerLayerRow = Sink(viewer_layer) {
              use provider infer
            }

            end flow
            """);
        return """
            module input my_view
            namespace Test.MyView

            import flows from Test.MyView.Flows
            import types from Test.MyView.Types

            connect
              use flow Test.MyView.Flows
            end connect

            report "My view"
              card settings as "Settings"
                diagram form
                end form
                data flow
                  layer [rows] -> [rows] __diagram__
                end data flow
              end card
            end report

            end input
            """;
    }

    [Fact]
    public void The_plugin_declares_input_as_a_trusted_only_report_module()
    {
        _ = new InputDashSpecPlugin();

        Assert.True(UnitProjector.isTrustedOnly(InputDashSpecPlugin.KindKeyword));
        Assert.Equal(UnitShape.Section, UnitProjector.shapeOf(InputDashSpecPlugin.KindKeyword));
    }

    [Fact]
    public void The_plugin_declares_the_form_family_with_its_kind_builder_and_renderer()
    {
        var (_, registry, services) = Compose();

        _ = new DashSpecParseOptionsProvider(registry).CreateOptions();

        var (declared, kind) = DashSpec.Modeling.Parse.Diagram.DiagramKindRegistry.tryResolve("form");
        Assert.True(declared);
        Assert.Equal("form", kind.DataFamily);

        Assert.True(DataFamilyRegistry.isDeclared("form"));
        Assert.True(DataFamilyBuilders.TryGet("form", out var builder));
        Assert.Equal(typeof(FormCardPayload), builder.PayloadType);

        var renderer = Assert.Single(
            services.Where(d => d.ServiceType == typeof(IVizPlugin))
                .Select(d => d.ImplementationInstance)
                .OfType<IVizPlugin>(),
            r => r.Families.Contains("form"));
        Assert.Equal(["form"], renderer.Families);
        Assert.Equal(typeof(FormCardViz), registry.VizComponents[renderer.Id]);
        Assert.Equal(renderer.Id, new VizPluginRegistry([renderer]).Resolve("form"));
    }

    [Fact]
    public void The_plugin_declares_the_preview_family_with_its_kind_builder_and_renderer()
    {
        var (_, registry, services) = Compose();

        _ = new DashSpecParseOptionsProvider(registry).CreateOptions();

        var (declared, kind) = DashSpec.Modeling.Parse.Diagram.DiagramKindRegistry.tryResolve("preview");
        Assert.True(declared);
        Assert.Equal("preview", kind.DataFamily);
        Assert.Contains(kind.Properties, p => p.Name == "kind");

        Assert.True(DataFamilyBuilders.TryGet("preview", out var builder));
        Assert.Equal(typeof(PreviewCardPayload), builder.PayloadType);

        var renderer = Assert.Single(
            services.Where(d => d.ServiceType == typeof(IVizPlugin))
                .Select(d => d.ImplementationInstance)
                .OfType<IVizPlugin>(),
            r => r.Families.Contains("preview"));
        Assert.Equal(["preview"], renderer.Families);
        Assert.Equal(typeof(PreviewCardViz), registry.VizComponents[renderer.Id]);
    }

    [Fact]
    public async Task The_form_shows_only_the_targets_the_card_names()
    {
        var rows = TypedRowBatch.Create(SinkSchema,
        [
            Row("chart", "height", null, "number", 50, 4000),
            Row("heatmap", "visible_rows", "25", "number", 1, 500),
            Row("table", "density", null, "choice", options: "comfortable, compact"),
        ]);

        var only = Assert.IsType<FormCardPayload>(await Builder().BuildAsync(
            Context(rows, new Dictionary<string, string> { ["target"] = "table, chart" })));
        // Settings keep the order of the sink's rows; the card only chooses which of them to show.
        Assert.Equal(["chart", "table"], only.Fields.Select(f => f.Key));

        var all = Assert.IsType<FormCardPayload>(await Builder().BuildAsync(Context(rows)));
        Assert.Equal(3, all.Fields.Count);
    }

    [Fact]
    public async Task The_form_shows_once_what_several_kinds_share_and_sets_them_together()
    {
        var rows = TypedRowBatch.Create(SinkSchema,
        [
            Row("donut", "height", null, "number", 50, 4000),
            Row("donut", "stacked", null, "flag", options: "true,false"),
            Row("pie", "height", "300", "number", 50, 4000),
            Row("pie", "stacked", null, "flag", options: "true,false"),
            Row("bar", "height", null, "number", 50, 4000),
        ]);

        var payload = Assert.IsType<FormCardPayload>(await Builder().BuildAsync(
            Context(rows, new Dictionary<string, string> { ["target"] = "pie, donut" })));

        Assert.Equal(["height", "stacked"], payload.Fields.Select(f => f.Property));
        Assert.Equal(["donut", "pie"], payload.Fields[0].Targets);
        Assert.Equal("donut-pie", payload.Fields[0].Key);
        Assert.Equal("300", payload.Fields[0].Value);
        Assert.Null(payload.Fields[1].Value);
    }

    [Fact]
    public async Task The_preview_takes_its_kind_from_the_card()
    {
        var payload = Assert.IsType<PreviewCardPayload>(await Builder("preview").BuildAsync(Context(
            TypedRowBatch.Empty,
            new Dictionary<string, string> { ["kind"] = "pie, donut, doughnut" })));

        Assert.Equal(["pie", "donut", "doughnut"], payload.Kinds);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Builder("preview").BuildAsync(Context(TypedRowBatch.Empty)));

        Assert.Contains("kind", ex.Message);
    }

    [Fact]
    public async Task The_builder_turns_sink_rows_into_labelled_fields_and_names_the_sink()
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = new CultureInfo("ru-RU");
        try
        {
            var payload = Assert.IsType<FormCardPayload>(await Builder().BuildAsync(Context(
                Row("table", "density", null, "choice", options: "comfortable, compact"),
                Row("heatmap", "visible_rows", "25", "number", 1, 500))));

            Assert.Equal(SinkId, payload.SinkId);
            Assert.Equal(2, payload.Fields.Count);

            var density = payload.Fields[0];
            Assert.Equal(["table"], density.Targets);
            Assert.Equal("density", density.Property);
            Assert.Equal(ViewerPropertyLabels.Label("table", "density", "ru-RU"), density.Label);
            Assert.NotEqual("density", density.Label);
            Assert.Equal(ViewerInputKind.Choice, density.Input);
            Assert.Null(density.Value);
            Assert.Null(density.Min);
            Assert.Null(density.Max);
            Assert.Equal(["comfortable", "compact"], density.Options.Select(o => o.Value));

            var rows = payload.Fields[1];
            Assert.Equal("Число видимых строк", rows.Label);
            Assert.Equal(ViewerInputKind.Number, rows.Input);
            Assert.Equal("25", rows.Value);
            Assert.Equal(1, rows.Min);
            Assert.Equal(500, rows.Max);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Fact]
    public async Task A_setting_of_a_family_is_named_for_each_of_its_kinds_and_a_choice_names_its_values()
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = new CultureInfo("ru-RU");
        try
        {
            var payload = Assert.IsType<FormCardPayload>(await Builder().BuildAsync(Context(
                Row("bar", "stacked", null, "flag", options: "true,false"),
                Row("bar", "legend", null, "choice", options: "hidden,top,bottom"))));

            Assert.Equal("Суммировать серии (stack)", payload.Fields[0].Label);
            var legend = payload.Fields[1];
            Assert.Equal("Легенда", legend.Label);
            Assert.Equal(["Скрыта", "Сверху", "Снизу"], legend.Options.Select(o => o.Label));
            Assert.Equal(["hidden", "top", "bottom"], legend.Options.Select(o => o.Value));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }
    [Fact]
    public async Task The_form_is_a_table_unless_it_says_it_is_a_list()
    {
        var rows = TypedRowBatch.Create(SinkSchema, [Row("table", "density", null, "choice", options: "comfortable, compact")]);

        var byDefault = Assert.IsType<FormCardPayload>(await Builder().BuildAsync(Context(rows)));
        var list = Assert.IsType<FormCardPayload>(await Builder().BuildAsync(
            Context(rows, new Dictionary<string, string> { ["shape"] = "list" })));

        Assert.Equal(FormShape.Table, byDefault.Shape);
        Assert.Equal(FormShape.List, list.Shape);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Builder().BuildAsync(
            Context(rows, new Dictionary<string, string> { ["shape"] = "grid" })));
        Assert.Contains("shape", ex.Message);
    }
    [Fact]
    public async Task A_flag_setting_is_offered_as_a_flag()
    {
        var payload = Assert.IsType<FormCardPayload>(await Builder().BuildAsync(Context(
            Row("chart", "stacked", "true", "flag", options: "true,false"))));

        var field = Assert.Single(payload.Fields);
        Assert.Equal(ViewerInputKind.Flag, field.Input);
        Assert.Equal("true", field.Value);
        Assert.Equal(["true", "false"], field.Options.Select(o => o.Value));
    }

    [Fact]
    public async Task A_row_with_an_input_nobody_draws_names_the_setting()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Builder().BuildAsync(Context(Row("heatmap", "visible_rows", "1", "slider"))));

        Assert.Contains("heatmap.visible_rows", ex.Message);
        Assert.Contains("slider", ex.Message);
    }

    [Fact]
    public async Task Rows_without_the_setting_columns_name_the_sink_and_the_missing_column()
    {
        var rows = TypedRowBatch.Create(
            new RowTypeSchema("other", [new RowFieldSchema("name", DashPrimitiveKind.String)]),
            [[DashValue.FromString("x")]]);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Builder().BuildAsync(Context(rows)));

        Assert.Contains(SinkId, ex.Message);
        Assert.Contains("target", ex.Message);
    }

    [Fact]
    public async Task An_input_module_with_a_form_card_compiles_and_the_card_reads_its_sink()
    {
        var (_, registry, _) = Compose();
        var options = new DashSpecParseOptionsProvider(registry).CreateOptions();
        DashSpec.Composition.Shell.DashSpecDefaultShell.RegisterGridDefault();

        var dir = NewDir();
        try
        {
            var document = DashSpecParser.Compile(MyViewModule(dir), dir, options).Document;

            var card = Assert.Single(document.Cards);
            var effective = DocumentFlowBinder.MaterializeCard(card, document);
            Assert.Equal(DataSourceKind.Sink, effective.DataSource.Kind);
            Assert.Equal(SinkId, effective.DataSource.Value);

            var read = await new CardRowReader(new DataSinkRegistry([new FixedSink()])).ReadAsync(
                effective,
                () => throw new InvalidOperationException("a form card must not compile a query"),
                NoDataConnector.Instance);

            Assert.Equal(1, read.Count);
            Assert.Equal("heatmap", Cell(read, 0, "target"));
        }
        finally
        {
            DeleteDir(dir);
        }
    }

    [Fact]
    public void A_trusted_only_module_is_not_loaded_from_a_file()
    {
        var dir = NewDir();
        try
        {
            var text = MyViewModule(dir);
            var path = Path.Combine(dir, "my_view.ds");
            File.WriteAllText(path, text);

            var ex = Assert.Throws<InvalidOperationException>(() =>
                PrecompiledReportBundle.TryGetOrCompile(
                    text,
                    path,
                    dir,
                    new ReportCompiler(),
                    () => new DashSpec.Compiler.Contract.DashSpecParseOptions(),
                    out _));

            Assert.Contains(path, ex.Message);
            Assert.Contains("input", ex.Message);
        }
        finally
        {
            DeleteDir(dir);
        }
    }

    [Fact]
    public void A_trusted_only_module_given_as_built_in_text_is_loaded()
    {
        var (_, registry, _) = Compose();
        DashSpec.Composition.Shell.DashSpecDefaultShell.RegisterGridDefault();

        var dir = NewDir();
        try
        {
            // Built-in text has no file behind it; the path only says where its imports are looked up.
            var ok = PrecompiledReportBundle.TryGetOrCompile(
                MyViewModule(dir),
                Path.Combine(dir, "my_view.ds"),
                dir,
                new ReportCompiler(),
                new DashSpecParseOptionsProvider(registry).CreateOptions,
                out var compiled);

            Assert.True(ok);
            Assert.Single(compiled.Document.Cards);
        }
        finally
        {
            DeleteDir(dir);
        }
    }

    [Fact]
    public void The_plugin_offers_the_my_view_section_as_a_built_in_module_that_loads()
    {
        var (_, registry, _) = Compose();

        var section = Assert.Single(registry.ControlCenterSections);
        Assert.Equal("my-view", section.Id);
        Assert.Null(section.ComponentType);
        var path = Assert.IsType<string>(section.ModuleLogicalPath);

        // The screen and the modules it imports are the plugin's built-in units.
        var units = registry.EmbeddedUnits.ToDictionary(u => u.LogicalPath, u => u.Content, StringComparer.Ordinal);
        Assert.True(units.ContainsKey(path));
        Assert.Contains(units.Keys, p => p.EndsWith("flows.ds", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(units.Keys, p => p.EndsWith("types.ds", StringComparison.OrdinalIgnoreCase));

        // The screen loads the way the Control Center loads it: built-in text at its logical path.
        DashSpec.Composition.Shell.DashSpecDefaultShell.RegisterGridDefault();
        var dir = NewDir();
        try
        {
            var ok = PrecompiledReportBundle.TryGetOrCompile(
                units[path],
                path,
                dir,
                new ReportCompiler(),
                new DashSpecParseOptionsProvider(registry).CreateOptions,
                out var compiled);

            Assert.True(ok);

            // One section (the module itself) with a page per diagram kind the viewer can adjust, each with a form
            // and a preview of the report's card; plus the surface-wide theme page with its form (no preview card).
            var cards = compiled.Document.Cards;
            Assert.Equal(19, cards.Count);
            Assert.Single(compiled.Document.Sections);
            Assert.NotNull(compiled.Document.Pages);
            Assert.Equal(10, compiled.Document.Pages.Value.Count);
            Assert.Equal("interface", compiled.Document.Pages.Value[^1].Id);
            Assert.Equal(11, cards.Count(c => c.Diagram.Kind == "form" && c.Diagram.Properties.ContainsKey("target")));
            Assert.Equal(8, cards.Count(c => c.Diagram.Kind == "preview" && c.Diagram.Properties.ContainsKey("kind")));
            Assert.Contains(cards, c => c.Diagram.Kind == "form"
                && c.Diagram.Properties["target"].Split(',').Select(t => t.Trim()).SequenceEqual(["pie", "donut", "doughnut"]));
        }
        finally
        {
            DeleteDir(dir);
        }
    }

    [Fact]
    public void The_surface_supplies_the_component_that_shows_a_section_module()
    {
        var registry = new DashSpecContributorRegistry();
        var services = new ServiceCollection();

        SurfaceCompositionServices.RegisterBuiltInPlugins(
            registry,
            services,
            new ConfigurationBuilder().Build(),
            _ => { });

        Assert.Equal(
            typeof(DashSpecEmbeddedReport),
            registry.PluginComponents[DashSpecPluginComponents.EmbeddedReport]);
    }

    [Fact]
    public void A_module_without_a_runtime_has_no_data_provider_when_its_cards_are_rendered()
    {
        // The blank path returns before anything else is asked; the resolver's own dependencies stay unused.
        var resolver = new DashSpec.Host.Services.Platform.HostReportConnectorResolver(null!, null!);

        var connector = resolver.Resolve(string.Empty, null);

        Assert.Same(NoDataConnector.Instance, connector);
    }

    [Fact]
    public void My_view_pages_lay_cards_out_with_boards_and_full_width_mid_rows()
    {
        var (_, registry, _) = Compose();
        var controlCenterSection = Assert.Single(registry.ControlCenterSections);
        var path = Assert.IsType<string>(controlCenterSection.ModuleLogicalPath);
        var units = registry.EmbeddedUnits.ToDictionary(u => u.LogicalPath, u => u.Content, StringComparer.Ordinal);

        DashSpec.Composition.Shell.DashSpecDefaultShell.RegisterGridDefault();
        var dir = NewDir();
        try
        {
            Assert.True(PrecompiledReportBundle.TryGetOrCompile(
                units[path],
                path,
                dir,
                new ReportCompiler(),
                new DashSpecParseOptionsProvider(registry).CreateOptions,
                out var compiled));

            var plane = SlotPlaneBuilder.Build(compiled.Document, compiled.Library);
            var midColumns = PlacementVariantsPlanning.MidColumns(compiled.Document.Layout.Columns);

            var section = Assert.Single(compiled.Document.Sections);
            var pages = compiled.Document.Pages!.Value;
            Assert.Equal(10, pages.Count);
            foreach (var page in pages)
            {
                var route = new DashSpec.Modeling.Parse.Layout.BoardRoute
                {
                    SectionId = FSharpOption<string>.Some(section.Id),
                    PageId = FSharpOption<string>.Some(page.Id),
                };
                var slots = plane.Boards[route];
                if (string.Equals(page.Id, "interface", StringComparison.OrdinalIgnoreCase))
                {
                    // The interface page holds the surface-wide viewer form (theme, tile density): one card, no preview.
                    var interfaceSlot = Assert.Single(slots);
                    Assert.Equal(midColumns, interfaceSlot.Placement.Mid.Span);
                    continue;
                }

                Assert.Equal(2, slots.Count);
                Assert.Equal(compiled.Document.Layout.Columns, slots.Sum(s => s.Placement.Wide.Span));

                // On mid viewports inside the Control Center, every card takes the full board width — never 2/6.
                Assert.All(slots, slot => Assert.Equal(midColumns, slot.Placement.Mid.Span));
            }
        }
        finally
        {
            DeleteDir(dir);
        }
    }

    [Fact]
    public void Form_renders_through_placement_slots_with_inline_stack_units_and_owns_no_grid_css()
    {
        Assert.NotNull(typeof(DashSpec.Viz.StackValueInputContext).GetProperty("Unit"));

        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var razor = File.ReadAllText(Path.Combine(repoRoot, "plugins", "DashSpec.Plugin.Input", "Components", "FormCardViz.razor"));
        var css = File.ReadAllText(Path.Combine(repoRoot, "plugins", "DashSpec.Plugin.Input", "wwwroot", "css", "input-form.css"));

        Assert.Contains("PlacementSlotGrid", razor);
        Assert.Contains("PlacementSlot", razor);
        Assert.DoesNotContain("iform-unit", razor);
        Assert.DoesNotContain("grid-template-columns", css);
    }

    private sealed class FixedSink : IDataSink
    {
        public string Id => SinkId;

        public SinkAccess RequiredAccess => SinkAccess.Viewer;

        public Task<TypedRowBatch> ReadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(TypedRowBatch.Create(SinkSchema, [Row("heatmap", "visible_rows", "25", "number", 1, 500)]));

        public Task<SinkWriteResult> WriteAsync(SinkWrite write, CancellationToken cancellationToken = default) =>
            Task.FromResult(SinkWriteResult.Saved);
    }
}

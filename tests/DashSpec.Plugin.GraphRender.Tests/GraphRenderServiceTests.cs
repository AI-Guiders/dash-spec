using AIGuiders.Platform.Execution.Graphs.Mermaid;
using DashSpec.Abstractions.Hosting;
using DashSpec.Abstractions.Plugins;
using DashSpec.Compiler.Contract;
using DashSpec.Composition.Plugins;
using DashSpec.Modeling.Core;
using DashSpec.Modeling.Parse.Catalog;
using DashSpec.Modeling.Parse.Host;
using DashSpec.Modeling.Parse.Layout;
using DashSpec.Modeling.Parse.Runtime;
using DashSpec.Plugin.GraphRender;
using DashSpec.Plugin.GraphRender.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FSharp.Core;
using Xunit;
using PortName = AIGuiders.Platform.Modeling.Core.Identity.Identity<DashSpec.Modeling.Core.FlowPortEntity, DashSpec.Modeling.Core.SymbolName>;

namespace DashSpec.Plugin.GraphRender.Tests;

public sealed class GraphRenderServiceTests
{
    private sealed class StubRuntimeContext : IViewerRuntimeContext
    {
        public string StartupRuntimeConfigPath => string.Empty;
        public string CatalogFullPath => string.Empty;
        public string DefaultSpecDirectory => string.Empty;
        public IReadOnlyDictionary<string, string> ReportTimeSettings { get; } =
            new Dictionary<string, string>();
    }

    private sealed class StubReportCompiler : IReportCompiler
    {
        public ReportCompileResult Compile(string text, string? specDirectory, DashSpecParseOptions parseOptions) =>
            throw new NotSupportedException();

        public ReportCompileResult Compile(string text, string? specDirectory) =>
            throw new NotSupportedException();

        public string? ReadRuntimePath(string text) => null;
        public HostDocument ParseHost(string text, string? specDirectory = null) => throw new NotSupportedException();
        public HostDocument ParseHostFile(string path) => throw new NotSupportedException();
        public CatalogDocument ParseCatalog(string text) => throw new NotSupportedException();
        public CatalogDocument ParseCatalogFile(string path) => throw new NotSupportedException();
        public RuntimeDocument ParseRuntime(string text) => throw new NotSupportedException();
        public LayoutBoardDefinition ParseLayout(string text) => throw new NotSupportedException();
        public string? TryDiscoverHostSpecPath(string directory, bool skipLocalConfig = false) => null;
        public string ReadEmbeddedUnit(string logicalPath) => throw new NotSupportedException();
    }

    private static DashSpecGraphRenderService CreateService(IMermaidGraphRenderer? renderer = null)
    {
        var registry = new DashSpecContributorRegistry();
        return new DashSpecGraphRenderService(
            new StubRuntimeContext(),
            new DashSpecParseOptionsProvider(registry),
            new StubReportCompiler(),
            renderer ?? new MermaidCliRenderer((_, _) => throw new InvalidOperationException("mmdc not invoked"), _ => null));
    }

    [Fact]
    public async Task ProjectAndRenderFlowAsync_emits_Mermaid_ELK_and_builtin_SVG()
    {
        var rawId = FlowNodeIdModule.create("orders_raw");
        var tzId = FlowNodeIdModule.create("orders_tz");
        var rawPort = PortNameModule.create("raw");
        var rowsPort = PortNameModule.create("rows");

        var streamType = DashPortType.NewStream("OrderRow");
        var flowGraph = FlowGraphModule.ofNodes(
            [
                new FlowNode(rawId, FlowNodeKind.Source, [], [new FlowPort(rawPort, streamType)], FSharpOption<string>.None),
                new FlowNode(tzId, FlowNodeKind.Transformer, [new FlowPort(rawPort, streamType)], [new FlowPort(rowsPort, streamType)], FSharpOption<string>.None),
            ],
            [
                new FlowEdge(new FlowNodePortRef(rawId, rawPort), new FlowNodePortRef(tzId, rawPort)),
            ]);

        var service = CreateService();
        var outcome = await service.ProjectAndRenderFlowAsync(
            "orders-flow.ds",
            flowGraph,
            MermaidOutputFormat.Svg,
            engine: MermaidRenderEngine.Auto);

        Assert.True(outcome.Success);
        Assert.Equal("flow", outcome.GraphKind);
        Assert.NotNull(outcome.MermaidSource);
        Assert.Contains("layout: elk", outcome.MermaidSource);
        Assert.Contains("orders_raw", outcome.MermaidSource);
        Assert.Contains("linkStyle 0", outcome.MermaidSource);
        Assert.NotNull(outcome.RenderResult);
        Assert.Equal("builtin-svg", outcome.RenderResult!.EngineUsed);
        Assert.StartsWith("<svg ", outcome.RenderResult.TextContent);
        Assert.Contains("orders_raw", outcome.RenderResult.TextContent);
        Assert.Contains("orders_tz", outcome.RenderResult.TextContent);
    }

    [Fact]
    public async Task ProjectAndRenderWiringAsync_emits_subgraphs_styles_and_builtin_SVG()
    {
        var rtId = WiringNodeIdModule.create("type.OrderRow");
        var modId = WiringNodeIdModule.create("orders_raw");
        var slotId = WiringNodeIdModule.create("orders_card.main");
        var schemaPort = PortNameModule.create("schema");
        var rawPort = PortNameModule.create("raw");

        var wiringGraph = WiringGraphModule.create(
            [
                new WiringNode(rtId, WiringNodeKind.RowType, FSharpOption<string>.Some("unit:types")),
                new WiringNode(modId, WiringNodeKind.ModuleNode, FSharpOption<string>.Some("module")),
                new WiringNode(slotId, WiringNodeKind.Slot, FSharpOption<string>.Some("card:orders_card")),
            ],
            [
                new WiringEdge(rtId, FSharpOption<PortName>.Some(schemaPort), modId, FSharpOption<PortName>.Some(rawPort), WiringEdgeKind.TypeBind, FSharpOption<string>.Some("module")),
                new WiringEdge(modId, FSharpOption<PortName>.Some(rawPort), slotId, FSharpOption<PortName>.Some(rawPort), WiringEdgeKind.Flow, FSharpOption<string>.Some("card:orders_card")),
            ]);

        var service = CreateService();
        var outcome = await service.ProjectAndRenderWiringAsync(
            "orders-dashboard.ds",
            wiringGraph,
            MermaidOutputFormat.Svg,
            engine: MermaidRenderEngine.BuiltinSvg);

        Assert.True(outcome.Success);
        Assert.Equal("wiring", outcome.GraphKind);
        Assert.Contains("layout: elk", outcome.MermaidSource);
        // Flowchart mode: hides RowType/TypeBind by default and omits architectural subgraph boxes
        Assert.DoesNotContain("dsRowType", outcome.MermaidSource);
        Assert.DoesNotContain("subgraph ", outcome.MermaidSource);
        Assert.NotNull(outcome.RenderResult);
        Assert.Equal("builtin-svg", outcome.RenderResult!.EngineUsed);
        Assert.StartsWith("<svg ", outcome.RenderResult.TextContent);

        // When includeTypes=true and groupByScope=true, RowType nodes and subgraphs appear
        var withTypes = await service.ProjectAndRenderWiringAsync(
            "orders-dashboard.ds",
            wiringGraph,
            MermaidOutputFormat.Svg,
            engine: MermaidRenderEngine.BuiltinSvg,
            includeTypes: true,
            groupByScope: true);
        Assert.True(withTypes.Success);
        Assert.Contains("dsRowType", withTypes.MermaidSource);
        Assert.Contains("subgraph ", withTypes.MermaidSource);
    }

    [Fact]
    public void BuildWiringFlowchartGraph_qualifies_implicit_diagram_slot_per_card()
    {
        var filterId = WiringNodeIdModule.create("period_start");
        var diagId = WiringNodeIdModule.create("__diagram__");
        var port = PortNameModule.create("period_start");

        var wiringGraph = WiringGraphModule.create(
            [
                new WiringNode(filterId, WiringNodeKind.Filter, FSharpOption<string>.Some("report")),
                new WiringNode(diagId, WiringNodeKind.Slot, FSharpOption<string>.Some("card:kpi_a")),
            ],
            [
                new WiringEdge(filterId, FSharpOption<PortName>.None, diagId, FSharpOption<PortName>.Some(port), WiringEdgeKind.Route, FSharpOption<string>.Some("card:kpi_a")),
                new WiringEdge(filterId, FSharpOption<PortName>.None, diagId, FSharpOption<PortName>.Some(port), WiringEdgeKind.Route, FSharpOption<string>.Some("card:kpi_b")),
            ]);

        var flowchart = DashSpecGraphRenderService.BuildWiringFlowchartGraph(wiringGraph);
        Assert.True(flowchart.Nodes.ContainsKey("kpi_a.__diagram__"));
        Assert.True(flowchart.Nodes.ContainsKey("kpi_b.__diagram__"));
        Assert.Equal(2, flowchart.EdgeCount);
    }

    [Fact]
    public void Plugin_registers_graph_render_services()
    {
        var plugin = new GraphRenderDashSpecPlugin();
        Assert.Equal("graph_render", plugin.Id);
        Assert.Equal(PluginTier.Extended, plugin.Tier);

        var services = new ServiceCollection();
        services.AddSingleton<IViewerRuntimeContext, StubRuntimeContext>();
        services.AddSingleton<IReportCompiler, StubReportCompiler>();
        services.AddSingleton<DashSpecContributorRegistry>();
        services.AddSingleton<DashSpecParseOptionsProvider>();
        plugin.ConfigureServices(services, new ConfigurationBuilder().Build());

        using var sp = services.BuildServiceProvider();
        Assert.NotNull(sp.GetService<IMermaidGraphRenderer>());
        Assert.NotNull(sp.GetService<DashSpecGraphRenderService>());
    }
}

using DashSpec.Abstractions.Connectors;
using DashSpec.Abstractions.Data;
using DashSpec.Abstractions.Query;
using DashSpec.Execution.Runtime;
using DashSpec.Execution.Bootstrap;
using DashSpec.Execution.Compilation;
using DashSpec.Execution.Runtime.Platform;
using DashSpec.Viz;
using DashSpec.Viz.Platform;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

using DashSpec.Compiler.Contract;

namespace DashSpec.Platform.Session.Tests;

public sealed class HeadlessReportSessionContractTests
{
    private sealed class FakeConnector : IDataSourceConnector
    {
        public string Id => "fake";
        public Task<IReadOnlyList<string>> QueryDistinctStringsAsync(string sql, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>([]);
        public Task<TypedRowBatch> QueryAsync(CompiledQuery query, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class FakeResolver : IReportConnectorResolver
    {
        public IDataSourceConnector Resolve(string runtimeConfigPath, string? connectorId) => new FakeConnector();
    }

    private sealed class FakePaths : IReportRuntimePaths
    {
        public string ResolveRuntimeConfigPath(string specFullPath, string specText, string defaultSpecDirectory) =>
            Path.Combine(defaultSpecDirectory, "fake-runtime.toml");
    }

    private sealed class FakeParseOptions : IReportParseOptionsSource
    {
        public DashSpecParseOptions CreateOptions() => new();
    }

    private sealed class FakeEnv : IReportBootstrapEnvironment
    {
        public string DefaultSpecDirectory { get; init; } = "";
    }

    private sealed class FakeFieldCache : IReportFieldOptionsCache
    {
        public Task<IReadOnlyList<string>> GetOrLoadAsync(
            string cacheKey,
            Func<CancellationToken, Task<IReadOnlyList<string>>> loader,
            CancellationToken cancellationToken = default) =>
            loader(cancellationToken);
    }

    private sealed class FakeCardRenderer : IReportCardRenderer
    {
        public Task<CardRenderResult> RenderAsync(
            CardDefinition card,
            DashboardDocument document,
            FilterState filters,
            IReadOnlyDictionary<string, FilterDefinition> filterIndex,
            SpecLibrary? library,
            IDataSourceConnector connector,
            string? specDirectory = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new CardRenderResult(
                card.Id,
                card.Title,
                card.Diagram.Kind,
                DiagramDataFamily.Scalar,
                "test.plugin"));

        public Task<IReadOnlyDictionary<string, CardSlotRenderResult>> RenderInteriorSlotsAsync(
            CardDefinition card,
            DashboardDocument document,
            FilterState filters,
            IReadOnlyDictionary<string, FilterDefinition> filterIndex,
            SpecLibrary? library,
            IDataSourceConnector connector,
            string? specDirectory = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<string, CardSlotRenderResult>>(
                new Dictionary<string, CardSlotRenderResult>());
    }

    private sealed class StubCompiler : IReportCompiler
    {
        private readonly DashSpec.Execution.Compilation.ReportCompiler _inner = new();

        public ReportCompileResult Compile(string text, string? specDirectory) =>
            Compile(text, specDirectory, new DashSpecParseOptions());

        public string? ReadRuntimePath(string text) => _inner.ReadRuntimePath(text);
        public HostDocument ParseHost(string text, string? specDirectory = null) => _inner.ParseHost(text, specDirectory);
        public HostDocument ParseHostFile(string path) => _inner.ParseHostFile(path);
        public CatalogDocument ParseCatalog(string text) => _inner.ParseCatalog(text);
        public CatalogDocument ParseCatalogFile(string path) => _inner.ParseCatalogFile(path);
        public RuntimeDocument ParseRuntime(string text) => _inner.ParseRuntime(text);
        public LayoutBoardDefinition ParseLayout(string text) => _inner.ParseLayout(text);
        public string? TryDiscoverHostSpecPath(string directory, bool skipLocalConfig = false) => _inner.TryDiscoverHostSpecPath(directory, skipLocalConfig);
        public string ReadEmbeddedUnit(string logicalPath) => _inner.ReadEmbeddedUnit(logicalPath);

        public ReportCompileResult Compile(string text, string? specDirectory, DashSpecParseOptions parseOptions)
        {
            var card = new CardDefinition
            {
                Id = "kpi",
                Title = "KPI",
                Diagram = new DiagramDefinition("number", new Dictionary<string, string>(), Microsoft.FSharp.Core.FSharpOption<string>.None),
                DataSource = DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "v_kpi"),
                BoundFilters = [],
                LocalFilters = [],
                Placement = Microsoft.FSharp.Core.FSharpOption<PlacementDefinition>.None,
                TabId = Microsoft.FSharp.Core.FSharpOption<string>.None,
                LayoutRef = Microsoft.FSharp.Core.FSharpOption<string>.None,
                UseCardPreset = Microsoft.FSharp.Core.FSharpOption<string>.None,
                Legend = Microsoft.FSharp.Core.FSharpOption<LegendDefinition>.None,
                Presentation = Microsoft.FSharp.Core.FSharpOption<PresentationBlock>.None,
                SeriesTransform = Microsoft.FSharp.Core.FSharpOption<SeriesTransformBlock>.None,
                FilterHostCardId = Microsoft.FSharp.Core.FSharpOption<string>.None,
                HostedFilters = Microsoft.FSharp.Core.FSharpOption<IReadOnlyList<string>>.None,
                InteriorBoard = Microsoft.FSharp.Core.FSharpOption<LayoutBoardDefinition>.None,
                DiagramSlotRef = Microsoft.FSharp.Core.FSharpOption<string>.None,
                DiagramSlots = new Dictionary<string, CardDiagramSlotDefinition>(),
                // A realistic card wires its diagram slot: one data flow link to the implicit
                // slot — the real parse always produces it (the correspondence needs the node).
                InteriorFlow = Microsoft.FSharp.Core.FSharpOption<DashSpec.Modeling.Parse.Card.CardInteriorFlowDefinition>.Some(
                    new DashSpec.Modeling.Parse.Card.CardInteriorFlowDefinition(
                        new DashSpec.Modeling.Parse.DataFlow.FlowGraphSections(
                            new Dictionary<DashSpec.Modeling.Core.FlowGraphKind, IReadOnlyList<DashSpec.Modeling.Parse.DataFlow.FlowLinkDef>>
                            {
                                [DashSpec.Modeling.Core.FlowGraphKind.Data] =
                                [
                                    new DashSpec.Modeling.Parse.DataFlow.FlowLinkDef(
                                        "kpi_src",
                                        Microsoft.FSharp.Core.FSharpOption<string>.Some("rows"),
                                        "__diagram__",
                                        Microsoft.FSharp.Core.FSharpOption<string>.Some("rows")),
                                ],
                            }))),
                ClickBehaviour = Microsoft.FSharp.Core.FSharpOption<DashSpec.Modeling.Parse.Card.CardClickBehaviour>.None,
                ClickHandlers = [],
                ExtensionBlocks = [],
                LocalFiltersManualApply = false,
                LocalFiltersApplySplitIndex = Microsoft.FSharp.Core.FSharpOption<int>.None,
                LocalFiltersChromeBoard = Microsoft.FSharp.Core.FSharpOption<LayoutBoardDefinition>.None,
                Visibility = Microsoft.FSharp.Core.FSharpOption<CardVisibilityRule>.None,
                PhaseId = Microsoft.FSharp.Core.FSharpOption<string>.None,
                PageId = Microsoft.FSharp.Core.FSharpOption<string>.None,
                MatrixLimits = Microsoft.FSharp.Core.FSharpOption<MatrixRenderLimitsDefinition>.None,
                OversizeMessage = Microsoft.FSharp.Core.FSharpOption<string>.None,
                Chrome = Microsoft.FSharp.Core.FSharpOption<CardChromeDefinition>.None,
                Inspect = Microsoft.FSharp.Core.FSharpOption<InspectPresentation>.None,
                Tooltip = Microsoft.FSharp.Core.FSharpOption<TooltipDefinition>.None,
                FlowInput = Microsoft.FSharp.Core.FSharpOption<CardFlowInputDefinition>.None,
                CardInputs = new Dictionary<string, CardFlowInputDefinition>(),
            };
            var doc = DocumentTestData.Create(
                "demo",
                "Demo",
                "fake",
                SqlDialect.TSql,
                null,
                null,
                null,
                new LayoutDefinition { Columns = 12 },
                new FiltersChromeDefinition(),
                [],
                [],
                [],
                [card]);
            return new ReportCompileResult(doc, []);
        }
    }

    [Fact]
    public async Task IReportSession_headless_load_filter_and_render_with_fake_renderer()
    {
        const string text = """
            module dashboard demo
                runtime
                    manifest = "demo.toml"
                end runtime
            end dashboard
            """;
        var bootstrap = new ReportSpecBootstrap(
            new StubCompiler(),
            new FakePaths(),
            new FakeResolver(),
            new FakeParseOptions(),
            new FakeEnv { DefaultSpecDirectory = Path.GetTempPath() },
            new ReportFieldOptionsLoader(new FakeFieldCache(), NullLogger<ReportFieldOptionsLoader>.Instance));

        IReportSession session = new HeadlessReportSession(bootstrap, new FakeCardRenderer());
        var dir = Path.Combine(Path.GetTempPath(), "dashspec-l3-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "x.dashspec");
        await File.WriteAllTextAsync(path, text);

        var headless = (HeadlessReportSession)session;
        await headless.LoadFromTextAsync(text, path, options: new ReportLoadOptions { LoadFieldOptions = false });

        Assert.Equal("fake", session.ActiveConnectorId);
        Assert.Single(session.Document.Cards);

        var card = session.Document.Cards[0];
        var rendered = await session.RenderCardAsync(card);
        Assert.Equal("kpi", rendered.Id);
        Assert.Equal("test.plugin", rendered.RenderPluginId);
    }
}

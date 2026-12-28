using DashSpec.Abstractions.Connectors;
using DashSpec.Abstractions.Data;
using DashSpec.Abstractions.Query;
using DashSpec.Execution.Runtime;
using DashSpec.Execution.Bootstrap;
using DashSpec.Execution.Runtime.Platform;
using Xunit;

using DashSpec.Compiler.Contract;

namespace DashSpec.Execution.Compilation.Tests;

public sealed class ReportSpecBootstrapTests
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

    private sealed class StubCompiler(string? runtimePath = "demo.toml") : IReportCompiler
    {
        public ReportCompileResult Compile(string text, string? specDirectory) =>
            Compile(text, specDirectory, new DashSpecParseOptions());

        public ReportCompileResult Compile(string text, string? specDirectory, DashSpecParseOptions parseOptions)
        {
            var doc = new DashboardDocument
            {
                Id = "demo",
                Title = "Demo",
                ConnectorId = Microsoft.FSharp.Core.FSharpOption<string>.Some("fake"),
                SqlDialect = SqlDialect.TSql,
                DiagramLibraryPath = Microsoft.FSharp.Core.FSharpOption<string>.None,
                Palette = Microsoft.FSharp.Core.FSharpOption<DashSpec.Modeling.Parse.Palette.PaletteDocument>.None,
                ColorPalette = Microsoft.FSharp.Core.FSharpOption<string>.None,
                Layout = new LayoutDefinition { Columns = 12 },
                FiltersChrome = new FiltersChromeDefinition(),
                CardsChrome = Microsoft.FSharp.Core.FSharpOption<DashSpec.Modeling.Parse.Card.CardsChromeDefinition>.None,
                Filters = [],
                DashboardFilters = [],
                Sections = [],
                Cards = [],
                ToolbarBoard = Microsoft.FSharp.Core.FSharpOption<DashSpec.Modeling.Parse.Layout.LayoutBoardDefinition>.None,
                ModuleExtensions = Microsoft.FSharp.Core.FSharpOption<DashSpec.Modeling.Parse.Card.ModuleExtensionsDefinition>.None,
                ModuleDiagrams = Microsoft.FSharp.Core.FSharpOption<IReadOnlyDictionary<string, DashSpec.Modeling.Parse.Document.ModuleDiagramDefinition>>.None,
                ModuleChartChromePresets = Microsoft.FSharp.Core.FSharpOption<IReadOnlyDictionary<string, DashSpec.Modeling.Parse.Presentation.PresentationBlock>>.None,
                ModuleTooltips = Microsoft.FSharp.Core.FSharpOption<IReadOnlyDictionary<string, TooltipDefinition>>.None,
                Pages = Microsoft.FSharp.Core.FSharpOption<IReadOnlyList<DashSpec.Modeling.Parse.Document.ReportPageDefinition>>.None,
                CommandAliases = Microsoft.FSharp.Core.FSharpOption<IReadOnlyDictionary<string, string>>.None,
                FormatDefaults = new ReportFormatDefaults(),
                TimePolicy = Microsoft.FSharp.Core.FSharpOption<DashSpec.Modeling.Parse.Document.ReportTimePolicy>.None,
                RowTypes = Microsoft.FSharp.Core.FSharpOption<IReadOnlyDictionary<string, DashSpec.Modeling.Core.RowTypeDef>>.None,
                DataFlowPath = Microsoft.FSharp.Core.FSharpOption<string>.None,
                DataFlow = Microsoft.FSharp.Core.FSharpOption<DashSpec.Modeling.Parse.DataFlow.DataFlowModule>.None,
                ReportScopeFlow = Microsoft.FSharp.Core.FSharpOption<DashSpec.Modeling.Parse.Document.ScopeFlowDefinition>.None,
                WiringGraph = DashSpec.Modeling.Parse.Document.DocumentWiringGraphBuilder.build(
                    new DashboardDocument
                    {
                        Id = "demo",
                        Title = "Demo",
                        ConnectorId = Microsoft.FSharp.Core.FSharpOption<string>.Some("fake"),
                        SqlDialect = SqlDialect.TSql,
                        DiagramLibraryPath = Microsoft.FSharp.Core.FSharpOption<string>.None,
                        Palette = Microsoft.FSharp.Core.FSharpOption<DashSpec.Modeling.Parse.Palette.PaletteDocument>.None,
                        ColorPalette = Microsoft.FSharp.Core.FSharpOption<string>.None,
                        Layout = new LayoutDefinition { Columns = 12 },
                        FiltersChrome = new FiltersChromeDefinition(),
                        CardsChrome = Microsoft.FSharp.Core.FSharpOption<DashSpec.Modeling.Parse.Card.CardsChromeDefinition>.None,
                        Filters = [],
                        DashboardFilters = [],
                        Sections = [],
                        Cards = [],
                        ToolbarBoard = Microsoft.FSharp.Core.FSharpOption<DashSpec.Modeling.Parse.Layout.LayoutBoardDefinition>.None,
                        ModuleExtensions = Microsoft.FSharp.Core.FSharpOption<DashSpec.Modeling.Parse.Card.ModuleExtensionsDefinition>.None,
                        ModuleDiagrams = Microsoft.FSharp.Core.FSharpOption<IReadOnlyDictionary<string, DashSpec.Modeling.Parse.Document.ModuleDiagramDefinition>>.None,
                        ModuleChartChromePresets = Microsoft.FSharp.Core.FSharpOption<IReadOnlyDictionary<string, DashSpec.Modeling.Parse.Presentation.PresentationBlock>>.None,
                        ModuleTooltips = Microsoft.FSharp.Core.FSharpOption<IReadOnlyDictionary<string, TooltipDefinition>>.None,
                        Pages = Microsoft.FSharp.Core.FSharpOption<IReadOnlyList<DashSpec.Modeling.Parse.Document.ReportPageDefinition>>.None,
                        CommandAliases = Microsoft.FSharp.Core.FSharpOption<IReadOnlyDictionary<string, string>>.None,
                        FormatDefaults = new ReportFormatDefaults(),
                        TimePolicy = Microsoft.FSharp.Core.FSharpOption<DashSpec.Modeling.Parse.Document.ReportTimePolicy>.None,
                        RowTypes = Microsoft.FSharp.Core.FSharpOption<IReadOnlyDictionary<string, DashSpec.Modeling.Core.RowTypeDef>>.None,
                        DataFlowPath = Microsoft.FSharp.Core.FSharpOption<string>.None,
                        DataFlow = Microsoft.FSharp.Core.FSharpOption<DashSpec.Modeling.Parse.DataFlow.DataFlowModule>.None,
                        ReportScopeFlow = Microsoft.FSharp.Core.FSharpOption<DashSpec.Modeling.Parse.Document.ScopeFlowDefinition>.None,
                        WiringGraph = DashSpec.Modeling.Core.WiringGraphModule.empty,
                    }),
            };
            return new ReportCompileResult(doc, []);
        }

        public string? ReadRuntimePath(string text) => runtimePath;

        public DashSpec.Modeling.Parse.Host.HostDocument ParseHost(string text, string? specDirectory = null) =>
            throw new NotSupportedException();

        public DashSpec.Modeling.Parse.Host.HostDocument ParseHostFile(string path) =>
            throw new NotSupportedException();

        public DashSpec.Modeling.Parse.Catalog.CatalogDocument ParseCatalog(string text) =>
            throw new NotSupportedException();

        public DashSpec.Modeling.Parse.Catalog.CatalogDocument ParseCatalogFile(string path) =>
            throw new NotSupportedException();

        public DashSpec.Modeling.Parse.Runtime.RuntimeDocument ParseRuntime(string text) =>
            throw new NotSupportedException();

        public DashSpec.Modeling.Parse.Layout.LayoutBoardDefinition ParseLayout(string text) =>
            throw new NotSupportedException();

        public string? TryDiscoverHostSpecPath(string directory, bool skipLocalConfig = false) =>
            null;

        public string ReadEmbeddedUnit(string logicalPath) =>
            string.Empty;
    }

    [Fact]
    public async Task Bootstrap_uses_compiler_and_connector_resolver()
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
            new ReportFieldOptionsLoader(new FakeFieldCache(), Microsoft.Extensions.Logging.Abstractions.NullLogger<ReportFieldOptionsLoader>.Instance));

        var dir = Path.Combine(Path.GetTempPath(), "dashspec-bootstrap-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "x.dashspec");
        await File.WriteAllTextAsync(path, text);

        var result = await bootstrap.LoadFromTextAsync(
            text,
            path,
            "test",
            options: new ReportLoadOptions { LoadFieldOptions = false });

        Assert.Equal("demo", result.Document.Id);
        Assert.Equal("fake", result.Connector.Id);
        Assert.Equal("test", result.SourceLabel);
    }

    [Fact]
    public async Task A_module_without_runtime_loads_when_no_card_reads_a_connector()
    {
        const string text = "module input demo\nend input\n";
        var bootstrap = new ReportSpecBootstrap(
            new StubCompiler(runtimePath: null),
            new FakePaths(),
            new FakeResolver(),
            new FakeParseOptions(),
            new FakeEnv { DefaultSpecDirectory = Path.GetTempPath() },
            new ReportFieldOptionsLoader(new FakeFieldCache(), Microsoft.Extensions.Logging.Abstractions.NullLogger<ReportFieldOptionsLoader>.Instance));

        var dir = Path.Combine(Path.GetTempPath(), "dashspec-bootstrap-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "x.ds");
        await File.WriteAllTextAsync(path, text);

        var result = await bootstrap.LoadFromTextAsync(text, path, "test", options: new ReportLoadOptions { LoadFieldOptions = false });

        Assert.Equal("demo", result.Document.Id);
        Assert.Equal(string.Empty, result.RuntimeConfigPath);
        await Assert.ThrowsAsync<InvalidOperationException>(() => result.Connector.QueryAsync(new CompiledQuery("SELECT 1", [], new RowTypeSchema("r", [new RowFieldSchema("v", DashPrimitiveKind.String)]))));
    }
}
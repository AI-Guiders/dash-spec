using DashSpec.Abstractions.Connectors;
using DashSpec.Abstractions.Data;
using DashSpec.Abstractions.Query;
using DashSpec.Execution.Runtime;
using DashSpec.Execution.Bootstrap;
using DashSpec.Execution.Compilation;
using DashSpec.Execution.Runtime.Platform;
using DashSpec.Execution.Runtime.Session;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

using DashSpec.Compiler.Contract;

namespace DashSpec.Platform.Session.Tests;

public sealed class ReportSessionBootstrapTests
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
            var filters = new List<FilterDefinition>
            {
                FilterTestData.Date("usage_date", null, "t.usage_date")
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
                filters,
                ["usage_date"],
                [],
                []);
            return new ReportCompileResult(doc, []);
        }
    }

    [Fact]
    public async Task ReportSession_loads_via_bootstrap_and_mutates_date_filter()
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

        var session = new ReportSession(bootstrap);
        var dir = Path.Combine(Path.GetTempPath(), "dashspec-l3-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "x.dashspec");
        await File.WriteAllTextAsync(path, text);

        await session.LoadFromTextAsync(text, path, options: new ReportLoadOptions { LoadFieldOptions = false });

        Assert.Equal("demo", session.Document.Id);
        session.ApplyDateFilter("usage_date", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var range = session.Filters.GetDate("usage_date");
        Assert.True(range.HasValue);
        Assert.Equal(new DateOnly(2026, 1, 1), range!.Value.From);
        Assert.Equal(new DateOnly(2026, 1, 31), range.Value.To);
    }
}

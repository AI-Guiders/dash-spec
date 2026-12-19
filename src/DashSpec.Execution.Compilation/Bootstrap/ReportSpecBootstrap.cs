using DashSpec.Abstractions.Connectors;
using DashSpec.Execution.Parsing;
using DashSpec.Execution.Runtime;
using DashSpec.Execution.Resolution;
using DashSpec.Execution.Runtime.Platform;
using DashSpec.Modeling.Parse.Layout;

using DashSpec.Compiler.Contract;

namespace DashSpec.Execution.Bootstrap;

/// <summary>Platform spec bootstrap — compile, library, connector, filters (host/surface-blazor/separation-and-contract-testing, phase B2).</summary>
public sealed class ReportSpecBootstrap(
    IReportCompiler reportCompiler,
    IReportRuntimePaths runtimePaths,
    IReportConnectorResolver connectorResolver,
    IReportParseOptionsSource parseOptionsSource,
    IReportBootstrapEnvironment environment,
    ReportFieldOptionsLoader fieldOptionsLoader) : IReportSpecBootstrap
{
    public async Task<ReportBootstrapResult> LoadFromTextAsync(
        string text,
        string specFullPath,
        string sourceLabel,
        CancellationToken cancellationToken = default,
        ReportLoadOptions? options = null)
    {
        options ??= new ReportLoadOptions();
        // A module without a runtime has no data provider: its cards read data sinks (plugins/input/input-module).
        var configPath = string.IsNullOrWhiteSpace(reportCompiler.ReadRuntimePath(text))
            ? string.Empty
            : runtimePaths.ResolveRuntimeConfigPath(
                specFullPath,
                text,
                environment.DefaultSpecDirectory);

        var specDirectory = Path.GetDirectoryName(specFullPath);
        if (!DashSpec.Execution.Compilation.PrecompiledReportBundle.TryGetOrCompile(
                text,
                specFullPath,
                environment.DefaultSpecDirectory,
                reportCompiler,
                parseOptionsSource.CreateOptions,
                out var cached))
        {
            throw new InvalidOperationException($"Module '{specFullPath}' could not be compiled.");
        }

        var document = cached.Document;
        var library = cached.Library;
        var slotPlane = cached.SlotPlane;

        var connector = configPath.Length == 0
            ? NoDataConnector.Instance
            : connectorResolver.Resolve(configPath, document.ConnectorId?.Value);
        var filterIndex = DashboardBootstrap.IndexFilters(document);
        var filters = DashboardBootstrap.CreateInitialFilters(document, DateOnly.FromDateTime(DateTime.UtcNow));
        var fieldOptions = options.LoadFieldOptions
            ? await fieldOptionsLoader
                .LoadAsync(document, connector, configPath, cancellationToken, options.FieldOptionsTimeout)
                .ConfigureAwait(false)
            : FieldOptionsCatalog.Empty;

        return new ReportBootstrapResult(
            document,
            library,
            connector,
            filterIndex,
            filters,
            fieldOptions,
            sourceLabel,
            specDirectory,
            configPath,
            slotPlane);
    }

    public Task<FieldOptionsCatalog> LoadFieldOptionsAsync(
        DashboardDocument document,
        IDataSourceConnector connector,
        string runtimeConfigPath,
        CancellationToken cancellationToken = default,
        TimeSpan? timeout = null,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? currentSelections = null) =>
        fieldOptionsLoader.LoadAsync(
            document,
            connector,
            runtimeConfigPath,
            cancellationToken,
            timeout ?? TimeSpan.FromSeconds(20),
            currentSelections);
}

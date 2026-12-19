using DashSpec.Abstractions.Connectors;

namespace DashSpec.Execution.Runtime.Platform;

/// <summary>Load parsed document, library, filters, and connector from spec text (host/surface-blazor/separation-and-contract-testing).</summary>
public interface IReportSpecBootstrap
{
    Task<ReportBootstrapResult> LoadFromTextAsync(
        string text,
        string specFullPath,
        string sourceLabel,
        CancellationToken cancellationToken = default,
        ReportLoadOptions? options = null);

    Task<FieldOptionsCatalog> LoadFieldOptionsAsync(
        DashboardDocument document,
        IDataSourceConnector connector,
        string runtimeConfigPath,
        CancellationToken cancellationToken = default,
        TimeSpan? timeout = null,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? currentSelections = null);
}


using DashSpec.Abstractions.Connectors;
using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Parse.Layout;

namespace DashSpec.Execution.Runtime.Platform;

/// <summary>Resolved spec + runtime connector after bootstrap (host/surface-blazor/separation-and-contract-testing); the assembled slot plane rides it ([presentation/layout/assembled-slot-plane]).</summary>
public sealed record ReportBootstrapResult(
    DashboardDocument Document,
    SpecLibrary? Library,
    IDataSourceConnector Connector,
    IReadOnlyDictionary<string, FilterDefinition> FilterIndex,
    FilterState Filters,
    FieldOptionsCatalog FieldOptions,
    string SourceLabel,
    string? SpecDirectory,
    string RuntimeConfigPath,
    SlotPlane? SlotPlane = null);



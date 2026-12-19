
namespace DashSpec.Compiler.Contract;

/// <summary>Document compile output (language/document/import-namespaces front-end via <see cref="IReportCompiler"/>).</summary>
public sealed record ReportCompileResult(
    DashboardDocument Document,
    IReadOnlyList<DashSpecDiagnostic> Diagnostics);

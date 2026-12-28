namespace DashSpec.Execution.Runtime;

/// <summary>Flow type-check diagnostics carried by the imported flow module
/// (data/transform/port-type-inference: DFLOW010 declared output vs inferred, DFLOW011 opaque
/// step without an explicit port type, DFLOW012/DFLOW013 composite checks) — the same list the
/// editor/LSP reports per file. The assembled report reads them here so a compiled dashboard
/// and the editor agree: an inferred-type contradiction is not silently dropped.</summary>
internal static class FlowAnalyzer
{
    public static void CollectErrors(DashboardDocument document, List<string> errors)
    {
        if (document.DataFlow is null)
        {
            return;
        }

        foreach (var issue in document.DataFlow.Value.Diagnostics)
        {
            errors.Add($"[{issue.Code}] {issue.Message}");
        }
    }
}

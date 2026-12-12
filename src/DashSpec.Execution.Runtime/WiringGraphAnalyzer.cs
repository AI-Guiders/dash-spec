namespace DashSpec.Execution.Runtime;

internal static class WiringGraphAnalyzer
{
    public static void CollectErrors(DashboardDocument document, List<string> errors)
    {
        if (document.WiringGraph is null)
        {
            return;
        }

        foreach (var issue in DashSpec.Modeling.Core.WiringGraphModule.validate(document.WiringGraph))
        {
            errors.Add($"[{issue.Code}] {issue.Message}");
        }
    }
}

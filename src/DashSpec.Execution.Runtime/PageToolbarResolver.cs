
namespace DashSpec.Execution.Runtime;

public static class PageToolbarResolver
{
    public static LayoutBoardDefinition? ResolveActiveToolbarBoard(
        DashboardDocument document,
        string? activeSectionId,
        string? activePageId)
    {
        if (string.IsNullOrWhiteSpace(activePageId) || document.Pages?.Value is null)
        {
            return null;
        }

        var page = document.Pages.Value.FirstOrDefault(p =>
            string.Equals(p.Id, activePageId, StringComparison.OrdinalIgnoreCase) &&
            (string.IsNullOrWhiteSpace(p.SectionId?.Value) ||
             string.IsNullOrWhiteSpace(activeSectionId) ||
             string.Equals(p.SectionId?.Value, activeSectionId, StringComparison.OrdinalIgnoreCase)));

        return page?.ToolbarBoard?.Value;
    }

    public static FilterDeriveDefinition? ResolveUsageDateDerive(
        DashboardDocument document,
        string? activeSectionId,
        string? activePageId)
    {
        if (string.IsNullOrWhiteSpace(activePageId) || document.Pages?.Value is null)
        {
            return null;
        }

        var page = document.Pages.Value.FirstOrDefault(p =>
            string.Equals(p.Id, activePageId, StringComparison.OrdinalIgnoreCase) &&
            (string.IsNullOrWhiteSpace(p.SectionId?.Value) ||
             string.IsNullOrWhiteSpace(activeSectionId) ||
             string.Equals(p.SectionId?.Value, activeSectionId, StringComparison.OrdinalIgnoreCase)));

        return page?.UsageDateDerive?.Value;
    }
}

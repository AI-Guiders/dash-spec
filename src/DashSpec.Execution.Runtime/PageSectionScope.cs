
namespace DashSpec.Execution.Runtime;

public static class PageSectionScope
{
    public static bool PageBelongsToSection(ReportPageDefinition page, string sectionId) =>
        string.IsNullOrWhiteSpace(page.SectionId?.Value) ||
        string.Equals(page.SectionId?.Value, sectionId, StringComparison.OrdinalIgnoreCase);

    public static IReadOnlyList<ReportPageDefinition> FilterForSection(
        IReadOnlyList<ReportPageDefinition>? pages,
        string sectionId) =>
        (pages ?? [])
            .Where(page => PageBelongsToSection(page, sectionId))
            .ToList();

    public static bool SectionDeclaresPages(
        IReadOnlyList<ReportPageDefinition>? pages,
        string sectionId,
        int sectionCount) =>
        (pages ?? []) switch
        {
            { Count: 0 } => false,
            var list when list.Any(page =>
                string.Equals(page.SectionId?.Value, sectionId, StringComparison.OrdinalIgnoreCase)) => true,
            var list when sectionCount == 1 &&
                          list.All(page => string.IsNullOrWhiteSpace(page.SectionId?.Value)) => true,
            _ => false,
        };
}

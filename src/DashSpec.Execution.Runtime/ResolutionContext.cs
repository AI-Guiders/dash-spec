
namespace DashSpec.Execution.Runtime;

/// <summary>Inputs for <see cref="DisplayResolution"/> (compiler/resolution/registry).</summary>
public sealed record ResolutionContext(
    ResolutionMode Mode,
    DashboardDocument Document,
    CatalogEntryDefinition? CatalogEntry = null,
    SectionDefinition? Section = null)
{
    public static ResolutionContext ForCatalog(
        DashboardDocument document,
        CatalogEntryDefinition entry,
        SectionDefinition? section = null) =>
        new(ResolutionMode.CatalogProd, document, entry, section);

    public static ResolutionContext ForSoak(DashboardDocument document, SectionDefinition? section = null) =>
        new(ResolutionMode.SoakDev, document, null, section);

    public static ResolutionContext ForEmbed(
        DashboardDocument document,
        CatalogEntryDefinition? entry = null,
        SectionDefinition? section = null) =>
        new(ResolutionMode.DashboardEmbed, document, entry, section);
}

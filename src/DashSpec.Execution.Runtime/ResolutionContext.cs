
namespace DashSpec.Execution.Runtime;

/// <summary>Inputs for <see cref="DisplayResolution"/> (compiler/resolution/registry).</summary>
public sealed record ResolutionContext(
    ResolutionMode Mode,
    DashboardDocument Document,
    CatalogEntryDefinition? CatalogEntry = null,
    SectionDefinition? Tab = null)
{
    public static ResolutionContext ForCatalog(
        DashboardDocument document,
        CatalogEntryDefinition entry,
        SectionDefinition? tab = null) =>
        new(ResolutionMode.CatalogProd, document, entry, tab);

    public static ResolutionContext ForSoak(DashboardDocument document, SectionDefinition? tab = null) =>
        new(ResolutionMode.SoakDev, document, null, tab);

    public static ResolutionContext ForEmbed(
        DashboardDocument document,
        CatalogEntryDefinition? entry = null,
        SectionDefinition? tab = null) =>
        new(ResolutionMode.DashboardEmbed, document, entry, tab);
}

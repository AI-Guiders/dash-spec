namespace DashSpec.Execution.Runtime;

/// <summary>Host load context for display resolution (compiler/resolution/registry, «Режимы (mode)»).</summary>
public enum ResolutionMode
{
    /// <summary>Report opened through a catalog entry → section module.</summary>
    CatalogProd,

    /// <summary><c>@dashboard</c> embed with <c>section { dashspec … }</c>.</summary>
    DashboardEmbed,

    /// <summary>Direct `.ds` spec or dev upload without a catalog entry.</summary>
    SoakDev,
}

namespace DashSpec.Abstractions.Hosting;

public interface IHostPathResolver
{
    string ResolveSpecPath(string contentRoot, string specPath);

    string ResolveCatalogPath(string contentRoot, string catalogPath);

    string? ResolveHostModulePath(string contentRoot, string? hostModuleReference);

    string ToHostSpecReference(string contentRoot, string specFullPath);

    string ResolveSpecLibraryPath(
        string specFullPath,
        string? libraryRelative,
        string? libraryFallbackDirectory = null);

    string ResolveRuntimeConfigPath(
        string specFullPath,
        string specText,
        string? configFallbackDirectory = null);
}

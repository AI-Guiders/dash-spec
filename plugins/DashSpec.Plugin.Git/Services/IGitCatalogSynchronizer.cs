using DashSpec.Plugin.Git.Configuration;

namespace DashSpec.Plugin.Git.Services;

public interface IGitCatalogSynchronizer
{
    bool PrepareDeferredSync(GitCatalogOptions options);

    string SyncRepository(GitCatalogOptions options, string cacheDirectory);

    string ResolveCacheDirectory(GitCatalogOptions options, string contentRoot);
}

using DashSpec.Abstractions.Hosting;
using DashSpec.Abstractions.Viewer;
using DashSpec.Compiler.Contract;
using DashSpec.Execution.Parsing;
using DashSpec.Plugin.Git.Configuration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace DashSpec.Plugin.Git.Services;

public sealed class GitCatalogSyncService(
    IReportCompiler reportCompiler,
    GitCatalogOptions options,
    CatalogSourceState catalogState,
    IWebHostEnvironment environment,
    IGitCatalogSynchronizer gitCatalogSynchronizer,
    IDevSpecReloadSignal reloadSignal,
    ILogger<GitCatalogSyncService> logger)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private byte[] _lastCatalogHash = TryReadBytes(catalogState.Current.FullPath);

    public bool IsEnabled => options.Enabled && !string.IsNullOrWhiteSpace(options.Url);
    public void ValidateConfiguration() => gitCatalogSynchronizer.PrepareDeferredSync(options);


    public async Task<GitCatalogSyncResult> SyncAsync(CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
        {
            return GitCatalogSyncResult.Disabled();
        }

        if (!await _gate.WaitAsync(0, cancellationToken).ConfigureAwait(false))
        {
            return GitCatalogSyncResult.Busy();
        }

        try
        {
            var cacheDirectory = gitCatalogSynchronizer.ResolveCacheDirectory(
                options,
                environment.ContentRootPath);
            var catalogPath = await Task.Run(
                    () => gitCatalogSynchronizer.SyncRepository(options, cacheDirectory),
                    cancellationToken)
                .ConfigureAwait(false);

            var bytes = await File.ReadAllBytesAsync(catalogPath, cancellationToken).ConfigureAwait(false);
            var pathChanged = !string.Equals(
                Path.GetFullPath(catalogState.Current.FullPath),
                Path.GetFullPath(catalogPath),
                StringComparison.OrdinalIgnoreCase);
            var changed = pathChanged || !bytes.AsSpan().SequenceEqual(_lastCatalogHash);
            if (changed)
            {
                _lastCatalogHash = bytes;
                var document = reportCompiler.ParseCatalogFile(catalogPath);
                catalogState.Replace(new CatalogBootstrap(document, catalogPath));
                logger.LogInformation("Git catalog updated, requesting reload: {Path}", catalogPath);
                reloadSignal.Notify();
            }

            return GitCatalogSyncResult.Ok(changed, catalogPath);
        }
        finally
        {
            _gate.Release();
        }
    }

    private static byte[] TryReadBytes(string? path)
    {
        try
        {
            return !string.IsNullOrWhiteSpace(path) && File.Exists(path)
                ? File.ReadAllBytes(path)
                : [];
        }
        catch
        {
            return [];
        }
    }
}

public sealed record GitCatalogSyncResult(string Status, bool Changed, string? CatalogPath, int HttpStatus)
{
    public static GitCatalogSyncResult Ok(bool changed, string catalogPath) =>
        new("ok", changed, catalogPath, StatusCodes.Status200OK);

    public static GitCatalogSyncResult Busy() =>
        new("busy", false, null, StatusCodes.Status202Accepted);

    public static GitCatalogSyncResult Disabled() =>
        new("disabled", false, null, StatusCodes.Status503ServiceUnavailable);
}

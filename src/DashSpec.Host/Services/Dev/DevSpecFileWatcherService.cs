using DashSpec.Host.Configuration;

namespace DashSpec.Host.Services.Dev;

public sealed class DevSpecFileWatcherService(
    IWebHostEnvironment environment,
    DashSpecHostContext hostContext,
    DevSpecReloadNotifier reloadNotifier,
    ILogger<DevSpecFileWatcherService> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!environment.IsDevelopment())
        {
            return Task.CompletedTask;
        }

        var relative = hostContext.DefaultSpecRelativePath;
        if (string.IsNullOrWhiteSpace(relative))
        {
            return Task.CompletedTask;
        }

        var specDir = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(hostContext.Catalog.FullPath)!, ".."));
        var watcher = new FileSystemWatcher(specDir)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
        };

        watcher.Changed += (_, e) => OnSpecFileChanged(e.FullPath);
        watcher.Created += (_, e) => OnSpecFileChanged(e.FullPath);
        watcher.Renamed += (_, e) => OnSpecFileChanged(e.FullPath);
        watcher.EnableRaisingEvents = true;

        stoppingToken.Register(() =>
        {
            watcher.EnableRaisingEvents = false;
            watcher.Dispose();
        });

        logger.LogInformation("Dev file watcher: watching {Directory}", specDir);
        return Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private void OnSpecFileChanged(string? fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath))
        {
            return;
        }

        var ext = Path.GetExtension(fullPath);
        if (!IsWatchedExtension(ext))
        {
            return;
        }

        logger.LogInformation("Dev file watcher: {File} changed, requesting reload", Path.GetFileName(fullPath));
        DashSpec.Execution.Compilation.PrecompiledReportBundle.InvalidateAll();
        reloadNotifier.Notify();
    }

    /// <summary>
    /// design/host/dev-spec/resolve-and-dashboard-palette: the living file types of a report folder — unit
    /// files, runtime settings and SQL. The retired module types are not watched: no file of those types is
    /// left in the tree, the samples or the reports.
    /// </summary>
    public static bool IsWatchedExtension(string? extension) =>
        string.Equals(extension, ".ds", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(extension, ".toml", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(extension, ".sql", StringComparison.OrdinalIgnoreCase);
}

using DashSpec.Abstractions.Hosting;
using DashSpec.Plugin.Git.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DashSpec.Plugin.Git.Services;

public sealed class GitCatalogSyncBackgroundService(
    GitCatalogSyncService syncService,
    GitCatalogOptions options,
    GitCatalogSettingsHandler settingsHandler,
    IServiceScopeFactory scopeFactory,
    ILogger<GitCatalogSyncBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LoadPersistedSettings();
        syncService.ValidateConfiguration();
        var firstPoll = true;
        while (!stoppingToken.IsCancellationRequested)
        {
            if (!firstPoll)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromMinutes(Math.Max(1, options.PullIntervalMinutes)), stoppingToken)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }

            firstPoll = false;
            if (!syncService.IsEnabled)
            {
                continue;
            }

            try
            {
                var result = await syncService.SyncAsync(stoppingToken).ConfigureAwait(false);
                if (result.Status == "busy")
                {
                    logger.LogDebug("Git catalog poll skipped — sync already in progress");
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Git catalog pull failed; will retry in {Minutes} min", options.PullIntervalMinutes);
            }
        }
    }

    private void LoadPersistedSettings()
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var settingsStore = scope.ServiceProvider.GetRequiredService<IHostSettingsStore>();
            foreach (var (key, value) in settingsStore.GetSection(GitCatalogOptions.SettingsSectionId))
            {
                settingsHandler.Apply(key, value);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not load persisted Git catalog settings; using bootstrap configuration.");
        }
    }
}

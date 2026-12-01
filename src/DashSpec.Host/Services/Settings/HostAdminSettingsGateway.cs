using System.Globalization;
using DashSpec.Admin;
using DashSpec.Host.Configuration;
using DashSpec.Host.Services.Git;
using DashSpec.Host.Services.Telemetry;
using DashSpec.Modeling.Parse.Texts;
using DashSpec.Surface.Blazor.Services.Presentation;

namespace DashSpec.Host.Services.Settings;

/// <summary>
/// Host implementation of <see cref="IAdminSettingsGateway"/> (DASHSPEC-ADR-0140).
/// Maps <c>stdlib/admin/host_admin.ds</c> field keys and action IDs to <see cref="HostSettingsService"/>
/// and <see cref="GitCatalogSyncService"/>.
/// </summary>
public sealed class HostAdminSettingsGateway(
    HostSettingsService settings,
    GitCatalogSyncService gitSync,
    HostTelemetryStore telemetry,
    DashSpecTomlRoot bootstrap,
    HostExternalLinksProvider externalLinks) : IAdminSettingsGateway
{
    public void LoadValues(
        IDictionary<string, string> values,
        ISet<string> configuredSecrets,
        string webhookUrl,
        out IReadOnlyList<AdminExternalLink> links)
    {
        var git = bootstrap.CatalogGit;
        values["access.api_key"] = "";
        values["catalog_git.enabled"] = git.Enabled ? "true" : "false";
        values["catalog_git.url"] = git.Url;
        values["catalog_git.branch"] = string.IsNullOrWhiteSpace(git.Branch) ? "main" : git.Branch;
        values["catalog_git.path"] = git.Path;
        values["catalog_git.pull_interval_minutes"] = (git.PullIntervalMinutes > 0 ? git.PullIntervalMinutes : 5).ToString(CultureInfo.InvariantCulture);
        values["catalog_git.username"] = git.Username ?? "";
        values["catalog_git.password"] = "";
        values["catalog_git.sync_repo_slug"] = git.SyncRepoSlug ?? "";
        values["catalog_git.sync_allow_unsigned"] = git.SyncAllowUnsigned ? "true" : "false";
        values["sync.webhook_url"] = webhookUrl;
        values["catalog_git.sync_webhook_secret"] = "";

        var pres = bootstrap.Presentation;
        values["presentation.display_time_zone"] = string.IsNullOrWhiteSpace(pres.DisplayTimeZone) ? "Europe/Moscow" : pres.DisplayTimeZone;
        values["presentation.language"] = string.IsNullOrWhiteSpace(pres.Language) ? "ru-RU" : pres.Language;
        values["presentation.color_scheme"] = pres.ColorScheme ?? "";
        values["presentation.large_field_filter_layout"] = string.Equals(pres.LargeFieldFilterLayout?.Trim(), "expand", StringComparison.OrdinalIgnoreCase)
            ? "expand"
            : "scroll";

        RefreshSecrets(configuredSecrets);

        links = externalLinks.ForStartupRuntime()
            .Select(static l => new AdminExternalLink(l.Label, l.Label, l.Url, l.Target, l.Topbar, l.Settings))
            .ToList();
    }

    public async Task<string> ExecuteActionAsync(
        string actionId,
        IDictionary<string, string> values,
        ISet<string> configuredSecrets,
        SurfaceTextCatalog texts)
    {
        switch (actionId.Trim().ToLowerInvariant())
        {
            case "save_access":
                settings.UpsertSecret(HostSettingsSections.SectionAccess, "api_key", Get(values, "access.api_key"));
                values["access.api_key"] = "";
                RefreshSecrets(configuredSecrets);
                return texts["admin.msg.access_saved"];

            case "save_catalog":
            {
                var sec = HostSettingsSections.SectionCatalogGit;
                settings.Upsert(sec, "enabled", string.Equals(Get(values, "catalog_git.enabled"), "true", StringComparison.OrdinalIgnoreCase) ? "true" : "false");
                settings.Upsert(sec, "url", Get(values, "catalog_git.url").Trim());
                var branch = Get(values, "catalog_git.branch").Trim();
                settings.Upsert(sec, "branch", string.IsNullOrWhiteSpace(branch) ? "main" : branch);
                settings.Upsert(sec, "path", Get(values, "catalog_git.path").Trim());
                var interval = int.TryParse(Get(values, "catalog_git.pull_interval_minutes"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var mins)
                    ? Math.Clamp(mins, 1, 24 * 60)
                    : 5;
                settings.Upsert(sec, "pull_interval_minutes", interval.ToString(CultureInfo.InvariantCulture));
                settings.Upsert(sec, "username", Get(values, "catalog_git.username").Trim());
                settings.Upsert(sec, "sync_repo_slug", Get(values, "catalog_git.sync_repo_slug").Trim());
                settings.Upsert(sec, "sync_allow_unsigned", string.Equals(Get(values, "catalog_git.sync_allow_unsigned"), "true", StringComparison.OrdinalIgnoreCase) ? "true" : "false");
                settings.UpsertSecret(sec, "password", Get(values, "catalog_git.password"));
                values["catalog_git.password"] = "";
                RefreshSecrets(configuredSecrets);
                return texts["admin.msg.catalog_saved"];
            }

            case "sync_catalog":
            {
                var res = await gitSync.SyncAsync().ConfigureAwait(false);
                return $"{res.Status} (changed={res.Changed}, path={res.CatalogPath})";
            }

            case "generate_webhook_secret":
            {
                values["catalog_git.sync_webhook_secret"] = settings.GenerateSyncWebhookSecret();
                RefreshSecrets(configuredSecrets);
                return texts["admin.msg.webhook_secret_saved"];
            }

            case "save_presentation":
            {
                var sec = HostSettingsSections.SectionPresentation;
                var tz = Get(values, "presentation.display_time_zone").Trim();
                settings.Upsert(sec, HostSettingsSections.KeyDisplayTimeZone, string.IsNullOrEmpty(tz) ? "Europe/Moscow" : tz);
                var lang = Get(values, "presentation.language").Trim();
                settings.Upsert(sec, HostSettingsSections.KeyLanguage, string.IsNullOrEmpty(lang) ? "ru-RU" : lang);
                var cs = Get(values, "presentation.color_scheme").Trim().ToLowerInvariant();
                settings.Upsert(sec, HostSettingsSections.KeyColorScheme, cs);
                var lf = string.Equals(Get(values, "presentation.large_field_filter_layout").Trim(), "expand", StringComparison.OrdinalIgnoreCase)
                    ? "expand"
                    : "scroll";
                settings.Upsert(sec, HostSettingsSections.KeyLargeFieldFilterLayout, lf);
                return texts["admin.msg.presentation_saved"];
            }

            case "export_settings":
                return settings.ExportTomlFragment();

            default:
                throw new InvalidOperationException($"Unknown admin action '{actionId}'.");
        }
    }

    public (string? SpecText, string? SpecPath) GetSelfMonitoringSpec() =>
        (telemetry.SelfMonitoringSpecText, telemetry.SelfMonitoringSpecPath);

    private static string Get(IDictionary<string, string> values, string key) =>
        values.TryGetValue(key, out var v) ? v ?? "" : "";

    private void RefreshSecrets(ISet<string> configuredSecrets)
    {
        configuredSecrets.Clear();
        if (settings.HasSecret(HostSettingsSections.SectionAccess, "api_key"))
        {
            configuredSecrets.Add("access.api_key");
        }
        if (settings.HasSecret(HostSettingsSections.SectionCatalogGit, "password"))
        {
            configuredSecrets.Add("catalog_git.password");
        }
        if (settings.HasSecret(HostSettingsSections.SectionCatalogGit, "sync_webhook_secret"))
        {
            configuredSecrets.Add("catalog_git.sync_webhook_secret");
        }
    }
}

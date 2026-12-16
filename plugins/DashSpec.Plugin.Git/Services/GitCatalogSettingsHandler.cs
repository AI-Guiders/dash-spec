using System.Globalization;
using System.Text;
using DashSpec.Abstractions.Hosting;
using DashSpec.Plugin.Git.Configuration;

namespace DashSpec.Plugin.Git.Services;

/// <summary>Applies Git-owned Host-setting rows and formats their redacted backup section.</summary>
public sealed class GitCatalogSettingsHandler(GitCatalogOptions options) : IHostSettingsSectionHandler
{
    public string SectionId => GitCatalogOptions.SettingsSectionId;

    public void Apply(string key, string value)
    {
        switch (key.Trim().ToLowerInvariant())
        {
            case "enabled" when bool.TryParse(value, out var enabled):
                options.Enabled = enabled;
                break;
            case "url":
                options.Url = value;
                break;
            case "branch":
                options.Branch = value;
                break;
            case "path":
                options.Path = value;
                break;
            case "pull_interval_minutes" when int.TryParse(value, out var minutes) && minutes > 0:
                options.PullIntervalMinutes = minutes;
                break;
            case "cache_directory":
                options.CacheDirectory = value;
                break;
            case "username":
                options.Username = value;
                break;
            case "password":
                options.Password = value;
                break;
            case "sync_webhook_secret":
                options.SyncWebhookSecret = value;
                break;
            case "sync_repo_slug":
                options.SyncRepoSlug = value;
                break;
            case "sync_allow_unsigned" when bool.TryParse(value, out var unsigned):
                options.SyncAllowUnsigned = unsigned;
                break;
        }
    }

    public GitCatalogOptions CreateEffectiveOptions(IHostSettingsStore store)
    {
        var effective = options.Copy();
        foreach (var (key, value) in store.GetSection(SectionId))
        {
            Apply(effective, key, value);
        }

        return effective;
    }

    public string ExportTomlSection(IReadOnlyDictionary<string, string> values)
    {
        if (values.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        builder.AppendLine();
        builder.AppendLine($"[{SectionId}]");
        foreach (var (key, rawValue) in values.OrderBy(static pair => pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            var value = IsSecret(key) ? "***" : rawValue.Replace("\"", "\\\"", StringComparison.Ordinal);
            if (key is "enabled" or "sync_allow_unsigned")
            {
                builder.Append(key).Append(" = ").AppendLine(rawValue);
            }
            else if (key == "pull_interval_minutes" && int.TryParse(rawValue, out _))
            {
                builder.Append(key).Append(" = ").AppendLine(rawValue);
            }
            else
            {
                builder.Append(key).Append(" = \"").Append(value).AppendLine("\"");
            }
        }

        return builder.ToString();
    }

    public string GenerateSyncWebhookSecret(IHostSettingsStore store)
    {
        var secret = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))
            .ToLowerInvariant();
        store.UpsertSecret(SectionId, "sync_webhook_secret", secret);
        return secret;
    }

    private void Apply(GitCatalogOptions target, string key, string value)
    {
        switch (key.Trim().ToLowerInvariant())
        {
            case "enabled" when bool.TryParse(value, out var enabled):
                target.Enabled = enabled;
                break;
            case "url":
                target.Url = value;
                break;
            case "branch":
                target.Branch = value;
                break;
            case "path":
                target.Path = value;
                break;
            case "pull_interval_minutes" when int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes) && minutes > 0:
                target.PullIntervalMinutes = minutes;
                break;
            case "cache_directory":
                target.CacheDirectory = value;
                break;
            case "username":
                target.Username = value;
                break;
            case "password":
                target.Password = value;
                break;
            case "sync_webhook_secret":
                target.SyncWebhookSecret = value;
                break;
            case "sync_repo_slug":
                target.SyncRepoSlug = value;
                break;
            case "sync_allow_unsigned" when bool.TryParse(value, out var unsigned):
                target.SyncAllowUnsigned = unsigned;
                break;
        }
    }

    private static bool IsSecret(string key) =>
        string.Equals(key, "password", StringComparison.OrdinalIgnoreCase)
        || string.Equals(key, "sync_webhook_secret", StringComparison.OrdinalIgnoreCase);
}

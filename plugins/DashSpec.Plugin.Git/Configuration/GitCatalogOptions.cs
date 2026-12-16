using Microsoft.Extensions.Configuration;

namespace DashSpec.Plugin.Git.Configuration;

/// <summary>Configuration for the optional Git catalog source, bound from [catalog_git].</summary>
public sealed class GitCatalogOptions
{
    public const string SettingsSectionId = "catalog_git";

    public bool Enabled { get; set; }

    public string Url { get; set; } = string.Empty;

    public string Branch { get; set; } = "main";

    public string Path { get; set; } = string.Empty;

    public int PullIntervalMinutes { get; set; } = 15;

    public string CacheDirectory { get; set; } = string.Empty;

    public string Username { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string SyncWebhookSecret { get; set; } = string.Empty;

    public bool SyncAllowUnsigned { get; set; }

    public string SyncRepoSlug { get; set; } = string.Empty;

    public void MergeFrom(GitCatalogOptions overlay)
    {
        if (overlay.Enabled)
        {
            Enabled = true;
        }

        if (!string.IsNullOrWhiteSpace(overlay.Url)) Url = overlay.Url;
        if (!string.IsNullOrWhiteSpace(overlay.Branch)) Branch = overlay.Branch;
        if (!string.IsNullOrWhiteSpace(overlay.Path)) Path = overlay.Path;
        if (overlay.PullIntervalMinutes > 0) PullIntervalMinutes = overlay.PullIntervalMinutes;
        if (!string.IsNullOrWhiteSpace(overlay.CacheDirectory)) CacheDirectory = overlay.CacheDirectory;
        if (!string.IsNullOrWhiteSpace(overlay.Username)) Username = overlay.Username;
        if (!string.IsNullOrWhiteSpace(overlay.Password)) Password = overlay.Password;
        if (!string.IsNullOrWhiteSpace(overlay.SyncWebhookSecret)) SyncWebhookSecret = overlay.SyncWebhookSecret;
        if (overlay.SyncAllowUnsigned) SyncAllowUnsigned = true;
        if (!string.IsNullOrWhiteSpace(overlay.SyncRepoSlug)) SyncRepoSlug = overlay.SyncRepoSlug;
    }

    public GitCatalogOptions Copy() => new()
    {
        Enabled = Enabled,
        Url = Url,
        Branch = Branch,
        Path = Path,
        PullIntervalMinutes = PullIntervalMinutes,
        CacheDirectory = CacheDirectory,
        Username = Username,
        Password = Password,
        SyncWebhookSecret = SyncWebhookSecret,
        SyncAllowUnsigned = SyncAllowUnsigned,
        SyncRepoSlug = SyncRepoSlug,
    };

    public static GitCatalogOptions FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection("CatalogGit");
        var options = new GitCatalogOptions
        {
            Url = section["Url"] ?? string.Empty,
            Branch = section["Branch"] ?? "main",
            Path = section["Path"] ?? string.Empty,
            CacheDirectory = section["CacheDirectory"] ?? string.Empty,
            Username = section["Username"] ?? string.Empty,
            Password = section["Password"] ?? string.Empty,
            SyncWebhookSecret = section["SyncWebhookSecret"] ?? string.Empty,
            SyncRepoSlug = section["SyncRepoSlug"] ?? string.Empty,
        };
        options.Enabled = bool.TryParse(section["Enabled"], out var enabled) && enabled;
        options.SyncAllowUnsigned = bool.TryParse(section["SyncAllowUnsigned"], out var allowUnsigned) && allowUnsigned;
        options.PullIntervalMinutes = int.TryParse(section["PullIntervalMinutes"], out var minutes) && minutes > 0
            ? minutes
            : 15;
        return options;
    }
}

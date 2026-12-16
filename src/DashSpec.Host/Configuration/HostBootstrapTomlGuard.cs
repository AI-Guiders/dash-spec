namespace DashSpec.Host.Configuration;

internal static class HostBootstrapTomlGuard
{
    internal static void RejectLegacyToml(DashSpecTomlRoot bootstrap, string? configPath = null)
    {
        var where = FormatConfigPath(configPath);

        if (!string.IsNullOrWhiteSpace(bootstrap.Dashboard.CatalogPath))
        {
            throw new InvalidOperationException(
                $"[dashboard] catalog_path in {where} is removed; select the catalog through the configured host module.");
        }

        if (HasPresentationInToml(bootstrap.Presentation))
        {
            throw new InvalidOperationException(
                $"[presentation] in {where} is removed; use the presentation block in the host module.");
        }

        RejectLegacyLinks(bootstrap, configPath);
    }

    internal static void RejectLegacyRuntimeLinks(DashSpecTomlRoot runtime, string configPath) =>
        RejectLegacyLinks(runtime, configPath);

    private static void RejectLegacyLinks(DashSpecTomlRoot root, string? configPath)
    {
        if (root.Links.Count == 0)
        {
            return;
        }

        throw new InvalidOperationException(
            $"[[links]] in {FormatConfigPath(configPath)} are removed; define links in the host module.");
    }

    private static string FormatConfigPath(string? configPath) =>
        string.IsNullOrWhiteSpace(configPath) ? "dash-spec TOML" : $"'{configPath}'";

    private static bool HasPresentationInToml(PresentationTomlSection presentation) =>
        !string.IsNullOrWhiteSpace(presentation.DisplayTimeZone)
        || !string.IsNullOrWhiteSpace(presentation.ColorScheme)
        || !string.IsNullOrWhiteSpace(presentation.LargeFieldFilterLayout);
}

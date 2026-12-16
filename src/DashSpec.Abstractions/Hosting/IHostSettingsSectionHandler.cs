namespace DashSpec.Abstractions.Hosting;

/// <summary>Module-owned behavior for one section in the shared Host settings store.</summary>
public interface IHostSettingsSectionHandler
{
    string SectionId { get; }

    /// <summary>Applies a persisted value to the module's live configuration.</summary>
    void Apply(string key, string value);

    /// <summary>Formats the module's settings for the redacted TOML backup.</summary>
    string ExportTomlSection(IReadOnlyDictionary<string, string> values);
}

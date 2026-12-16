namespace DashSpec.Abstractions.Hosting;

/// <summary>Generic key-value settings storage exposed to built-in and product modules.</summary>
public interface IHostSettingsStore
{
    IReadOnlyDictionary<string, string> GetSection(string section);

    bool HasSecret(string section, string key);

    void Upsert(string section, string key, string value, string? updatedBy = "control-center");

    void UpsertSecret(string section, string key, string? incoming, string? updatedBy = "control-center");
}

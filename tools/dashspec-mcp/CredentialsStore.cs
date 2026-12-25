using System.Text.Json;

namespace DashSpecMcp;

/// <summary>Хранилище ключей и адресов: ~/.dashspec-mcp/credentials.json.
/// Пишет только auth login; секреты в git не попадают (файл в профиле пользователя).</summary>
public static class CredentialsStore
{
    private static string Dir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".dashspec-mcp");

    private static string FilePath => Path.Combine(Dir, "credentials.json");

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    public sealed record HostCredential(string Url, string? ApiKey);

    public static Dictionary<string, HostCredential> Load()
    {
        if (!File.Exists(FilePath))
        {
            return new(StringComparer.OrdinalIgnoreCase);
        }

        try
        {
            var json = JsonDocument.Parse(File.ReadAllText(FilePath));
            var result = new Dictionary<string, HostCredential>(StringComparer.OrdinalIgnoreCase);
            if (json.RootElement.TryGetProperty("hosts", out var hosts) &&
                hosts.ValueKind == JsonValueKind.Object)
            {
                foreach (var h in hosts.EnumerateObject())
                {
                    var url = h.Value.TryGetProperty("url", out var u) ? u.GetString() : null;
                    var apiKey = h.Value.TryGetProperty("apiKey", out var k) ? k.GetString() : null;
                    if (!string.IsNullOrWhiteSpace(url))
                    {
                        result[h.Name] = new HostCredential(url, apiKey);
                    }
                }
            }

            return result;
        }
        catch
        {
            return new(StringComparer.OrdinalIgnoreCase);
        }
    }

    public static void Save(string host, string url, string? apiKey)
    {
        var hosts = Load();
        hosts[host] = new HostCredential(url, string.IsNullOrWhiteSpace(apiKey) ? null : apiKey);

        Directory.CreateDirectory(Dir);
        var dto = new { hosts };
        File.WriteAllText(FilePath, JsonSerializer.Serialize(dto, Json));
    }

    public static bool Forget(string host)
    {
        var hosts = Load();
        if (!hosts.Remove(host))
        {
            return false;
        }

        Directory.CreateDirectory(Dir);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(new { hosts }, Json));
        return true;
    }
}

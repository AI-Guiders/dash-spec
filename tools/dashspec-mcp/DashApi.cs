using System.Text;
using System.Text.Json;

namespace DashSpecMcp;

/// <summary>HTTP-клиент к DashSpec Host: адрес и ключ по имени хоста.
/// Порядок разрешения ключа: env DASHSPEC_HOST_API_KEY_&lt;ИМЯ&gt; → credentials.json → без ключа
/// (хосты без gate — локальный дев и прод с VPN-периметром).</summary>
public sealed class DashApi
{
    public string ResolveUrl(string? host)
    {
        var name = string.IsNullOrWhiteSpace(host) ? "local" : host;
        if (CredentialsStore.Load().TryGetValue(name, out var saved))
        {
            return saved.Url;
        }

        var tomlUrl = HostsConfig.ResolveUrl(name);
        return string.IsNullOrWhiteSpace(tomlUrl)
            ? "http://localhost:5295"
            : tomlUrl;
    }

    public string? ResolveApiKey(string? host)
    {
        var name = string.IsNullOrWhiteSpace(host) ? "local" : host;
        var env = Environment.GetEnvironmentVariable($"DASHSPEC_HOST_API_KEY_{name.ToUpperInvariant()}");
        if (!string.IsNullOrWhiteSpace(env))
        {
            return env;
        }

        return CredentialsStore.Load().TryGetValue(name, out var saved) ? saved.ApiKey : null;
    }

    private HttpClient Client(string? host)
    {
        var client = new HttpClient();
        var key = ResolveApiKey(host);
        if (!string.IsNullOrWhiteSpace(key))
        {
            client.DefaultRequestHeaders.Add("X-Api-Key", key);
        }

        client.DefaultRequestHeaders.Add("Accept", "application/json");
        return client;
    }

    public async Task<string> GetAsync(string? host, string relativeQuery, CancellationToken ct = default)
    {
        var url = ResolveUrl(host).TrimEnd('/') + "/" + relativeQuery.TrimStart('/');
        using var client = Client(host);
        return await client.GetStringAsync(url, ct).ConfigureAwait(false);
    }

    public async Task<string> PostJsonAsync(string? host, string relativePath, string jsonBody, CancellationToken ct = default)
    {
        var url = ResolveUrl(host).TrimEnd('/') + "/" + relativePath.TrimStart('/');
        using var client = Client(host);
        using var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        var response = await client.PostAsync(url, content, ct).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"HTTP {(int)response.StatusCode}: {text}");
        }

        return text;
    }

    /// <summary>Проверка ключа живым вызовом: health endpoint доступен и (при ключе) принят.</summary>
    public static async Task<string> ProbeHealthAsync(string url, string? apiKey, CancellationToken ct = default)
    {
        using var client = new HttpClient();
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            client.DefaultRequestHeaders.Add("X-Api-Key", apiKey);
        }

        var text = await client.GetStringAsync(url.TrimEnd('/') + "/health", ct).ConfigureAwait(false);
        var json = JsonDocument.Parse(text);
        return json.RootElement.TryGetProperty("status", out var status) ? status.GetString() ?? "" : "";
    }
}

/// <summary>Адреса хостов: ~/.dashspec-mcp/hosts.toml, секция [hosts], строки `имя = "url"`.</summary>
public static class HostsConfig
{
    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".dashspec-mcp", "hosts.toml");

    public static string? ResolveUrl(string host)
    {
        if (!File.Exists(FilePath))
        {
            return null;
        }

        var inHosts = false;
        foreach (var raw in File.ReadAllLines(FilePath))
        {
            var line = raw.Trim();
            if (line.StartsWith('['))
            {
                inHosts = line.Equals("[hosts]", StringComparison.OrdinalIgnoreCase);
                continue;
            }

            if (!inHosts || line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var eq = line.IndexOf('=');
            if (eq <= 0)
            {
                continue;
            }

            var name = line[..eq].Trim();
            var value = line[(eq + 1)..].Trim().Trim('"', '\'');
            if (name.Equals(host, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        return null;
    }
}

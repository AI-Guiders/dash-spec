using System.Text;
using DashSpecMcp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

// Два режима: `auth …` — CLI управления ключами; остальное — MCP stdio-сервер.
if (args.Length > 0 && args[0].Equals("auth", StringComparison.OrdinalIgnoreCase))
{
    return await AuthCli.RunAsync(args.Skip(1).ToArray()).ConfigureAwait(false);
}

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.AddConsole(options =>
{
    // MCP говорит по stdout (JSON-RPC); логи — только в stderr.
    options.LogToStandardErrorThreshold = LogLevel.Trace;
});
builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly();
await builder.Build().RunAsync().ConfigureAwait(false);
return 0;

namespace DashSpecMcp
{
    public static class AuthCli
    {
        public static async Task<int> RunAsync(string[] args)
        {
            var verb = args.FirstOrDefault()?.ToLowerInvariant();
            switch (verb)
            {
                case "login":
                    return await LoginAsync(args.Skip(1).ToArray()).ConfigureAwait(false);
                case "list":
                    return List();
                case "forget":
                    return Forget(args.Skip(1).ToArray());
                default:
                    Console.Error.WriteLine("""
                        usage:
                          dashspec-mcp auth login --host <имя> [--url <url>] [--api-key <ключ>]
                          dashspec-mcp auth list
                          dashspec-mcp auth forget --host <имя>
                        """);
                    return 2;
            }
        }

        private static async Task<int> LoginAsync(string[] args)
        {
            var host = Option(args, "--host") ?? "local";
            var api = new DashApi();
            var url = Option(args, "--url")
                ?? api.ResolveUrl(host);
            if (string.IsNullOrWhiteSpace(url))
            {
                Console.Error.WriteLine($"--url обязателен (для '{host}' нет сохранённого адреса).");
                return 2;
            }

            var key = Option(args, "--api-key") ?? ReadSecret($"api key для '{host}' (пусто — host без gate): ");

            string status;
            try
            {
                status = await DashApi.ProbeHealthAsync(url, key).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"ключ не принят / хост недоступен: {ex.Message}");
                return 1;
            }

            CredentialsStore.Save(host, url, key);
            Console.Out.WriteLine($"ключ принят, статус хоста '{status}'; сохранено: {host} → {url}");
            return 0;
        }

        private static int List()
        {
            var hosts = CredentialsStore.Load();
            if (hosts.Count == 0)
            {
                Console.Out.WriteLine("сохранённых хостов нет (auth login …).");
                return 0;
            }

            foreach (var (name, credential) in hosts)
            {
                var masked = credential.ApiKey is null ? "без ключа" : "ключ " + new string('•', 8);
                Console.Out.WriteLine($"{name,-10} {credential.Url}  ({masked})");
            }

            return 0;
        }

        private static int Forget(string[] args)
        {
            var host = Option(args, "--host");
            if (host is null)
            {
                Console.Error.WriteLine("--host обязателен.");
                return 2;
            }

            return CredentialsStore.Forget(host) ? 0 : 1;
        }

        private static string? Option(string[] args, string name)
        {
            var index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        private static string? ReadSecret(string prompt)
        {
            Console.Out.Write(prompt);
            if (Console.IsInputRedirected)
            {
                // Неинтерактивный вызов (скрипты/CI): читаем строкой без маски.
                var line = Console.ReadLine();
                Console.Out.WriteLine();
                return line;
            }

            var value = new StringBuilder();
            while (true)
            {
                var key = Console.ReadKey(intercept: true);
                if (key.Key == ConsoleKey.Enter)
                {
                    Console.Out.WriteLine();
                    return value.ToString();
                }

                if (key.Key == ConsoleKey.Backspace && value.Length > 0)
                {
                    value.Remove(value.Length - 1, 1);
                    Console.Out.Write("\b \b");
                }
                else if (!char.IsControl(key.KeyChar))
                {
                    value.Append(key.KeyChar);
                    Console.Out.Write('*');
                }
            }
        }
    }
}

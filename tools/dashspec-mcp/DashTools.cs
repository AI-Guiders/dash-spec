using System.ComponentModel;
using ModelContextProtocol.Server;

namespace DashSpecMcp;

/// <summary>Инструменты DashSpec: каталог команд, исполнение, состояние карточек.
/// Каждый принимает host? — имя хоста из credentials/hosts.toml (по умолчанию local).
/// Stateless: execute возвращает модель после команды, state читает текущее состояние.</summary>
[McpServerToolType]
public static class DashTools
{
    private static readonly DashApi Api = new();

    [McpServerTool, Description("Каталог команд страницы отчёта DashSpec (динамический: фильтры, виды, страницы, даты).")]
    public static async Task<string> DashCapabilities(
        [Description("Id отчёта в каталоге (пусто — default)")] string entry,
        [Description("Имя хоста: local | remote (по умолчанию local)")] string? host = null)
        => await Api.GetAsync(host, "api/v1/commands/capabilities?entry=" + Uri.EscapeDataString(entry ?? ""))
            .ConfigureAwait(false);

    [McpServerTool, Description("Исполнить команду по каталогу (строка вида 'select page executive_summary' — см. dash_capabilities). Возвращает модель после команды: маршрут, фильтры, payload задетой карточки.")]
    public static async Task<string> DashExecute(
        [Description("Командная строка")] string line,
        [Description("Id отчёта (пусто — default)")] string? entry = null,
        [Description("Имя хоста (по умолчанию local)")] string? host = null)
    {
        var body = System.Text.Json.JsonSerializer.Serialize(new
        {
            line,
            entry = string.IsNullOrWhiteSpace(entry) ? null : entry,
        });
        return await Api.PostJsonAsync(host, "api/v1/commands/execute", body).ConfigureAwait(false);
    }

    [McpServerTool, Description("Состояние отчёта: все карточки с payload'ами (матрицы: xLabels/yLabels/cells; скаляры), фильтры, страницы.")]
    public static async Task<string> DashState(
        [Description("Id отчёта (пусто — default)")] string? entry = null,
        [Description("Фильтр по странице (точное совпадение PageId; пусто — все)")] string? page = null,
        [Description("Имя хоста (по умолчанию local)")] string? host = null)
    {
        var query = "api/v1/commands/state?entry=" + Uri.EscapeDataString(entry ?? "") +
                    (string.IsNullOrWhiteSpace(page) ? "" : "&page=" + Uri.EscapeDataString(page));
        return await Api.GetAsync(host, query).ConfigureAwait(false);
    }
}

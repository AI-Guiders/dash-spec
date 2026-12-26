#nullable enable
using AIGuiders.Platform.Execution.CommandPlane;
using DashSpec.Execution.Parsing;
using DashSpec.Modeling.Parse.Card;
using DashSpec.Surface.Blazor.Commands;
using DashSpec.Abstractions.Hosting;
using DashSpec.Surface.Blazor.Services.Presentation;
using DashSpec.Viz;
using DashSpec.Viz.Platform;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace DashSpec.Host.Endpoints;

public static class DashboardCommandEndpoints
{
    public static IEndpointRouteBuilder MapDashboardCommandEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/commands/complete", Complete);
        app.MapGet("/api/v1/commands/capabilities", Capabilities);
        app.MapPost("/api/v1/commands/execute", Execute);
        app.MapGet("/api/v1/commands/state", State);
        return app;
    }

    /// <summary>API-запрос получает свежий scoped-сеанс: загрузить entry, если он ещё не тот
    /// (по умолчанию — default entry каталога). Без этого Document бросает "not loaded".</summary>
    static async Task ProvisionAsync(
        IDashboardSession session,
        string? entry,
        CatalogSourceState catalogState,
        CancellationToken ct)
    {
        var target = string.IsNullOrWhiteSpace(entry)
            ? catalogState.Current.Document.DefaultEntryId
            : entry;
        if (!string.Equals(session.ActiveCatalogEntryId, target, StringComparison.OrdinalIgnoreCase))
        {
            await session.LoadCatalogEntryAsync(target, cancellationToken: ct).ConfigureAwait(false);
        }
    }

    static object? PayloadJson(object? payload)
    {
        if (payload is null)
        {
            return null;
        }

        try
        {
            return System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(
                System.Text.Json.JsonSerializer.Serialize(payload));
        }
        catch
        {
            return payload.ToString();
        }
    }

    static object CardJson(CardRenderResult r) => new
    {
        id = r.Id,
        title = r.Title,
        kind = r.DiagramKind,
        family = r.DataFamily,
        rows = r.RowsRead,
        error = r.Error is null
            ? null
            : new { code = r.Error.Code, message = r.Error.Message, severity = r.Error.Severity.ToString(), subject = r.Error.Subject, origin = r.Error.Origin },
        empty = r.EmptyMessage,
        payload = PayloadJson(r.Payload),
    };

    static object FiltersJson(IDashboardSession session) => new
    {
        dates = session.Filters.Dates.ToDictionary(
            kv => kv.Key,
            kv => new { from = kv.Value.From.ToString("yyyy-MM-dd"), to = kv.Value.To.ToString("yyyy-MM-dd") }),
        fields = session.Filters.Fields.ToDictionary(kv => kv.Key, kv => kv.Value.Values),
        top = session.Filters.TopLimits,
    };

    static object CardPageJson(CardDefinition card, CardRenderResult r) => new
    {
        // Отсутствие страницы — пустой список, не null: карточка секции без page-блока
        // честно показывает, что страниц у неё нет (PageId: string option, None в модели).
        pages = string.IsNullOrWhiteSpace(card.PageId?.Value)
            ? Array.Empty<string>()
            : new[] { card.PageId.Value },
        card = CardJson(r),
    };

    static IResult Complete(
        HttpContext context,
        [FromServices] DashboardFilterCommandService commands,
        [FromServices] IDashboardSession session,
        [FromServices] DashboardFilterUiState uiState)
    {
        var line = context.Request.Query["line"].ToString();
        var commandContext = BuildApiContext(session, ResolveToolbarFilters(context, session), uiState);
        var result = commands.GetCompletionResult(line, commandContext);
        return Results.Ok(new
        {
            items = result.Items.Select(i => new
            {
                insertText = i.InsertText,
                path = i.CommandPath,
                help = i.Help,
                group = i.Group,
                stepSegment = i.StepSegment,
                kind = i.Kind.ToString().ToLowerInvariant(),
                pickValue = i.PickValue,
            }),
            guidance = new
            {
                mode = result.Guidance.Mode.ToString().ToLowerInvariant(),
                breadcrumb = result.Guidance.Breadcrumb,
                placeholder = result.Guidance.Placeholder,
                hint = result.Guidance.Hint,
                canonicalPath = result.Guidance.CanonicalPath,
                argTailKind = result.Guidance.ArgTailKind,
            },
        });
    }

    static IResult Capabilities(
        HttpContext context,
        [FromServices] DashboardFilterCommandService commands,
        [FromServices] IDashboardSession session,
        [FromServices] DashboardFilterUiState uiState,
        [FromServices] CatalogSourceState catalogState)
    {
        ProvisionAsync(session, context.Request.Query["entry"], catalogState, context.RequestAborted)
            .GetAwaiter().GetResult();
        var commandContext = BuildApiContext(session, ResolveToolbarFilters(context, session), uiState);
        var catalog = commands.BuildCatalog(commandContext);
        return Results.Ok(new
        {
            commands = catalog.Routes
                .OrderBy(x => x.Path, StringComparer.OrdinalIgnoreCase)
                .Select(route => new
                {
                    commandId = route.CommandId,
                    path = route.Path,
                    help = route.Help,
                    group = route.Group,
                    argTail = route.ArgTailKind.ToString(),
                }),
        });
    }

    static async Task<IResult> State(
        HttpContext context,
        [FromServices] IDashboardSession session,
        [FromServices] CatalogSourceState catalogState)
    {
        await ProvisionAsync(session, context.Request.Query["entry"], catalogState, context.RequestAborted).ConfigureAwait(false);
        var page = context.Request.Query["page"].ToString();
        var cards = session.Document.Cards
            .Where(c => string.IsNullOrWhiteSpace(page) ||
                        string.Equals(c.PageId?.Value, page, StringComparison.OrdinalIgnoreCase));
        var list = new List<object>();
        foreach (var card in cards)
        {
            var render = await session.RenderCardAsync(card, context.RequestAborted).ConfigureAwait(false);
            list.Add(CardPageJson(card, render));
        }

        return Results.Ok(new
        {
            entry = session.ActiveCatalogEntryId,
            filters = FiltersJson(session),
            cards = list,
        });
    }

    static async Task<IResult> Execute(
        HttpContext context,
        [FromBody] DashboardCommandExecuteRequest request,
        [FromServices] DashboardFilterCommandService commands,
        [FromServices] DashboardFilterUiState uiState,
        [FromServices] IDashboardSession session,
        [FromServices] CatalogSourceState catalogState)
    {
        if (string.IsNullOrWhiteSpace(request.Line))
        {
            return Results.BadRequest(new { error = "line is required." });
        }

        await ProvisionAsync(session, request.Entry, catalogState, context.RequestAborted).ConfigureAwait(false);
        var toolbar = request.ToolbarFilters?.Count > 0
            ? request.ToolbarFilters
            : session.Document.DashboardFilters;

        uiState.LoadFromSession(session, toolbar);
        var commandContext = BuildApiContext(session, toolbar, uiState);
        var run = commands.TryExecute(request.Line, commandContext);
        if (!run.Outcome.Success)
        {
            return Results.BadRequest(new { success = false, error = run.Outcome.Error });
        }

        uiState.SyncToSession(session, toolbar);

        // Модель после команды: маршрут + состояние фильтров + payload задетой карточки.
        object? affected = null;
        if (run.PendingCardId is { } pendingCard)
        {
            var card = session.Document.Cards.FirstOrDefault(c =>
                string.Equals(c.Id, pendingCard, StringComparison.OrdinalIgnoreCase));
            if (card is not null)
            {
                var render = await session.RenderCardAsync(card, context.RequestAborted).ConfigureAwait(false);
                affected = CardJson(render);
            }
        }

        return Results.Ok(new
        {
            success = true,
            route = new
            {
                entry = session.ActiveCatalogEntryId,
                page = run.PendingPageId ?? commandContext.ActivePageId,
                card = run.PendingCardId,
                view = run.PendingViewId,
            },
            filters = FiltersJson(session),
            affected,
        });
    }

    static DashboardFilterContext BuildApiContext(
        IDashboardSession session,
        IReadOnlyList<string> toolbar,
        DashboardFilterUiState uiState) =>
        new()
        {
            ReportId = session.Document.Id,
            ActiveScope = [DashSpecCommandScope.Dashboard],
            FilterIndex = session.FilterIndex,
            ToolbarFilterNames = toolbar,
            CommandAliases = session.Document.ResolvedCommandAliases,
            UiState = uiState,
            GetFieldOptions = session.GetFieldOptions,
            CatalogEntries = [],
            ReportPages = session.Document.Pages?.Value ?? [],
            ActiveCatalogEntryId = session.ActiveCatalogEntryId,
        };

    static IReadOnlyList<string> ResolveToolbarFilters(HttpContext context, IDashboardSession session)
    {
        var raw = context.Request.Query["toolbar"].ToString();
        if (!string.IsNullOrWhiteSpace(raw))
        {
            return raw
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();
        }

        try
        {
            return session.Document.DashboardFilters;
        }
        catch (InvalidOperationException)
        {
            return [];
        }
    }

    public sealed record DashboardCommandExecuteRequest(
        string Line,
        string? Entry = null,
        IReadOnlyList<string>? ToolbarFilters = null);
}

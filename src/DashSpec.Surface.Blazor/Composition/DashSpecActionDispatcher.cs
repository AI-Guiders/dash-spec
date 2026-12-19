using System.Globalization;
using DashSpec.Abstractions.Data;
using DashSpec.Abstractions.Plugins;
using DashSpec.Core.Interaction;
using DashSpec.Execution.Runtime;
using DashSpec.Viz;
using Microsoft.JSInterop;

namespace DashSpec.Surface.Blazor.Composition;

public sealed class DashSpecActionDispatcher
{
    private readonly IReadOnlyDictionary<string, IDashSpecActionHandler> _handlers;
    private readonly IJSRuntime _js;

    public DashSpecActionDispatcher(IEnumerable<IDashSpecActionHandler> handlers, IJSRuntime js)
    {
        _handlers = handlers.ToDictionary(x => x.ActionId, StringComparer.OrdinalIgnoreCase);
        _js = js;
    }

    public async Task<DashSpecActionOutcome> ExecuteAsync(
        string actionId,
        CardRenderResult card,
        IReadOnlyDictionary<string, string> args,
        HeatmapCellContext? clickContext = null,
        CancellationToken cancellationToken = default)
    {
        if (!_handlers.TryGetValue(actionId, out var handler))
        {
            return new DashSpecActionOutcome();
        }

        var mergedArgs = new Dictionary<string, string>(args, StringComparer.OrdinalIgnoreCase);
        if (clickContext is not null)
        {
            mergedArgs.TryAdd("x", clickContext.XLabel);
            mergedArgs.TryAdd("y", clickContext.YLabel);
            if (clickContext.Value is not null)
            {
                mergedArgs.TryAdd("value", clickContext.Value.Value.ToString(CultureInfo.InvariantCulture));
            }
        }

        var context = BuildContext(card);
        var outcome = await handler.ExecuteAsync(context, mergedArgs, cancellationToken).ConfigureAwait(false);
        try
        {
            if (outcome.Kind is DashSpecActionOutcomeKind.DownloadText &&
                !string.IsNullOrWhiteSpace(outcome.TextContent))
            {
                await _js.InvokeVoidAsync(
                    "dashspecDownload.downloadText",
                    cancellationToken,
                    outcome.FileName ?? "export.csv",
                    outcome.TextContent,
                    outcome.MimeType ?? "text/csv;charset=utf-8").ConfigureAwait(false);
            }
            else if (outcome.Kind is DashSpecActionOutcomeKind.DownloadBase64 &&
                     !string.IsNullOrWhiteSpace(outcome.TextContent))
            {
                await _js.InvokeVoidAsync(
                    "dashspecDownload.downloadBase64",
                    cancellationToken,
                    outcome.FileName ?? "export.xlsx",
                    outcome.TextContent,
                    outcome.MimeType ?? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet").ConfigureAwait(false);
            }
        }
        catch (JSDisconnectedException)
        {
        }
        catch (TaskCanceledException)
        {
        }

        return outcome;
    }

    internal static DashSpecActionContext BuildContext(CardRenderResult card)
    {
        card = card.HasExpandedPayload ? card.ForView(detailView: true) : card;

        if (card.PayloadOf(TableFamily.Key)?.Table is { Fields.Count: > 0 } table)
        {
            // Present-layer formatting (data/types/dashflow-type-system, Canonical DashSpec types): display strings are built here from the
            // typed cells; TypedRows/ColumnKinds ride parallel for typed exports (xlsx).
            var defaults = card.FormatDefaults;
            var columns = table.Fields.Select(field => field.Header).ToList();
            var kinds = table.Fields.Select(field => field.Kind).ToList();
            var displayRows = new List<IReadOnlyList<string>>(table.Rows.Count);
            var typedRows = new List<IReadOnlyList<DashValue>>(table.Rows.Count);
            foreach (var row in table.Rows)
            {
                typedRows.Add(row);
                displayRows.Add(row.Select((cell, i) =>
                    LabelFormat.FormatObject(cell.ToClr(), table.Fields[i].Format, defaults)).ToList());
            }

            return new DashSpecActionContext(
                card.Id,
                card.Title,
                new DashSpecTableData(columns, displayRows, typedRows, kinds));
        }

        if (card.PayloadOf(MatrixFamily.Key)?.Matrix is { } matrix)
        {
            var rows = new List<IReadOnlyList<string>>();
            for (var yi = 0; yi < matrix.YLabels.Count; yi++)
            {
                for (var xi = 0; xi < matrix.XLabels.Count; xi++)
                {
                    var value = matrix.Cells[yi][xi];
                    rows.Add([
                        matrix.XLabels[xi],
                        matrix.YLabels[yi],
                        value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                    ]);
                }
            }

            return new DashSpecActionContext(
                card.Id,
                card.Title,
                new DashSpecTableData(["x", "y", "value"], rows));
        }

        if (card.PayloadOf(GanttFamily.Key) is { Rows.Count: > 0 } gantt)
        {
            var columns = new List<string> { "app", "start", "end" };
            var rows = new List<IReadOnlyList<string>>();
            foreach (var row in gantt.Rows)
            {
                foreach (var segment in row.Segments)
                {
                    rows.Add([
                        row.Label,
                        segment.Start.ToString("O", CultureInfo.InvariantCulture),
                        segment.End.ToString("O", CultureInfo.InvariantCulture),
                    ]);
                }
            }

            return new DashSpecActionContext(
                card.Id,
                card.Title,
                new DashSpecTableData(columns, rows));
        }

        if (card.PayloadOf(ChartFamily.Key)?.Chart is { Labels.Count: > 0 } chart)
        {
            var columns = new List<string> { "category" };
            columns.AddRange(chart.Series.Select(series => series.Name));

            var rows = new List<IReadOnlyList<string>>();
            for (var i = 0; i < chart.Labels.Count; i++)
            {
                var row = new List<string> { chart.Labels[i] };
                foreach (var series in chart.Series)
                {
                    var value = i < series.Values.Count ? series.Values[i] : null;
                    row.Add(value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);
                }

                rows.Add(row);
            }

            return new DashSpecActionContext(
                card.Id,
                card.Title,
                new DashSpecTableData(columns, rows));
        }

        return new DashSpecActionContext(card.Id, card.Title, null);
    }
}

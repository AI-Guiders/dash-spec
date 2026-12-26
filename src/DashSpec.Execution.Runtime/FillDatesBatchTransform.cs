using System.Globalization;
using DashSpec.Abstractions.Data;

namespace DashSpec.Execution.Runtime;

/// <summary>
/// data/transform/fill-dates — the explicit date gap-fill. Walks the date grid of the
/// <c>period</c> filter (step from <c>grain</c>) and adds a row for every grid date
/// (× every <c>by</c> value found in the data) that the batch lacks. Added rows carry the
/// grid date in <c>column</c>, the series value in <c>by</c>, <c>fill</c> (null | 0) in
/// numeric columns and null elsewhere. Existing rows are never changed or dropped.
/// </summary>
public static class FillDatesBatchTransform
{
    public static TypedRowBatch Apply(
        TypedRowBatch batch,
        IReadOnlyList<DataFlowTransformParameterDefinition> parameters,
        FilterState? filters,
        string? pageId = null)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(parameters);

        var column = Parameter(parameters, "column") ?? throw new InvalidOperationException(
            "fill_dates step is missing 'column' (the date column to fill).");
        var periodName = Parameter(parameters, "period") ?? throw new InvalidOperationException(
            "fill_dates step is missing 'period' (the name of the period filter).");

        if (batch.IsEmpty)
        {
            return batch;
        }

        if (!batch.Schema.FieldOrdinals.TryGetValue(column, out var dateOrdinal))
        {
            throw new InvalidOperationException($"fill_dates: column '{column}' is not in the row type '{batch.Schema.TypeName}'.");
        }

        var dateKind = batch.Schema.Fields[dateOrdinal].Kind;
        if (dateKind is not (DashPrimitiveKind.Date or DashPrimitiveKind.DateTime))
        {
            throw new InvalidOperationException($"fill_dates: column '{column}' must be date or datetime, not {dateKind}.");
        }

        var range = ReadPeriod(filters, periodName, pageId);
        var grain = ResolveGrain(Parameter(parameters, "grain"), filters);
        var fillZero = ParseFill(Parameter(parameters, "fill"));

        var by = Parameter(parameters, "by");
        int byOrdinal = -1;
        if (by is not null && !batch.Schema.FieldOrdinals.TryGetValue(by, out byOrdinal))
        {
            throw new InvalidOperationException($"fill_dates: column '{by}' is not in the row type '{batch.Schema.TypeName}'.");
        }

        var fieldCount = batch.Schema.FieldCount;
        var existing = new HashSet<(DateOnly Date, string Series)>();
        var series = new Dictionary<string, DashValue>(StringComparer.Ordinal);
        var offsetMinutes = 0;

        foreach (var row in batch.Rows)
        {
            var cell = row.Get(column);
            if (cell.IsNull)
            {
                continue;
            }

            if (cell.Kind is DashPrimitiveKind.DateTime && offsetMinutes == 0)
            {
                offsetMinutes = cell.UtcOffsetMinutes;
            }

            var seriesKey = SeriesKey(row.Get(by ?? column), by is not null);
            existing.Add((DateOf(cell), seriesKey));
            if (by is not null && seriesKey.Length > 0 && !series.ContainsKey(seriesKey))
            {
                series[seriesKey] = row.Get(by);
            }
        }

        var seriesValues = by is null
            ? new List<(string Key, DashValue Value)> { (string.Empty, default) }
            : series.Select(kv => (kv.Key, kv.Value)).ToList();

        var rowValues = new List<DashValue[]>(batch.Count);
        foreach (var row in batch.Rows)
        {
            var cells = new DashValue[fieldCount];
            for (var i = 0; i < fieldCount; i++)
            {
                cells[i] = row.Get(batch.Schema.Fields[i].Name);
            }

            rowValues.Add(cells);
        }

        var added = 0;
        foreach (var date in Grid(range, grain))
        {
            foreach (var (key, value) in seriesValues)
            {
                if (existing.Contains((date, key)))
                {
                    continue;
                }

                var cells = new DashValue[fieldCount];
                for (var i = 0; i < fieldCount; i++)
                {
                    var kind = batch.Schema.Fields[i].Kind;
                    cells[i] = i == dateOrdinal ? DateCell(date, dateKind, offsetMinutes)
                        : i == byOrdinal ? value
                        : fillZero && kind is DashPrimitiveKind.Int ? DashValue.FromInt(0)
                        : fillZero && kind is DashPrimitiveKind.Decimal ? DashValue.FromDecimal(0m)
                        : DashValue.NullOf(kind);
                }

                rowValues.Add(cells);
                added++;
            }
        }

        if (added == 0)
        {
            return batch;
        }

        var ordered = rowValues
            .OrderBy(cells => cells[dateOrdinal].IsNull ? DateOnly.MaxValue : DateOf(cells[dateOrdinal]))
            .ToList();
        return TypedRowBatch.Create(batch.Schema, ordered);
    }

    private static DateRangeValue ReadPeriod(FilterState? filters, string periodName, string? pageId)
    {
        if (filters is null)
        {
            throw new InvalidOperationException(
                $"fill_dates needs the period filter '{periodName}' but the step ran without filter state.");
        }

        return filters.GetDate(periodName, pageId) ?? throw new InvalidOperationException(
            $"fill_dates: period filter '{periodName}' has no value (give the date filter a default range).");
    }

    private static string ResolveGrain(string? raw, FilterState? filters)
    {
        var value = raw?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(value))
        {
            return "day";
        }

        if (value is "day" or "month" or "year")
        {
            return value;
        }

        var fromFilter = filters is null ? null : PeriodAnchorResolver.TryReadGrain(filters, raw)?.Trim().ToLowerInvariant();
        return fromFilter is "month" or "year" ? fromFilter : "day";
    }

    private static bool ParseFill(string? raw)
    {
        var value = raw?.Trim().ToLowerInvariant();
        return value switch
        {
            null or "" or "null" => false,
            "0" => true,
            _ => throw new InvalidOperationException($"fill_dates: 'fill' must be null or 0, not '{raw}'."),
        };
    }

    private static IEnumerable<DateOnly> Grid(DateRangeValue range, string grain)
    {
        var cursor = PeriodAnchorResolver.ResolveAnchor(range.From, grain);
        while (cursor <= range.To)
        {
            yield return cursor;
            cursor = grain switch
            {
                "month" => cursor.AddMonths(1),
                "year" => cursor.AddYears(1),
                _ => cursor.AddDays(1),
            };
        }
    }

    private static DateOnly DateOf(DashValue cell) =>
        cell.Kind is DashPrimitiveKind.Date ? cell.AsDate() : DateOnly.FromDateTime(cell.AsDateTimeUtc());

    private static DashValue DateCell(DateOnly date, DashPrimitiveKind kind, int offsetMinutes) =>
        kind is DashPrimitiveKind.Date
            ? DashValue.FromDate(date)
            : offsetMinutes != 0
                ? DashValue.FromDateTimeWithUtcOffset(date.ToDateTime(TimeOnly.MinValue), offsetMinutes)
                : DashValue.FromDateTimeUtc(DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc));

    private static string SeriesKey(DashValue cell, bool hasSeries) =>
        !hasSeries || cell.IsNull ? string.Empty : Convert.ToString(cell.ToClr(), CultureInfo.InvariantCulture) ?? string.Empty;

    private static string? Parameter(IReadOnlyList<DataFlowTransformParameterDefinition> parameters, string key) =>
        parameters.FirstOrDefault(p => p.Key.Equals(key, StringComparison.OrdinalIgnoreCase))?.Value;
}

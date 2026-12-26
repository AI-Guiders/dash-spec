using System.Globalization;
using DashSpec.Core.Interaction;
using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Parse.Card;

namespace DashSpec.Execution.Runtime;

/// <summary>Click → filter wire values for heatmap cell drill (presentation/card-click/bounded-interactions / presentation/card/cell-drill-tabular-payload).</summary>
public static class HeatmapCellFilterResolver
{
    public static CardCellDrillOverlay BuildOverlay(
        IEnumerable<SetFilterFromFieldEffect> binds,
        HeatmapCellContext context,
        IReadOnlyDictionary<string, FilterDefinition> filterIndex,
        FilterState filters,
        string? pageId,
        IEnumerable<string>? anchorDateFilterNames = null,
        DrillTarget? drillTarget = null)
    {
        var overlay = new CardCellDrillOverlay();
        if (drillTarget is not null)
        {
            overlay.SetTargetSlot(drillTarget.SlotId);
            if (drillTarget.PayloadId?.Value is { } payloadId)
            {
                overlay.SetTargetPayload(payloadId);
            }
        }

        // Ячейка heatmap несёт точный интервал: Date-фильтр drill-карточки по той же datetime-колонке
        // (bucket_start_utc) связывается с интервалом ячейки — grain таблицы следует за видом.
        if (context.XBucketUtc is { } bucketStart && context.XBucketEndUtc is { } bucketEnd)
        {
            foreach (var filter in filterIndex.Values)
            {
                if (filter.Kind != FilterKind.Date)
                {
                    continue;
                }

                var filterColumn = filter.ColumnReference?.Value ?? filter.Name;
                if (!filterColumn.Contains("bucket_start_utc", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var storageFrom = bucketStart;
                var storageTo = bucketEnd;
                if (context.FlowPath is { } flow)
                {
                    try
                    {
                        var inverse = flow.Invert();
                        storageFrom = inverse.ApplyToDateTime(storageFrom);
                        storageTo = inverse.ApplyToDateTime(storageTo);
                    }
                    catch (NotSupportedException)
                    {
                        // Граф необратим — фильтр по интервалу не накладываем.
                    }
                }

                overlay.SetDateTimeRange(filter.Name, storageFrom, storageTo);
            }
        }

        foreach (var bind in binds)
        {
            var (filterName, field) = bind.TryGetFilterBind!.Value;
            if (!filterIndex.TryGetValue(filterName, out var filter))
            {
                continue;
            }

            var raw = ReadRaw(field, context);
            if (!IsDrillableRaw(raw))
            {
                continue;
            }

            switch (filter.Kind)
            {
                case FilterKind.Date when TryOverlayBucketRange(filter, context, overlay, filterName):
                    break;
                case FilterKind.Date when TryParseHeatmapDateFilter(raw, filterName, filters, pageId, out var day):
                    overlay.SetDate(filterName, day, day);
                    break;
                case FilterKind.Field:
                    var wire = ResolveFieldWireValue(filter, raw, context, filters, pageId, anchorDateFilterNames);
                    if (!string.IsNullOrWhiteSpace(wire))
                    {
                        overlay.SetField(filterName, wire);
                        overlay.SetFieldDisplay(filterName, raw);
                    }

                    break;
            }
        }

        return overlay;
    }

    public static CardClickFilterScope? ApplyToUi(
        SetFilterFromFieldEffect effect,
        HeatmapCellContext context,
        CardDefinition? sourceCard,
        IReadOnlyDictionary<string, FilterDefinition> filterIndex,
        FilterState filters,
        Action<string, DateOnly, DateOnly> setSessionDate,
        Action<string, string> setSessionField,
        Action<string, DateOnly, DateOnly> setCardLocalDate,
        Action<string, string> setCardLocalField,
        IEnumerable<string>? anchorDateFilterNames = null)
    {
        var (filterName, field) = effect.TryGetFilterBind!.Value;
        if (!filterIndex.TryGetValue(filterName, out var filter))
        {
            return null;
        }

        var raw = ReadRaw(field, context);
        if (!IsDrillableRaw(raw))
        {
            return null;
        }

        // presentation/filter/derive-from-source-grain (scope page): the anchor reads follow the clicked
        // card's page — the card's own derive rule, not another page's.
        var pageId = sourceCard?.PageId?.Value;
        var scope = CardClickFilterScopeResolver.Resolve(sourceCard, filterName);
        switch (filter.Kind)
        {
            case FilterKind.Date when TryParseHeatmapDateFilter(raw, filterName, filters, pageId, out var day):
                if (scope is CardClickFilterScope.CardLocal)
                {
                    setCardLocalDate(filterName, day, day);
                }
                else
                {
                    setSessionDate(filterName, day, day);
                }

                return scope;
            case FilterKind.Field:
                var wire = ResolveFieldWireValue(filter, raw, context, filters, pageId, anchorDateFilterNames);
                if (string.IsNullOrWhiteSpace(wire))
                {
                    return null;
                }

                if (scope is CardClickFilterScope.CardLocal)
                {
                    setCardLocalField(filterName, wire);
                }
                else
                {
                    setSessionField(filterName, wire);
                }

                return scope;
            default:
                return null;
        }
    }

    /// <summary>Structured target slot/payload of the drill effect (presentation/card-click/sourced-clicks / presentation/card-interior/switch-slot-payloads).</summary>
    public static DrillTarget? ResolveDrillTarget(IReadOnlyList<CardClickEffect> effects)
    {
        var drill = effects.FirstOrDefault(static effect => effect.TryGetDrillBinds?.Value is not null);
        return drill?.TryGetDrillTarget?.Value;
    }

    public static IEnumerable<SetFilterFromFieldEffect> CollectDrillBinds(IReadOnlyList<CardClickEffect> effects)
    {
        var drill = effects.FirstOrDefault(static effect => effect.TryGetDrillBinds?.Value is not null);
        if (drill is null)
        {
            return effects.Where(static effect => effect.TryGetFilterBind?.Value is not null);
        }

        return drill.TryGetDrillBinds!.Value
            .Select(static bind => CardClickEffect.NewSetFilterFromField(bind.Item1, bind.Item2))
            .Concat(effects.Where(static effect => effect.TryGetFilterBind?.Value is not null))
            .GroupBy(static b => b.TryGetFilterBind!.Value.Item1, StringComparer.OrdinalIgnoreCase)
            .Select(static g => g.First());
    }
    public static IEnumerable<string> ResolveAnchorDateFilterNames(
        IReadOnlyList<string>? localFilters,
        IReadOnlyList<string>? boundFilters,
        IReadOnlyDictionary<string, FilterDefinition> filterIndex)
    {
        var names = new List<string>();
        if (localFilters is not null)
        {
            names.AddRange(localFilters);
        }

        if (boundFilters is not null)
        {
            names.AddRange(boundFilters);
        }

        return names
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(name =>
                filterIndex.TryGetValue(name, out var filter) &&
                filter.Kind is FilterKind.Date);
    }

    private static string ReadRaw(string field, HeatmapCellContext context) =>
        field switch
        {
            "x" => context.XLabel,
            "y" => context.YLabel,
            "value" => context.Value?.ToString("0") ?? string.Empty,
            _ => string.Empty,
        };

    private static bool IsDrillableRaw(string raw) =>
        !string.IsNullOrWhiteSpace(raw) &&
        !string.Equals(raw, "Other", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(raw, "Прочие", StringComparison.OrdinalIgnoreCase);

    private static bool TryParseHeatmapDateFilter(
        string raw,
        string filterName,
        FilterState filters,
        string? pageId,
        out DateOnly day)
    {
        if (DateValueCodec.TryParseWireDay(raw, out day))
        {
            return true;
        }

        var range = filters.GetDate(filterName, pageId);
        var anchorYear = range?.To.Year ?? range?.From.Year ?? DateTime.UtcNow.Year;
        return DateValueCodec.TryParseChartAxisDayLabel(raw, anchorYear, out day);
    }

    private static string? ResolveFieldWireValue(
        FilterDefinition filter,
        string raw,
        HeatmapCellContext context,
        FilterState filters,
        string? pageId,
        IEnumerable<string>? anchorDateFilterNames)
    {
        var column = filter.ColumnReference?.Value ?? filter.Name;

        if (column.Contains("bucket_start_utc", StringComparison.OrdinalIgnoreCase) &&
            context.XBucketUtc is { } bucketUtc)
        {
            var storageUtc = DateValueCodec.NormalizeStorageUtc(bucketUtc);
            return storageUtc.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
        }

        if (!TryParseHeatmapTimeLabel(raw, out var time))
        {
            return raw;
        }

        if (column.Contains("bucket_start_utc", StringComparison.OrdinalIgnoreCase))
        {
            var anchor = ResolveAnchorDay(anchorDateFilterNames, filters, pageId);
            if (anchor is null)
            {
                return raw;
            }

            var storageBucket = DateValueCodec.NormalizeStorageUtc(anchor.Value.ToDateTime(time, DateTimeKind.Unspecified));
            return storageBucket.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
        }

        if (column.Contains("bucket_hour", StringComparison.OrdinalIgnoreCase))
        {
            // Метка оси — в display-кадре графа (to_zone), колонка в базе — в storage-кадре.
            // G⁻¹ возвращает значение в кадр базы (08:00 МСК → 05:00 UTC).
            var storage = context.FlowPath is { } flow
                ? flow.Invert().ApplyToTime(time)
                : time;
            var hourFloor = new TimeOnly(storage.Hour, 0);
            return hourFloor.ToString("HH:mm", CultureInfo.InvariantCulture);
        }

        return raw;
    }

    /// <summary>
    /// Клик по ячейке с datetime-осью превращается в точный диапазон storage-времени
    /// [бакет, бакет + шаг вида): данные drill-таблицы совпадают с ячейкой на любом grain.
    /// </summary>
    private static bool TryOverlayBucketRange(
        FilterDefinition filter,
        HeatmapCellContext context,
        CardCellDrillOverlay overlay,
        string filterName)
    {
        var column = filter.ColumnReference?.Value ?? filter.Name;
        if (!column.Contains("bucket_start_utc", StringComparison.OrdinalIgnoreCase) ||
            context.XBucketUtc is not { } start ||
            context.XBucketEndUtc is not { } end)
        {
            return false;
        }

        var storageFrom = start;
        var storageTo = end;
        if (context.FlowPath is { } flow)
        {
            try
            {
                var inverse = flow.Invert();
                storageFrom = inverse.ApplyToDateTime(storageFrom);
                storageTo = inverse.ApplyToDateTime(storageTo);
            }
            catch (NotSupportedException)
            {
                return false;
            }
        }

        overlay.SetDateTimeRange(filterName, storageFrom, storageTo);
        return true;
    }

    private static DateOnly? ResolveAnchorDay(IEnumerable<string>? anchorDateFilterNames, FilterState filters, string? pageId)
    {
        if (anchorDateFilterNames is not null)
        {
            foreach (var name in anchorDateFilterNames)
            {
                var range = filters.GetDate(name, pageId);
                if (range is not null)
                {
                    return range.Value.To;
                }
            }
        }

        return null;
    }

    private static bool TryParseHeatmapTimeLabel(string raw, out TimeOnly time)
    {
        if (TimeOnly.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out time))
        {
            return true;
        }

        return TimeOnly.TryParse(raw, LabelFormat.ResolveReportCulture(), DateTimeStyles.None, out time);
    }
}

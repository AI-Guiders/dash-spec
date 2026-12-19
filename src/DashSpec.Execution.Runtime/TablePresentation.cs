

namespace DashSpec.Execution.Runtime;

public enum TableWidthMode
{
    Content,
    Fill,
}

public enum TableDensity
{
    Comfortable,
    Compact,
}

public sealed record TablePresentation(
    TableWidthMode Width = TableWidthMode.Content,
    TableDensity Density = TableDensity.Comfortable,
    int MaxHeightPx = 420,
    bool ColumnFilters = true,
    int FrozenColumns = 0,
    bool AllowGrouping = false,
    int PageSize = 15,
    bool PageSizeIsSet = false,
    int? VisibleRows = null,
    DashSpec.Modeling.Parse.Syntax.TableColumnSize DefaultColumnSize = default!,
    DashSpec.Modeling.Parse.Syntax.TableColumnAlign DefaultAlign = default!)
{
    public static TablePresentation FromProperties(IReadOnlyDictionary<string, string> properties)
    {
        var width = TableWidthMode.Content;
        if (properties.TryGetValue("size", out var rawSize) ||
            properties.TryGetValue("width", out rawSize))
        {
            width = rawSize.Trim().ToLowerInvariant() switch
            {
                "fill" or "100%" or "full" or "stretch" => TableWidthMode.Fill,
                _ => TableWidthMode.Content,
            };
        }

        var density = TableDensity.Comfortable;
        if (properties.TryGetValue("density", out var rawDensity) &&
            rawDensity.Equals("compact", StringComparison.OrdinalIgnoreCase))
        {
            density = TableDensity.Compact;
        }

        int? visibleRows = null;
        if (properties.TryGetValue("visible_rows", out var rawVisibleRows) &&
            int.TryParse(rawVisibleRows.Trim(), out var parsedVisibleRows) &&
            parsedVisibleRows > 0)
        {
            visibleRows = parsedVisibleRows;
        }

        var maxHeight = visibleRows is { } vr
            ? (density is TableDensity.Compact ? 96 + (vr * 30) : 110 + (vr * 36))
            : 420;
        if (properties.TryGetValue("height", out var rawHeight) &&
            int.TryParse(rawHeight, out var parsedHeight) &&
            parsedHeight > 0)
        {
            maxHeight = parsedHeight;
        }
        else if (properties.TryGetValue("max_height", out var rawMaxHeight) &&
                 int.TryParse(rawMaxHeight, out var parsedMax) &&
                 parsedMax > 0)
        {
            maxHeight = parsedMax;
        }

        var columnFilters = true;
        if (properties.TryGetValue("column_filters", out var rawFilters))
        {
            columnFilters = rawFilters is "true" or "yes" or "1";
        }

        // Frozen columns (presentation/radzen/table-grid-extras, radzen-table.frozen-columns-is-spec-key): author intent — keep the first N columns pinned
        // during horizontal scroll. Radzen honors it; the self-made table ignores it.
        var frozenColumns = 0;
        if (properties.TryGetValue("frozen_columns", out var rawFrozen) &&
            int.TryParse(rawFrozen.Trim(), out var parsedFrozen))
        {
            frozenColumns = Math.Clamp(parsedFrozen, 0, 8);
        }

        // Interactive grouping (the blocked table-grouping feature, unblocked by data/transform/group-by-branch's
        // carrier): author intent knob — the Radzen grid turns it into AllowGrouping
        // (drag-a-column-to-group, in-memory over the loaded page); the self-made table ignores it.
        var allowGrouping = false;
        if (properties.TryGetValue("grouping", out var rawGrouping))
        {
            allowGrouping = rawGrouping is "true" or "yes" or "1" or "on";
        }

        var pageSize = 15;
        var pageSizeIsSet = false;
        if (properties.TryGetValue("page_size", out var rawPageSize) &&
            int.TryParse(rawPageSize.Trim(), out var parsedPageSize) &&
            parsedPageSize > 0)
        {
            pageSize = parsedPageSize;
            pageSizeIsSet = true;
        }

        var defaultColumnSize = DashSpec.Modeling.Parse.Syntax.TableColumnSize.Content;
        if (properties.TryGetValue("column_size", out var rawColSize) &&
            DashSpec.Modeling.Parse.Syntax.TableColumnSizeModule.tryParse(rawColSize) is { } parsedColSize)
        {
            defaultColumnSize = parsedColSize.Value;
        }
        else if (width is TableWidthMode.Fill)
        {
            defaultColumnSize = DashSpec.Modeling.Parse.Syntax.TableColumnSize.Fill;
        }

        var defaultAlign = DashSpec.Modeling.Parse.Syntax.TableColumnAlign.Left;
        if (properties.TryGetValue("align", out var rawAlign) &&
            DashSpec.Modeling.Parse.Syntax.TableColumnAlignModule.tryParse(rawAlign) is { } parsedAlign)
        {
            defaultAlign = parsedAlign.Value;
        }

        return new TablePresentation(
            width,
            density,
            maxHeight,
            columnFilters,
            frozenColumns,
            allowGrouping,
            pageSize,
            pageSizeIsSet,
            visibleRows,
            defaultColumnSize,
            defaultAlign);
    }

    public static TablePresentation Resolve(CardDefinition card, SpecLibrary? library) =>
        FromProperties(ChartChromeProperties.Merge(card, library));
}

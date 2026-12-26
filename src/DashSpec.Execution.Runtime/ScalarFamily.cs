using DashSpec.Abstractions.Data;

namespace DashSpec.Execution.Runtime;

/// <summary>Payload of the scalar family: the formatted number, the optional prior-period delta,
/// the authored no-data mark (a missing value is «данных нет», not a zero — the viewer prints
/// this mark in the value position instead of a number), and the authored tile height
/// (report layer; the viewer's density choice overrides it).</summary>
public sealed record ScalarPayload(string? Number, string? Scale, string? Delta, string? DeltaTone, string? NoDataText = null, string? TileHeight = null);

/// <summary>The scalar family (KPI number), declared through the same registry as any family.</summary>
public static class ScalarFamily
{
    public static FamilyKey<ScalarPayload> Key { get; } = new(DataFamilyIds.Scalar);

    internal static void Register() => DataFamilyBuilders.Declare(DataFamilyIds.Scalar, BuildAsync);

    private static async Task<ScalarPayload> BuildAsync(FamilyBuildContext context)
    {
        var diagram = context.Card.Diagram;
        string? delta = null;
        string? tone = null;
        if (context.QueryWithFilters is { } queryPrior &&
            KpiPriorPeriod.WantsPriorDelta(diagram) &&
            KpiPriorPeriod.TryBuildPriorFilters(
                context.CardFilterNames,
                context.Filters,
                context.FilterIndex,
                context.Card.PageId?.Value,
                out var priorFilters) &&
            KpiPriorPeriod.TryReadScalar(context.Rows, diagram, out var current))
        {
            var priorRows = await queryPrior(priorFilters).ConfigureAwait(false);
            if (KpiPriorPeriod.TryReadScalar(priorRows, diagram, out var prior))
            {
                (delta, tone) = KpiPriorPeriod.FormatDelta(current, prior);
            }
        }

        var presentation = ChartChromeProperties.Merge(context.Card, context.Library);
        return new ScalarPayload(
            FormatNumber(context.Rows, diagram, presentation),
            presentation.TryGetValue("scale_value", out var scale) ? scale : null,
            delta,
            tone,
            diagram.Properties.TryGetValue("no_data_text", out var noDataText) ? noDataText : null,
            presentation.TryGetValue("height", out var tileHeight) ? tileHeight : null);
    }

    internal static string? FormatNumber(
        TypedRowBatch rows,
        DiagramDefinition diagram,
        IReadOnlyDictionary<string, string> presentation)
    {
        if (rows.IsEmpty)
        {
            return null;
        }

        var value = rows[0].GetClr(DiagramBindings.Column(diagram, "value"));
        if (value is null or DBNull)
        {
            // Данных нет (агрегат по пустому периоду вернул NULL) — это не ноль: ноль —
            // измеренное значение и доходит сюда числом. Пустое место рисует прочерк зрителя.
            return null;
        }

        return value switch
        {
            DateOnly => LabelFormat.FormatObject(value, LabelFormat.ResolveDateFormat(null)),
            DashSpec.Abstractions.Data.DashDisplayDateTime display => LabelFormat.FormatObject(
                display,
                display.Civil.TimeOfDay == TimeSpan.Zero
                    ? LabelFormat.ResolveDateFormat(null)
                    : LabelFormat.ResolveDateTimeFormat(null)),
            DateTime dt => LabelFormat.FormatObject(
                value,
                dt.TimeOfDay == TimeSpan.Zero
                    ? LabelFormat.ResolveDateFormat(null)
                    : LabelFormat.ResolveDateTimeFormat(null)),
            _ => FormatScalarMeasure(value, presentation),
        };
    }

    private static string FormatScalarMeasure(object value, IReadOnlyDictionary<string, string> presentation)
    {
        var culture = LabelFormat.ResolveReportCulture();
        var preferInteger =
            presentation.TryGetValue("scale_value", out var scale) &&
            scale.Equals("integer", StringComparison.OrdinalIgnoreCase);
        var preferPercent =
            presentation.TryGetValue("scale_value", out var percentScale) &&
            percentScale.Equals("percent", StringComparison.OrdinalIgnoreCase);
        var preferDecimal =
            presentation.TryGetValue("scale_value", out var decimalScale) &&
            decimalScale.Equals("decimal", StringComparison.OrdinalIgnoreCase);

        if (preferPercent)
        {
            return value switch
            {
                IFormattable formattable => formattable.ToString("N1", culture) + " %",
                _ => Convert.ToString(value, culture) + " %",
            };
        }

        if (preferDecimal)
        {
            // Один знак после запятой: «6,5» часов на компьютер — измеренные доли, не отсутствие данных.
            return value switch
            {
                IFormattable formattable => formattable.ToString("N1", culture),
                _ => Convert.ToString(value, culture) ?? "0",
            };
        }

        if (preferInteger)
        {
            return value switch
            {
                IFormattable formattable => formattable.ToString("N0", culture) ?? "—",
                _ => Convert.ToString(value, culture) ?? "—",
            };
        }

        return value switch
        {
            byte or sbyte or short or ushort or int or uint or long or ulong =>
                ((IFormattable)value).ToString("N0", culture) ?? "—",
            decimal d when d == decimal.Truncate(d) => d.ToString("N0", culture),
            double d when Math.Abs(d % 1) < 1e-9 => d.ToString("N0", culture),
            float f when Math.Abs(f % 1) < 1e-6f => f.ToString("N0", culture),
            IFormattable formattable => formattable.ToString(null, culture) ?? "—",
            _ => Convert.ToString(value, culture) ?? "—",
        };
    }
}

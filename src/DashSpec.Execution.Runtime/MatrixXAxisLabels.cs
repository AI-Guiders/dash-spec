namespace DashSpec.Execution.Runtime;

/// <summary>
/// Which columns of a heatmap carry a date caption. A caption takes <c>labelPx</c> of width, so a caption fits over
/// every <c>ceil(labelPx / cellPx)</c>-th column — as many as can be read, however long the period is. The first day
/// of a month is always captioned, and the captions that would touch it give way.
/// </summary>
public static class MatrixXAxisLabels
{
    /// <summary>The width a caption takes: the longest formatted label at the axis font size, plus padding; never less than a <c>dd.MM</c> caption.</summary>
    public static int LabelWidthPx(IEnumerable<string> labels) =>
        Math.Max(40, labels.Select(l => l.Length).DefaultIfEmpty(0).Max() * 6 + 10);

    public static IReadOnlyCollection<int> Visible(int columns, IReadOnlyList<DateTime>? days, int cellPx, int labelPx)
    {
        if (columns <= 0)
        {
            return [];
        }

        var step = Math.Max(1, (int)Math.Ceiling(labelPx / (double)Math.Max(1, cellPx)));
        var shown = new SortedSet<int>(Enumerable.Range(0, columns).Where(i => i % step == 0));
        if (days is null)
        {
            return shown;
        }

        var monthStarts = Enumerable.Range(0, Math.Min(columns, days.Count)).Where(i => days[i].Day == 1).ToArray();
        shown.RemoveWhere(i => !monthStarts.Contains(i) && monthStarts.Any(m => Math.Abs(m - i) < step));
        shown.UnionWith(monthStarts);
        return shown;
    }
}

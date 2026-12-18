using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>Which columns of a heatmap get a date caption: as many as fit, and always the first day of a month.</summary>
public sealed class MatrixXAxisLabelsTests
{
    private static List<DateTime> Days(DateTime from, int count) =>
        [.. Enumerable.Range(0, count).Select(i => from.AddDays(i))];

    [Fact]
    public void Every_column_is_captioned_when_the_captions_fit()
    {
        var visible = MatrixXAxisLabels.Visible(30, null, cellPx: 32, labelPx: 30);

        Assert.Equal(Enumerable.Range(0, 30), visible.Order());
    }

    [Fact]
    public void A_long_period_is_captioned_by_the_width_of_a_caption_not_by_the_number_of_columns()
    {
        // 109 days, 32 px cells, 40 px captions: every second column, not every eighth.
        var visible = MatrixXAxisLabels.Visible(109, null, cellPx: 32, labelPx: 40);

        Assert.Equal(55, visible.Count);
        Assert.Contains(0, visible);
        Assert.Contains(2, visible);
        Assert.DoesNotContain(1, visible);
    }

    [Fact]
    public void No_two_captions_are_closer_than_one_caption_width()
    {
        var days = Days(new DateTime(2026, 9, 1), 109);

        var shown = MatrixXAxisLabels.Visible(days.Count, days, cellPx: 32, labelPx: 40).Order().ToArray();

        for (var i = 1; i < shown.Length; i++)
        {
            Assert.True((shown[i] - shown[i - 1]) * 32 >= 40, $"columns {shown[i - 1]} and {shown[i]} overlap");
        }
    }

    [Fact]
    public void The_first_day_of_every_month_is_captioned()
    {
        var days = Days(new DateTime(2026, 9, 1), 109);

        var shown = MatrixXAxisLabels.Visible(days.Count, days, cellPx: 32, labelPx: 40);

        foreach (var (day, index) in days.Select((d, i) => (d, i)).Where(p => p.d.Day == 1))
        {
            Assert.Contains(index, shown);
        }
    }

    [Fact]
    public void A_month_start_replaces_the_caption_next_to_it()
    {
        // From Sept 2, Oct 1 is column 29 (odd): the captions of columns 28 and 30 would touch it, so the month start wins.
        var days = Days(new DateTime(2026, 9, 2), 60);

        var shown = MatrixXAxisLabels.Visible(days.Count, days, cellPx: 32, labelPx: 40);

        Assert.Contains(29, shown);
        Assert.DoesNotContain(28, shown);
        Assert.DoesNotContain(30, shown);
    }

    [Fact]
    public void Without_dates_the_columns_are_still_captioned_by_width()
    {
        var visible = MatrixXAxisLabels.Visible(100, null, cellPx: 20, labelPx: 50);

        Assert.Equal(34, visible.Count);
    }
}

using DashSpec.Abstractions.Data;
using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>data/transform/fill-dates: explicit date gap-fill over a filter period.</summary>
public sealed class FillDatesBatchTransformTests
{
    private static readonly RowTypeSchema Schema = new(
        "CalendarDayHeatmapRow",
        [
            new RowFieldSchema("usage_date", DashPrimitiveKind.Date),
            new RowFieldSchema("app_name", DashPrimitiveKind.String),
            new RowFieldSchema("peak", DashPrimitiveKind.Decimal),
            new RowFieldSchema("apps", DashPrimitiveKind.Int),
        ]);

    private static DateOnly D(int day) => new(2026, 12, day);

    private static TypedRowBatch Batch(params (DateOnly date, string app, decimal peak)[] rows) =>
        TypedRowBatch.Create(
            Schema,
            rows.Select(r => new DashValue[]
            {
                DashValue.FromDate(r.date),
                DashValue.FromString(r.app),
                DashValue.FromDecimal(r.peak),
                DashValue.FromInt(1),
            }).ToList());

    private static FilterState Period(DateOnly from, DateOnly to, string name = "usage_date")
    {
        var state = new FilterState();
        state.SetDate(name, from, to);
        return state;
    }

    private static DataFlowTransformParameterDefinition P(string key, string value) => new(key, value);

    private static IReadOnlyList<DataFlowTransformParameterDefinition> Params(params DataFlowTransformParameterDefinition[] extra) =>
        [P("column", "usage_date"), P("period", "usage_date"), .. extra];

    private static List<(DateOnly date, string? app)> Keys(TypedRowBatch batch) =>
        batch.Rows
            .Select(r => (r.Get("usage_date").AsDate(), r.Get("app_name").ToClr()?.ToString()))
            .OrderBy(k => k.Item1)
            .ThenBy(k => k.Item2, StringComparer.Ordinal)
            .ToList();

    [Fact]
    public void Missing_days_inside_the_period_are_added()
    {
        var batch = Batch((D(10), "AutoCAD", 5m), (D(12), "AutoCAD", 7m), (D(14), "AutoCAD", 9m));

        var filled = FillDatesBatchTransform.Apply(batch, Params(), Period(D(10), D(14)));

        Assert.Equal(
            [D(10), D(11), D(12), D(13), D(14)],
            filled.Rows.Select(r => r.Get("usage_date").AsDate()).Distinct().OrderBy(d => d).ToList());
    }

    [Fact]
    public void Series_from_the_data_get_a_row_for_every_date_of_the_period()
    {
        var batch = Batch((D(10), "AutoCAD", 5m), (D(11), "nanoCAD", 2m), (D(13), "nanoCAD", 3m));

        var filled = FillDatesBatchTransform.Apply(batch, Params(P("by", "app_name")), Period(D(10), D(13)));

        var keys = Keys(filled);
        Assert.Equal(8, keys.Count);
        foreach (var app in new[] { "AutoCAD", "nanoCAD" })
        {
            Assert.Equal(4, keys.Count(k => k.app == app));
        }
    }

    [Fact]
    public void Series_absent_from_the_data_do_not_appear()
    {
        var batch = Batch((D(10), "AutoCAD", 5m));

        var filled = FillDatesBatchTransform.Apply(batch, Params(P("by", "app_name")), Period(D(10), D(12)));

        Assert.All(filled.Rows, r => Assert.Equal("AutoCAD", r.Get("app_name").ToClr()?.ToString()));
    }

    [Fact]
    public void Existing_rows_pass_through_unchanged()
    {
        var batch = Batch((D(10), "AutoCAD", 5m), (D(12), "AutoCAD", 7m));

        var filled = FillDatesBatchTransform.Apply(batch, Params(P("by", "app_name")), Period(D(10), D(12)));

        var d12 = filled.Rows.Single(r => r.Get("usage_date").AsDate() == D(12));
        Assert.Equal(7m, d12.Get("peak").AsDecimal());
        var d10 = filled.Rows.Single(r => r.Get("usage_date").AsDate() == D(10));
        Assert.Equal(5m, d10.Get("peak").AsDecimal());
        Assert.Equal(3, filled.Count);
    }

    [Fact]
    public void Default_fill_is_null_so_the_cell_stays_empty()
    {
        var batch = Batch((D(10), "AutoCAD", 5m), (D(12), "AutoCAD", 7m));

        var filled = FillDatesBatchTransform.Apply(batch, Params(P("by", "app_name")), Period(D(10), D(12)));

        var added = filled.Rows.Single(r => r.Get("usage_date").AsDate() == D(11));
        Assert.True(added.Get("peak").IsNull);
        Assert.True(added.Get("apps").IsNull);
        Assert.Equal("AutoCAD", added.Get("app_name").AsString());
    }

    [Fact]
    public void Fill_zero_puts_zero_into_numeric_columns()
    {
        var batch = Batch((D(10), "AutoCAD", 5m), (D(12), "AutoCAD", 7m));

        var filled = FillDatesBatchTransform.Apply(
            batch, Params(P("by", "app_name"), P("fill", "0")), Period(D(10), D(12)));

        var added = filled.Rows.Single(r => r.Get("usage_date").AsDate() == D(11));
        Assert.Equal(0m, added.Get("peak").AsDecimal());
        Assert.Equal(0, added.Get("apps").AsInt32());
    }

    [Fact]
    public void Month_grain_steps_by_month_from_the_period_anchor()
    {
        var batch = Batch((new DateOnly(2026, 1, 1), "AutoCAD", 5m), (new DateOnly(2026, 4, 1), "AutoCAD", 7m));

        var filled = FillDatesBatchTransform.Apply(
            batch,
            Params(P("by", "app_name"), P("grain", "month")),
            Period(new DateOnly(2026, 1, 15), new DateOnly(2026, 4, 20)));

        Assert.Equal(
            [new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1), new DateOnly(2026, 3, 1), new DateOnly(2026, 4, 1)],
            filled.Rows.Select(r => r.Get("usage_date").AsDate()).OrderBy(d => d).ToList());
    }

    [Fact]
    public void Grain_can_be_read_from_a_field_filter()
    {
        var batch = Batch((new DateOnly(2026, 1, 1), "AutoCAD", 5m));
        var state = Period(new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 31));
        state.SetField("period_grain", ["month"]);

        var filled = FillDatesBatchTransform.Apply(
            batch, Params(P("by", "app_name"), P("grain", "period_grain")), state);

        Assert.Equal(3, filled.Count);
    }

    [Fact]
    public void Rows_outside_the_period_are_kept_and_not_extended()
    {
        var batch = Batch((D(5), "AutoCAD", 1m), (D(11), "AutoCAD", 2m));

        var filled = FillDatesBatchTransform.Apply(batch, Params(P("by", "app_name")), Period(D(10), D(12)));

        Assert.Equal(
            [D(5), D(10), D(11), D(12)],
            filled.Rows.Select(r => r.Get("usage_date").AsDate()).OrderBy(d => d).ToList());
    }

    [Fact]
    public void Empty_batch_stays_empty()
    {
        var filled = FillDatesBatchTransform.Apply(
            TypedRowBatch.Create(Schema, []), Params(P("by", "app_name")), Period(D(10), D(12)));

        Assert.True(filled.IsEmpty);
    }

    [Fact]
    public void Missing_period_filter_value_is_a_loud_error()
    {
        var batch = Batch((D(10), "AutoCAD", 5m));

        var ex = Assert.Throws<InvalidOperationException>(
            () => FillDatesBatchTransform.Apply(batch, Params(), new FilterState()));

        Assert.Contains("usage_date", ex.Message);
    }

    [Fact]
    public void Missing_filter_context_is_a_loud_error()
    {
        var batch = Batch((D(10), "AutoCAD", 5m));

        Assert.Throws<InvalidOperationException>(() => FillDatesBatchTransform.Apply(batch, Params(), null));
    }

    private static DataFlowTransformerDefinition Transformer(params DataFlowTransformStepDefinition[] steps) =>
        new(
            "card.heatmap.tz",
            [],
            [System.Tuple.Create("rows", "CalendarDayHeatmapRow")],
            [],
            Microsoft.FSharp.Core.FSharpOption<string>.Some("rows"),
            Microsoft.FSharp.Core.FSharpOption<string>.Some("rows"),
            steps);

    [Fact]
    public void Executor_runs_the_step_with_the_filter_context()
    {
        var transformer = Transformer(
            new DataFlowTransformStepDefinition("fill_dates", Params(P("by", "app_name")).ToArray()));

        var filled = DataFlowBatchExecutor.Apply(
            Batch((D(10), "AutoCAD", 5m), (D(12), "AutoCAD", 7m)),
            [transformer],
            Period(D(10), D(12)));

        Assert.Equal(3, filled.Count);
    }

    [Fact]
    public void Flow_without_the_step_adds_no_rows()
    {
        var transformer = Transformer(
            new DataFlowTransformStepDefinition("to_zone", [P("offset_minutes", "180")]));

        var result = DataFlowBatchExecutor.Apply(
            Batch((D(10), "AutoCAD", 5m), (D(12), "AutoCAD", 7m)),
            [transformer],
            Period(D(10), D(14)));

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void Inverting_a_path_with_the_step_is_the_identity_for_the_step()
    {
        var path = new DataFlowExecutionPath(
            null!,
            [Transformer(
                new DataFlowTransformStepDefinition("to_zone", [P("offset_minutes", "180")]),
                new DataFlowTransformStepDefinition("fill_dates", Params(P("by", "app_name")).ToArray()))]);

        var inverse = path.Invert();

        var inverted = inverse.ApplyToDateTime(new DateTime(2026, 12, 13, 12, 0, 0));
        Assert.Equal(new DateTime(2026, 12, 13, 9, 0, 0), inverted);
        Assert.Contains(inverse.Transformers[0].Steps, s => s.PluginId == "fill_dates");
    }
}

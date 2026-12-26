using System.Data;
using DashSpec.Abstractions.Data;
using DashSpec.Abstractions.Data.Acquisition;
using DashSpec.Execution.Runtime;
using DashSpec.Viz;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>language/diagram/data-families-by-plugins: a family builds a typed payload; the card pipeline looks it up by id.</summary>
public sealed class DataFamilyBuilderTests
{
    static DataFamilyBuilderTests() => DashSpecTestCulture.Ensure();

    private sealed record GizmoPayload(string Rows);

    private sealed record OtherPayload(int Count);

    private static CardDefinition NumberCard(string kind = "number") =>
        CardTestData.Create(
            "kpi",
            "KPI",
            new DiagramDefinition(kind, new Dictionary<string, string> { ["value"] = "v" }, null),
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "dbo.t"),
            [],
            []);

    private static TypedRowBatch Rows(params decimal[] values) =>
        TypedRowBatch.Create(
            new RowTypeSchema("r", [new RowFieldSchema("v", DashPrimitiveKind.Decimal)]),
            [.. values.Select(v => new[] { DashValue.FromDecimal(v) })]);

    private static FamilyBuildContext Context(CardDefinition card, TypedRowBatch rows) =>
        new()
        {
            Card = card,
            Library = null,
            Rows = rows,
            CardFilterNames = [],
            Filters = new FilterState(),
            FilterIndex = new Dictionary<string, FilterDefinition>(StringComparer.OrdinalIgnoreCase),
        };

    [Fact]
    public async Task A_declared_family_builds_a_payload_that_reads_back_as_its_type()
    {
        var key = DataFamilyBuilders.Declare("gizmo_family", ctx => Task.FromResult(new GizmoPayload($"rows={ctx.Rows.Count}")));

        Assert.True(DataFamilyBuilders.TryGet("gizmo_family", out var builder));
        var payload = await builder.BuildAsync(Context(NumberCard(), Rows(1, 2, 3)));
        var result = new CardRenderResult("kpi", "KPI", "gizmo", "gizmo_family", "plugin", Payload: payload);

        Assert.Equal("rows=3", result.PayloadOf(key)!.Rows);
    }

    [Fact]
    public void A_payload_of_another_family_does_not_read_back()
    {
        var key = DataFamilyBuilders.Declare("gizmo_family_b", _ => Task.FromResult(new GizmoPayload("x")));
        var result = new CardRenderResult("kpi", "KPI", "number", DataFamilyIds.Scalar, "plugin", Payload: new GizmoPayload("x"));

        Assert.Null(result.PayloadOf(key));
    }

    [Fact]
    public void Declaring_an_id_again_with_another_payload_type_is_an_error()
    {
        DataFamilyBuilders.Declare("gizmo_family_c", _ => Task.FromResult(new GizmoPayload("x")));

        Assert.Throws<InvalidOperationException>(() =>
            DataFamilyBuilders.Declare("gizmo_family_c", _ => Task.FromResult(new OtherPayload(1))));
    }

    [Fact]
    public void An_undeclared_family_has_no_builder()
    {
        Assert.False(DataFamilyBuilders.TryGet("no_such_family", out _));
    }

    [Fact]
    public async Task Scalar_is_declared_through_the_same_registry_and_formats_the_value()
    {
        Assert.True(DataFamilyBuilders.TryGet(DataFamilyIds.Scalar, out var builder));

        var payload = Assert.IsType<ScalarPayload>(await builder.BuildAsync(Context(NumberCard(), Rows(1234m))));

        Assert.Equal(1234m.ToString("N0", LabelFormat.ResolveReportCulture()), payload.Number);
        Assert.Null(payload.Delta);
    }

    [Fact]
    public async Task Scalar_with_no_rows_has_no_number()
    {
        Assert.True(DataFamilyBuilders.TryGet(DataFamilyIds.Scalar, out var builder));

        var payload = Assert.IsType<ScalarPayload>(await builder.BuildAsync(Context(NumberCard(), Rows())));

        Assert.Null(payload.Number);
    }

    [Fact]
    public async Task A_null_aggregate_is_no_data_while_a_real_zero_stays_zero()
    {
        // Минимум по пустому периоду приходит одной строкой с NULL — это «данных нет», а не ноль.
        Assert.True(DataFamilyBuilders.TryGet(DataFamilyIds.Scalar, out var builder));

        var schema = new RowTypeSchema("r", [new RowFieldSchema("v", DashPrimitiveKind.Decimal)]);
        var nullTable = new DataTable();
        nullTable.Columns.Add("v", typeof(decimal));
        nullTable.Rows.Add(DBNull.Value);
        using var nullReader = nullTable.CreateDataReader();
        var nullRows = SqlRowMaterializer.ReadAll(nullReader, 10, schema);
        var nullPayload = Assert.IsType<ScalarPayload>(await builder.BuildAsync(Context(NumberCard(), nullRows)));

        Assert.Null(nullPayload.Number);

        var zeroPayload = Assert.IsType<ScalarPayload>(await builder.BuildAsync(Context(NumberCard(), Rows(0m))));

        Assert.Equal("0", zeroPayload.Number);
    }

    [Fact]
    public async Task A_decimal_scale_formats_one_fraction_digit()
    {
        Assert.True(DataFamilyBuilders.TryGet(DataFamilyIds.Scalar, out var builder));
        var diagram = new DiagramDefinition("number", new Dictionary<string, string> { ["value"] = "v" }, null);
        var card = CardTestData.Create(
            "kpi", "KPI", diagram,
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "dbo.t"),
            [], [],
            Presentation: new PresentationBlock(null, new Dictionary<string, string> { ["scale_value"] = "decimal" }));

        var payload = Assert.IsType<ScalarPayload>(await builder.BuildAsync(Context(card, Rows(6.8m))));

        Assert.Equal(6.8m.ToString("N1", LabelFormat.ResolveReportCulture()), payload.Number);
    }

    [Fact]
    public async Task An_authored_height_rides_the_payload_for_the_viewer_layer_to_override()
    {
        Assert.True(DataFamilyBuilders.TryGet(DataFamilyIds.Scalar, out var builder));
        var diagram = new DiagramDefinition("number", new Dictionary<string, string> { ["value"] = "v" }, null);
        var card = CardTestData.Create(
            "kpi", "KPI", diagram,
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "dbo.t"),
            [], [],
            Presentation: new PresentationBlock(null, new Dictionary<string, string> { ["height"] = "120" }));

        var payload = Assert.IsType<ScalarPayload>(await builder.BuildAsync(Context(card, Rows(5m))));

        Assert.Equal("120", payload.TileHeight);
    }

    [Fact]
    public void Scalar_payload_reads_back_through_its_key()
    {
        var result = new CardRenderResult(
            "kpi", "KPI", "number", DataFamilyIds.Scalar, "plugin",
            Payload: new ScalarPayload("5", "integer", null, null));

        Assert.Equal("5", result.PayloadOf(ScalarFamily.Key)!.Number);
    }

    private static CardDefinition TableCard() =>
        CardTestData.Create(
            "tbl",
            "Table",
            new DiagramDefinition("table", new Dictionary<string, string> { ["columns"] = "v" }, null),
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "dbo.t"),
            [],
            []);

    [Fact]
    public async Task Table_is_declared_through_the_registry_and_carries_rows_and_presentation()
    {
        Assert.True(DataFamilyBuilders.TryGet(DataFamilyIds.Table, out var builder));

        var payload = Assert.IsType<TableCardPayload>(await builder.BuildAsync(Context(TableCard(), Rows(1m, 2m))));

        Assert.Equal(2, payload.Table.Rows.Count);
        Assert.Equal("v", Assert.Single(payload.Table.Fields).Name);
        Assert.NotNull(payload.Presentation);
    }

    [Fact]
    public void Table_payload_reads_back_through_its_key_and_not_through_scalars()
    {
        var payload = new TableCardPayload(
            new TablePayload([], []),
            TablePresentation.FromProperties(new Dictionary<string, string>()));
        var result = new CardRenderResult("t", "T", "table", DataFamilyIds.Table, "plugin", Payload: payload);

        Assert.Same(payload, result.PayloadOf(TableFamily.Key));
        Assert.Null(result.PayloadOf(ScalarFamily.Key));
    }

    private static CardDefinition BarCard() =>
        CardTestData.Create(
            "bar",
            "Bar",
            new DiagramDefinition("bar", new Dictionary<string, string> { ["x"] = "k", ["y"] = "v" }, null),
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "dbo.t"),
            [],
            []);

    private static TypedRowBatch KeyedRows(params (string Key, decimal Value)[] items) =>
        TypedRowBatch.Create(
            new RowTypeSchema("r", [new RowFieldSchema("k", DashPrimitiveKind.String), new RowFieldSchema("v", DashPrimitiveKind.Decimal)]),
            [.. items.Select(i => new[] { DashValue.FromString(i.Key), DashValue.FromDecimal(i.Value) })]);

    [Fact]
    public async Task Chart_is_declared_through_the_registry_and_carries_chart_and_presentation()
    {
        Assert.True(DataFamilyBuilders.TryGet(DataFamilyIds.Chart, out var builder));

        var payload = Assert.IsType<ChartCardPayload>(
            await builder.BuildAsync(Context(BarCard(), KeyedRows(("a", 1m), ("b", 2m)))));

        Assert.Equal(2, payload.Chart.Labels.Count);
        Assert.Null(payload.Detail);
        Assert.NotNull(payload.Presentation);
    }

    [Fact]
    public void Chart_payload_shows_the_detail_chart_in_the_detail_view_only()
    {
        var board = new ChartPayload(["a"], []);
        var full = new ChartPayload(["a", "b"], []);
        var payload = new ChartCardPayload(board, full, ChartPresentation.FromProperties(new Dictionary<string, string>()));

        Assert.Same(board, payload.ForView(detailView: false).Chart);
        Assert.Same(full, payload.ForView(detailView: true).Chart);
        Assert.Same(board, (payload with { Detail = null }).ForView(detailView: true).Chart);
    }

    [Fact]
    public void Chart_payload_reads_back_through_its_key_and_not_through_tables()
    {
        var payload = new ChartCardPayload(new ChartPayload([], []), null, ChartPresentation.FromProperties(new Dictionary<string, string>()));
        var result = new CardRenderResult("c", "C", "bar", DataFamilyIds.Chart, "plugin", Payload: payload);

        Assert.Same(payload, result.PayloadOf(ChartFamily.Key));
        Assert.Null(result.PayloadOf(TableFamily.Key));
    }

    private static CardDefinition HeatmapCard() =>
        CardTestData.Create(
            "hm",
            "Heatmap",
            new DiagramDefinition("heatmap", new Dictionary<string, string> { ["x"] = "k", ["y"] = "k", ["value"] = "v" }, null),
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "dbo.t"),
            [],
            []);

    [Fact]
    public async Task Matrix_is_declared_through_the_registry_and_carries_matrix_and_presentation()
    {
        Assert.True(DataFamilyBuilders.TryGet(DataFamilyIds.Matrix, out var builder));

        var payload = Assert.IsType<MatrixCardPayload>(
            await builder.BuildAsync(Context(HeatmapCard(), KeyedRows(("a", 1m), ("b", 2m)))));

        Assert.NotEmpty(payload.Matrix.XLabels);
        Assert.Null(payload.Detail);
        Assert.NotNull(payload.Presentation);
    }

    [Fact]
    public void Matrix_payload_shows_the_detail_matrix_in_the_detail_view_only()
    {
        var board = new MatrixPayload(["a"], ["r"], [], 0, 1);
        var full = new MatrixPayload(["a", "b"], ["r"], [], 0, 1);
        var payload = new MatrixCardPayload(board, full, new MatrixPresentation());

        Assert.Same(board, payload.ForView(detailView: false).Matrix);
        Assert.Same(full, payload.ForView(detailView: true).Matrix);
        Assert.Same(board, (payload with { Detail = null }).ForView(detailView: true).Matrix);
    }

    [Fact]
    public void Matrix_payload_reads_back_through_its_key_and_not_through_charts()
    {
        var payload = new MatrixCardPayload(new MatrixPayload([], [], [], 0, 0), null, new MatrixPresentation());
        var result = new CardRenderResult("m", "M", "heatmap", DataFamilyIds.Matrix, "plugin", Payload: payload);

        Assert.Same(payload, result.PayloadOf(MatrixFamily.Key));
        Assert.Null(result.PayloadOf(ChartFamily.Key));
    }

    [Fact]
    public async Task Gantt_is_declared_through_the_registry_and_carries_the_payload()
    {
        Assert.True(DataFamilyBuilders.TryGet(DataFamilyIds.Gantt, out var builder));
        var card = CardTestData.Create(
            "g",
            "Gantt",
            new DiagramDefinition("gantt", new Dictionary<string, string> { ["y"] = "v", ["from"] = "v", ["to"] = "v" }, null),
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "dbo.t"),
            [],
            []);

        var payload = Assert.IsType<GanttPayload>(await builder.BuildAsync(Context(card, Rows())));

        Assert.Empty(payload.Rows);
    }

    [Fact]
    public void Gantt_payload_reads_back_through_its_key_and_not_through_matrices()
    {
        var payload = new GanttPayload([], DateTime.UtcNow, DateTime.UtcNow, "y", 100, "HH:mm");
        var result = new CardRenderResult("g", "G", "gantt", DataFamilyIds.Gantt, "plugin", Payload: payload);

        Assert.Same(payload, result.PayloadOf(GanttFamily.Key));
        Assert.Null(result.PayloadOf(MatrixFamily.Key));
    }
}
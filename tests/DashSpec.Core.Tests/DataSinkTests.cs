using DashSpec.Abstractions.Connectors;
using DashSpec.Abstractions.Data;
using DashSpec.Abstractions.Viewer;
using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>plugins/input/input-module: a sink reads and writes one store; the host checks access before the write.</summary>
public sealed class DataSinkTests
{
    private static readonly IReadOnlyList<ViewerPropertyDeclaration> Declarations =
    [
        ViewerPropertyDeclaration.Integer("visible_rows", 1, 200).WithAppliesTo("heatmap"),
        ViewerPropertyDeclaration.Flag("grid_lines").WithAppliesTo("heatmap"),
    ];

    private sealed class FakeWriter : IViewerCookieWriter
    {
        public Task WriteAsync(string name, string? value) => Task.CompletedTask;
    }

    private sealed class AdminSink : IDataSink
    {
        public string Id => "admin_only";

        public SinkAccess RequiredAccess => SinkAccess.Admin;

        public int Writes { get; private set; }

        public Task<TypedRowBatch> ReadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(TypedRowBatch.Empty);

        public Task<SinkWriteResult> WriteAsync(SinkWrite write, CancellationToken cancellationToken = default)
        {
            Writes++;
            return Task.FromResult(SinkWriteResult.Saved);
        }
    }

    private static (ViewerLayerSink Sink, ViewerPreferences Preferences) NewViewerLayer()
    {
        var preferences = new ViewerPreferences(Declarations, new FakeWriter());
        return (new ViewerLayerSink(preferences), preferences);
    }

    private static string Cell(TypedRowBatch batch, int row, string field) => batch[row].Get(field).AsString();

    private static int RowOf(TypedRowBatch batch, string target, string property)
    {
        for (var i = 0; i < batch.Count; i++)
        {
            if (Cell(batch, i, "target") == target && Cell(batch, i, "property") == property)
            {
                return i;
            }
        }

        throw new InvalidOperationException($"no row {target}.{property}");
    }

    [Fact]
    public async Task Viewer_layer_declares_viewer_access_and_the_id_viewer_layer()
    {
        var (sink, _) = NewViewerLayer();

        Assert.Equal("viewer_layer", sink.Id);
        Assert.Equal(SinkAccess.Viewer, sink.RequiredAccess);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task A_written_value_is_read_back_from_the_same_sink_without_reload()
    {
        var (sink, preferences) = NewViewerLayer();

        var result = await sink.WriteAsync(new SinkWrite("heatmap", "visible_rows", "25"));
        var rows = await sink.ReadAsync();

        Assert.Equal(SinkWriteOutcome.Saved, result.Outcome);
        var row = RowOf(rows, "heatmap", "visible_rows");
        Assert.Equal("25", Cell(rows, row, "value"));
        Assert.Equal("25", preferences.LayerFor("heatmap")["visible_rows"]);
    }

    [Fact]
    public async Task A_null_value_clears_the_property()
    {
        var (sink, _) = NewViewerLayer();
        await sink.WriteAsync(new SinkWrite("heatmap", "visible_rows", "25"));

        var result = await sink.WriteAsync(new SinkWrite("heatmap", "visible_rows", null));
        var rows = await sink.ReadAsync();

        Assert.Equal(SinkWriteOutcome.Saved, result.Outcome);
        Assert.True(rows[RowOf(rows, "heatmap", "visible_rows")].Get("value").IsNull);
    }

    [Fact]
    public async Task An_invalid_value_is_not_written_and_leaves_the_read_value_unchanged()
    {
        var (sink, _) = NewViewerLayer();
        await sink.WriteAsync(new SinkWrite("heatmap", "visible_rows", "25"));

        var result = await sink.WriteAsync(new SinkWrite("heatmap", "visible_rows", "9999"));
        var rows = await sink.ReadAsync();

        Assert.Equal(SinkWriteOutcome.Rejected, result.Outcome);
        Assert.False(string.IsNullOrWhiteSpace(result.Reason));
        Assert.Equal("25", Cell(rows, RowOf(rows, "heatmap", "visible_rows"), "value"));
    }

    [Fact]
    public async Task An_unknown_property_is_rejected()
    {
        var (sink, _) = NewViewerLayer();

        var result = await sink.WriteAsync(new SinkWrite("heatmap", "no_such_property", "1"));

        Assert.Equal(SinkWriteOutcome.Rejected, result.Outcome);
    }

    [Fact]
    public async Task A_setting_declared_for_a_family_is_offered_to_each_of_its_kinds()
    {
        var sink = new ViewerLayerSink(new ViewerPreferences(
            [ViewerPropertyDeclaration.Integer("height", 50, 4000).WithAppliesTo("chart")],
            new FakeWriter()));

        var rows = await sink.ReadAsync();
        var targets = Enumerable.Range(0, rows.Count).Select(i => Cell(rows, i, "target")).Distinct().ToList();

        Assert.Contains("bar", targets);
        Assert.Contains("line", targets);
        Assert.Contains("donut", targets);
        Assert.DoesNotContain("chart", targets);
        Assert.DoesNotContain("table", targets);
        Assert.All(Enumerable.Range(0, rows.Count), i => Assert.Equal("height", Cell(rows, i, "property")));
    }

    [Fact]
    public async Task The_host_refuses_a_write_when_the_caller_lacks_the_sink_access()
    {
        var admin = new AdminSink();
        var registry = new DataSinkRegistry([admin]);

        var result = await registry.WriteAsync("admin_only", new SinkWrite("t", "k", "v"), SinkAccess.Viewer);

        Assert.Equal(SinkWriteOutcome.Forbidden, result.Outcome);
        Assert.Equal(0, admin.Writes);
    }

    [Fact]
    public async Task The_host_passes_a_write_when_the_caller_has_the_sink_access()
    {
        var admin = new AdminSink();
        var registry = new DataSinkRegistry([admin]);

        var result = await registry.WriteAsync("admin_only", new SinkWrite("t", "k", "v"), SinkAccess.Admin);

        Assert.Equal(SinkWriteOutcome.Saved, result.Outcome);
        Assert.Equal(1, admin.Writes);
    }

    [Fact]
    public async Task An_unknown_sink_is_an_error_naming_the_available_ones()
    {
        var registry = new DataSinkRegistry([new AdminSink()]);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            registry.WriteAsync("nope", new SinkWrite("t", "k", "v"), SinkAccess.Admin));

        Assert.Contains("nope", ex.Message);
        Assert.Contains("admin_only", ex.Message);
    }

    [Fact]
    public async Task The_sink_lists_every_declared_setting_with_its_input_and_range_even_when_nothing_is_saved()
    {
        var (sink, _) = NewViewerLayer();

        var rows = await sink.ReadAsync();

        Assert.Equal(2, rows.Count);
        var visible = RowOf(rows, "heatmap", "visible_rows");
        Assert.True(rows[visible].Get("value").IsNull);
        Assert.Equal("number", Cell(rows, visible, "input"));
        Assert.Equal(1, rows[visible].Get("min").AsInt32());
        Assert.Equal(200, rows[visible].Get("max").AsInt32());
        var grid = RowOf(rows, "heatmap", "grid_lines");
        Assert.Equal("flag", Cell(rows, grid, "input"));
        Assert.Equal("true,false", Cell(rows, grid, "options"));
    }}

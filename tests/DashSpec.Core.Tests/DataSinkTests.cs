using DashSpec.Abstractions.Connectors;
using DashSpec.Abstractions.Data;
using DashSpec.Abstractions.Viewer;
using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>dash/input/input-module: a sink reads and writes one store; the host checks access before the write.</summary>
public sealed class DataSinkTests
{
    private static readonly IReadOnlyList<ViewerPropertyDeclaration> Declarations =
    [
        ViewerPropertyDeclaration.Integer("visible_rows", 1, 200),
        ViewerPropertyDeclaration.Flag("grid_lines"),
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
        Assert.Equal(1, rows.Count);
        Assert.Equal("heatmap", Cell(rows, 0, "target"));
        Assert.Equal("visible_rows", Cell(rows, 0, "property"));
        Assert.Equal("25", Cell(rows, 0, "value"));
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
        Assert.Equal(0, rows.Count);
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
        Assert.Equal("25", Cell(rows, 0, "value"));
    }

    [Fact]
    public async Task An_unknown_property_is_rejected()
    {
        var (sink, _) = NewViewerLayer();

        var result = await sink.WriteAsync(new SinkWrite("heatmap", "no_such_property", "1"));

        Assert.Equal(SinkWriteOutcome.Rejected, result.Outcome);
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
}

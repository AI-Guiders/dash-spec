using DashSpec.Abstractions.Connectors;
using DashSpec.Abstractions.Data;
using DashSpec.Abstractions.Query;
using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>plugins/input/input-module: a sink is a kind of source — a card reads its rows without SQL and without a connector.</summary>
public sealed class CardRowReaderTests
{
    private static readonly RowTypeSchema Schema = new("r", [new RowFieldSchema("v", DashPrimitiveKind.String)]);

    private sealed class FixedSink(string id, string value) : IDataSink
    {
        public string Id => id;

        public SinkAccess RequiredAccess => SinkAccess.Viewer;

        public Task<TypedRowBatch> ReadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(TypedRowBatch.Create(Schema, [new[] { DashValue.FromString(value) }]));

        public Task<SinkWriteResult> WriteAsync(SinkWrite write, CancellationToken cancellationToken = default) =>
            Task.FromResult(SinkWriteResult.Saved);
    }

    private sealed class CountingConnector : IDataSourceConnector
    {
        public int Queries { get; private set; }

        public string Id => "counting";

        public Task<TypedRowBatch> QueryAsync(CompiledQuery query, CancellationToken cancellationToken = default)
        {
            Queries++;
            return Task.FromResult(TypedRowBatch.Create(Schema, [new[] { DashValue.FromString("from-connector") }]));
        }

        public Task<IReadOnlyList<string>> QueryDistinctStringsAsync(string sql, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>([]);
    }

    private static CardDefinition Card(DataSourceKind kind, string value) =>
        CardTestData.Create(
            "c",
            "C",
            new DiagramDefinition("table", new Dictionary<string, string> { ["columns"] = "v" }, null),
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(kind, value),
            [],
            []);

    private static CompiledQuery Query() => new("SELECT 1", [], Schema);

    [Fact]
    public async Task A_sink_card_reads_the_sink_and_never_compiles_a_query_or_calls_the_connector()
    {
        var reader = new CardRowReader(new DataSinkRegistry([new FixedSink("layer", "from-sink")]));
        var connector = new CountingConnector();

        var rows = await reader.ReadAsync(
            Card(DataSourceKind.Sink, "layer"),
            () => throw new InvalidOperationException("a sink card must not compile a query"),
            connector);

        Assert.Equal("from-sink", rows[0].Get("v").AsString());
        Assert.Equal(0, connector.Queries);
    }

    [Fact]
    public async Task A_card_on_another_source_goes_to_the_connector()
    {
        var reader = new CardRowReader(new DataSinkRegistry([new FixedSink("layer", "from-sink")]));
        var connector = new CountingConnector();

        var rows = await reader.ReadAsync(Card(DataSourceKind.View, "dbo.t"), Query, connector);

        Assert.Equal("from-connector", rows[0].Get("v").AsString());
        Assert.Equal(1, connector.Queries);
    }

    [Fact]
    public async Task A_sink_that_is_not_loaded_is_named_in_the_error()
    {
        var reader = new CardRowReader(new DataSinkRegistry([new FixedSink("layer", "x")]));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => reader.ReadAsync(
            Card(DataSourceKind.Sink, "ghost"),
            Query,
            new CountingConnector()));

        Assert.Contains("ghost", ex.Message);
    }
}

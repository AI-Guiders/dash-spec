using DashSpec.Abstractions.Data;
using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Execution.Core.Tests;
public sealed class FlowCardExecutionTests
{
    private static readonly DataFlowModuleDefinition Flow = CreatePeakFlow();

    private static DataFlowModuleDefinition CreatePeakFlow()
    {
        var source = Source("utilization", "demo.v_daily_peak", "utilization", "UtilizationRow");
        var transformer = Transformer("reporting_calendar", "raw", "localized");
        var link = new DataFlowLinkDefinition(
            "utilization",
            Microsoft.FSharp.Core.FSharpOption<string>.Some("utilization"),
            "reporting_calendar",
            Microsoft.FSharp.Core.FSharpOption<string>.Some("raw"));

        return CreateModule([source], [transformer], [link]);
    }

    private static DataFlowSourceDefinition Source(
        string id,
        string fromValue,
        string outputPort,
        string outputRowType) =>
        new(
            id,
            DashSpec.Modeling.Parse.DataFlow.DataFlowProviderBinding.NewNamed("postgres"),
            DashSpec.Modeling.Parse.DataFlow.SourceOrigin.NewLeaf(
                DataFlowSourceFromKind.View,
                fromValue,
                Microsoft.FSharp.Core.FSharpOption<string>.None),
            string.Empty,
            outputPort,
            outputRowType,
            Microsoft.FSharp.Core.FSharpOption<string>.None);

    private static DataFlowTransformerDefinition Transformer(
        string id,
        string defaultInputPort,
        string defaultOutputPort,
        params DataFlowTransformStepDefinition[] steps) =>
        new(
            id,
            [],
            [System.Tuple.Create("localized", "UtilizationRowLocalized")],
            [],
            Microsoft.FSharp.Core.FSharpOption<string>.Some(defaultInputPort),
            Microsoft.FSharp.Core.FSharpOption<string>.Some(defaultOutputPort),
            steps);

    private static CardFlowInputDefinition FlowInput(string alias, string nodeId, string portName) =>
        new(
            alias,
            DashSpec.Modeling.Core.FlowNodeIdModule.create(nodeId),
            DashSpec.Modeling.Core.PortNameModule.create(portName));

    private static DataFlowModuleDefinition CreateModule(
        DataFlowSourceDefinition[] sources,
        DataFlowTransformerDefinition[] transformers,
        DataFlowLinkDefinition[] links) =>
        new(
            "peak",
            sources,
            transformers,
            [],
            links,
            DashSpec.Modeling.Core.FlowGraphModule.empty,
            [],
            false,
            []);

    [Fact]
    public void ApplyFlowInput_materializes_view_datasource_from_source_port()
    {
        var document = DocumentTestData.Create(
            "t",
            "T",
            null,
            SqlDialect.TSql,
            null,
            null,
            null,
            new LayoutDefinition { Columns = 12 },
                    TestModelDefaults.FiltersChrome,
            [],
            [],
            [],
            [
                CardTestData.Create(
                    "c",
                    "C",
                    new DiagramDefinition("table", new Dictionary<string, string>(), null),
                    DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, string.Empty, rowsType: string.Empty),
                    [],
                    [],
                    flowInput: FlowInput("rows", "utilization", "utilization")),
            ],
            dashflow: Flow);
        var resolved = FlowCardExecution.ApplyFlowInput(document.Cards[0], document);

        Assert.Equal("demo.v_daily_peak", resolved.DataSource.Value);
        Assert.Equal("UtilizationRow", resolved.DataSource.RowsType);
    }

    [Fact]
    public void ResolveProviderId_returns_named_source_provider()
    {
        var card = CardTestData.Create(
            "c",
            "C",
            new DiagramDefinition("table", new Dictionary<string, string>(), null),
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, string.Empty),
            [],
            [],
            flowInput: FlowInput("rows", "utilization", "utilization"));

        var document = DocumentTestData.Create(
            "t",
            "T",
            null,
            SqlDialect.TSql,
            null,
            null,
            null,
            new LayoutDefinition { Columns = 12 },
            TestModelDefaults.FiltersChrome,
            [],
            [],
            [],
            [card],
            dashflow: Flow);

        var materialized = DocumentFlowBinder.MaterializeCard(card, document);
        Assert.Equal("postgres", FlowCardExecution.ResolveProviderId(materialized));
    }

    [Fact]
    public void ApplyFlowInput_uses_transformer_output_row_type()
    {
        var document = DocumentTestData.Create(
            "t",
            "T",
            null,
            SqlDialect.TSql,
            null,
            null,
            null,
            new LayoutDefinition { Columns = 12 },
            TestModelDefaults.FiltersChrome,
            [],
            [],
            [],
            [
                CardTestData.Create(
                    "c",
                    "C",
                    new DiagramDefinition("table", new Dictionary<string, string>(), null),
                    DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, string.Empty, rowsType: string.Empty),
                    [],
                    [],
                    flowInput: FlowInput("rows", "reporting_calendar", "localized")),
            ],
            dashflow: Flow);

        var resolved = FlowCardExecution.ApplyFlowInput(document.Cards[0], document);

        Assert.Equal("UtilizationRowLocalized", resolved.DataSource.RowsType);
        Assert.Equal("demo.v_daily_peak", resolved.DataSource.Value);
    }


    [Fact]
    public void CardDataPipeline_runs_to_zone_on_transformer_path()
    {
        var flow = Flow.WithTransformers(
        [
            Transformer(
                "reporting_calendar",
                "raw",
                "localized",
                new DataFlowTransformStepDefinition(
                    BuiltinScalarTransformIds.ToZone,
                    [new DataFlowTransformParameterDefinition("offset_minutes", "180")])),
        ]);

        var document = DocumentTestData.Create(
            "t",
            "T",
            null,
            SqlDialect.TSql,
            null,
            null,
            null,
            new LayoutDefinition { Columns = 12 },
                    TestModelDefaults.FiltersChrome,
            [],
            [],
            [],
            [
                CardTestData.Create(
                    "c",
                    "C",
                    new DiagramDefinition("table", new Dictionary<string, string>(), null),
                    DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, string.Empty, rowsType: string.Empty),
                    [],
                    [],
                    flowInput: FlowInput("rows", "reporting_calendar", "localized")),
            ],
            dashflow: flow);

        var card = DocumentFlowBinder.MaterializeCard(document.Cards[0], document);
        var schema = new RowTypeSchema(
            "UtilizationRowLocalized",
            [new RowFieldSchema("bucket_start_utc", DashPrimitiveKind.DateTime)]);
        var utc = new DateTime(2026, 1, 15, 9, 0, 0, DateTimeKind.Utc);
        var batch = TypedRowBatch.Create(
            schema,
            new List<DashValue[]>
            {
                new[] { DashValue.FromDateTimeUtc(utc) },
            });

        var transformed = DataFlowCardDataPipeline.ApplyTransforms(document, card, batch);

        Assert.Equal(12, transformed[0].Get("bucket_start_utc").AsDateTimeUtc().Hour);
        Assert.True(transformed[0].Get("bucket_start_utc").IsDisplayWallClockDateTime);
    }

    [Fact]
    public void MaterializeCard_materializes_per_slot_flow_inputs()
    {
        var flow = Flow.WithSources(
        [
            Flow.Sources[0],
            Source("drill_src", "demo.v_drill", "rows", "UtilizationRow"),
        ]);

        var slots = new Dictionary<string, CardDiagramSlotDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            ["heatmap"] = new CardDiagramSlotDefinition
            {
                SlotRef = "heatmap",
                Diagram = new DiagramDefinition("heatmap", new Dictionary<string, string>(), null),
                DataSource = DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, string.Empty),
                BoundFilters = [],
                Legend = Microsoft.FSharp.Core.FSharpOption<LegendDefinition>.None,
                Presentation = Microsoft.FSharp.Core.FSharpOption<PresentationBlock>.None,
                SeriesTransform = Microsoft.FSharp.Core.FSharpOption<SeriesTransformBlock>.None,
                FlowInput = Microsoft.FSharp.Core.FSharpOption<CardFlowInputDefinition>.Some(FlowInput("rows", "utilization", "utilization")),
            },
            ["drill"] = new CardDiagramSlotDefinition
            {
                SlotRef = "drill",
                Diagram = new DiagramDefinition("table", new Dictionary<string, string>(), null),
                DataSource = DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, string.Empty),
                BoundFilters = [],
                Legend = Microsoft.FSharp.Core.FSharpOption<LegendDefinition>.None,
                Presentation = Microsoft.FSharp.Core.FSharpOption<PresentationBlock>.None,
                SeriesTransform = Microsoft.FSharp.Core.FSharpOption<SeriesTransformBlock>.None,
                FlowInput = Microsoft.FSharp.Core.FSharpOption<CardFlowInputDefinition>.Some(FlowInput("rows", "drill_src", "rows")),
            },
        };

        var card = CardTestData.Create(
            "c",
            "C",
            slots["heatmap"].Diagram,
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, string.Empty),
            [],
            [],
            diagramSlotRef: "heatmap",
            diagramSlots: slots,
            flowInput: FlowInput("rows", "utilization", "utilization"));

        var document = DocumentTestData.Create(
            "t",
            "T",
            null,
            SqlDialect.TSql,
            null,
            null,
            null,
            new LayoutDefinition { Columns = 12 },
            TestModelDefaults.FiltersChrome,
            [],
            [],
            [],
            [card],
            dashflow: flow);

        var materialized = DocumentFlowBinder.MaterializeCard(card, document);

        Assert.Equal("demo.v_daily_peak", materialized.DiagramSlots!["heatmap"].DataSource.Value);
        Assert.Equal("demo.v_drill", materialized.DiagramSlots!["drill"].DataSource.Value);
        Assert.Equal("demo.v_daily_peak", materialized.DataSource.Value);
    }

    // === data/transform/db-transforms-full-coverage slice 3: composite source materialization ===

    private static DataFlowSourceDefinition CompositeSource(
        string id,
        DashSpec.Modeling.Parse.DataFlow.SourceOrigin origin,
        string rowsType = "") =>
        new(
            id,
            DashSpec.Modeling.Parse.DataFlow.DataFlowProviderBinding.NewNamed("postgres"),
            origin,
            string.Empty,
            "rows",
            rowsType,
            Microsoft.FSharp.Core.FSharpOption<string>.None);

    [Fact]
    public void Composite_source_materializes_as_sql_query_datasource()
    {
        var on = Microsoft.FSharp.Collections.ListModule.OfSeq(new[] { "user_id" });
        var condition = new DashSpec.Modeling.Parse.DataFlow.JoinCondition(
            on,
            Microsoft.FSharp.Collections.FSharpList<string>.Empty,
            Microsoft.FSharp.Collections.FSharpList<string>.Empty);
        var joinOrigin = DashSpec.Modeling.Parse.DataFlow.SourceOrigin.NewInnerJoin(
            "utilization",
            "users",
            condition);

        var sources = new[]
        {
            Source("utilization", "demo.v_utilization", "rows", "UtilizationRow"),
            Source("users", "demo.v_users", "rows", "UserRow"),
            CompositeSource("joined", joinOrigin),
        };

        var flow = CreateModule(sources, [], []);
        var dataSource = FlowCardExecution.MaterializeDataSource(
            flow,
            FlowInput("rows", "joined", "rows"));

        Assert.Equal(DataSourceKind.Sql, dataSource.Kind);
        Assert.Equal(
            DashSpec.Modeling.Parse.DataSource.DataSourceSqlCarrier.Query,
            dataSource.SqlCarrier.Value);
        Assert.Contains("SELECT * FROM demo.v_utilization AS l INNER JOIN demo.v_users AS r", dataSource.Value);
        Assert.Contains("ON l.user_id = r.user_id", dataSource.Value);
    }

    [Fact]
    public void Composite_source_compiles_through_query_compiler()
    {
        var on = Microsoft.FSharp.Collections.ListModule.OfSeq(new[] { "user_id" });
        var condition = new DashSpec.Modeling.Parse.DataFlow.JoinCondition(
            on,
            Microsoft.FSharp.Collections.FSharpList<string>.Empty,
            Microsoft.FSharp.Collections.FSharpList<string>.Empty);
        var joinOrigin = DashSpec.Modeling.Parse.DataFlow.SourceOrigin.NewInnerJoin(
            "utilization",
            "users",
            condition);

        var sources = new[]
        {
            Source("utilization", "demo.v_utilization", "rows", "UtilizationRow"),
            Source("users", "demo.v_users", "rows", "UserRow"),
            CompositeSource("joined", joinOrigin, "JoinedRow"),
        };
        var flow = CreateModule(sources, [], []);

        var card = CardTestData.Create(
            "c",
            "C",
            new DiagramDefinition("table", new Dictionary<string, string>(), null),
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, string.Empty, rowsType: string.Empty),
            ["app_name"],
            [],
            flowInput: FlowInput("rows", "joined", "rows"));
        var document = DocumentTestData.Create(
            "t",
            "T",
            null,
            SqlDialect.TSql,
            null,
            null,
            null,
            new LayoutDefinition { Columns = 12 },
            TestModelDefaults.FiltersChrome,
            [],
            [],
            [],
            [card],
            dashflow: flow);

        // The card materializes the composite as a Sql/Query datasource, then
        // QueryCompiler compiles it through its existing Sql branch — no parallel
        // machinery: WHERE pushdown, parameters and limits ride as before.
        var materialized = FlowCardExecution.ApplyFlowInput(document.Cards[0], document);
        var rowTypes = new RowTypeCatalog(new Dictionary<string, RowTypeSchema>
        {
            ["JoinedRow"] = new RowTypeSchema("JoinedRow", [
                new RowFieldSchema("user_id", DashPrimitiveKind.String),
                new RowFieldSchema("app_name", DashPrimitiveKind.String),
            ]),
        });
        var filters = new FilterState();
        filters.SetField("app_name", ["AcmeDraw"]);
        var index = new Dictionary<string, DashSpec.Modeling.Parse.Filter.FilterDefinition>
        {
            ["app_name"] = new()
            {
                Kind = DashSpec.Modeling.Parse.Filter.FilterKind.Field,
                Name = "app_name",
                ColumnReference = Microsoft.FSharp.Core.FSharpOption<string>.Some("app_name"),
            },
        };

        var query = DashSpec.Execution.Compilation.QueryCompiler.Compile(materialized, filters, index, rowTypes);

        Assert.Contains("(SELECT * FROM demo.v_utilization AS l INNER JOIN demo.v_users AS r", query.Sql);
        Assert.Contains("ON l.user_id = r.user_id) AS _dashspec_q", query.Sql);
        Assert.Contains("WHERE 1=1 AND app_name = @app_name_0", query.Sql);
    }
}

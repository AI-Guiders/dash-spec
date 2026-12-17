namespace DashSpec.Modeling.Parse.Tests

open System
open System.IO
open Xunit
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse.Types
open DashSpec.Modeling.Parse.DataFlow

module DataFlowProjectorTests =

    let private fixturePath (fileName: string) =
        Path.Combine(__SOURCE_DIRECTORY__, "Fixtures", "dataflow", fileName)

    let private readFixture (fileName: string) =
        File.ReadAllText(fixturePath fileName)

    let private loadCatalog (typesFileName: string) =
        readFixture typesFileName
        |> TypeProjector.parseTypesModule
        |> TypeCatalog.ofDefinitions

    let private parseWith (typesFileName: string) (flowFileName: string) =
        DataFlowProjector.parseModule (readFixture flowFileName) (loadCatalog typesFileName)

    let private parseEmpty (flowFileName: string) =
        DataFlowProjector.parseModule (readFixture flowFileName) TypeCatalog.empty

    [<Fact>]
    let ``stdlib time unit defines DateTime shape`` () =
        let stdlibPath =
            Path.GetFullPath(
                Path.Combine(
                    __SOURCE_DIRECTORY__,
                    "..", "..",
                    "src", "DashSpec.Execution.Core", "stdlib",
                    "types",
                    "time.ds"))

        let text = DashSpec.Modeling.Parse.Document.UnitSource.readUnit stdlibPath
        let catalog = TypeCatalog.ofDefinitions(TypeProjector.parseTypesModule text)

        match TypeCatalog.validate catalog with
        | Result.Error errors -> Assert.Fail(String.concat "; " errors)
        | Result.Ok () -> Assert.True(TypeCatalog.tryGet catalog "DateTime" |> Option.isSome)

    [<Fact>]
    let ``source use provider infer binds manifest default`` () =
        let module' = parseWith "utilization_types.ds" "infer_default.ds"
        Assert.Equal(DataFlowProviderBinding.Infer, module'.Sources.[0].Provider)

    [<Fact>]
    let ``parse dashflow source transformer ports and link`` () =
        let module' = parseWith "utilization_types.ds" "demo_peak_report_ports.ds"

        Assert.Equal("demo_peak_report", module'.FlowId)
        Assert.Empty(module'.Diagnostics)
        Assert.Equal(1, module'.Sources.Length)
        Assert.Equal(SourceOrigin.Leaf(SourceFromKind.View, "demo.v_daily_peak", None), module'.Sources.[0].Origin)
        Assert.Equal(1, module'.Links.Length)
        Assert.Equal(Some "utilization", module'.Links.[0].FromPort)
        Assert.Equal(Some "raw", module'.Links.[0].ToPort)

        let step = module'.Transformers.[0].Steps |> Array.exactlyOne
        Assert.Equal("to_zone", step.PluginId)
        Assert.Equal("timeshift", step.Parameters |> Array.find (fun p -> p.Key = "zone_kind") |> fun p -> p.Value)
        Assert.Equal("UTC+3", step.Parameters |> Array.find (fun p -> p.Key = "zone") |> fun p -> p.Value)
        Assert.Equal("180", step.Parameters |> Array.find (fun p -> p.Key = "offset_minutes") |> fun p -> p.Value)

    [<Fact>]
    let ``parse flow block with arrow links and defaults`` () =
        let module' = parseWith "utilization_types.ds" "demo_peak_report_default_port.ds"

        Assert.Equal("demo_peak_report", module'.FlowId)
        Assert.Empty(module'.Diagnostics)
        Assert.Equal(1, module'.Links.Length)
        Assert.Equal("utilization", module'.Links.[0].FromNode)
        Assert.Equal("reporting_calendar", module'.Links.[0].ToNode)
        Assert.Equal(None, module'.Links.[0].ToPort)
        Assert.Equal(Some "raw", module'.Transformers.[0].DefaultInputPort)

        let edge = module'.Graph.Edges |> List.find (fun e -> e.To.NodeId = FlowNodeId.create "reporting_calendar")
        Assert.Equal(PortName.create "raw", edge.To.PortName)

    [<Fact>]
    let ``default input resolves link when transformer has multiple inputs`` () =
        let module' = parseWith "utilization_types.ds" "multi_in.ds"

        Assert.Empty(module'.Diagnostics)
        let edge = module'.Graph.Edges |> List.exactlyOne
        Assert.Equal(PortName.create "primary", edge.To.PortName)

    [<Fact>]
    let ``parse nested flow as composite node with parent links`` () =
        let module' = parseWith "pipeline_types.ds" "pipeline.ds"

        Assert.Equal(1, module'.NestedFlows.Length)
        Assert.Equal("enrich", module'.NestedFlows.[0].Id)
        Assert.Empty(module'.Diagnostics)

        match module'.Graph.Nodes.TryGetValue (FlowNodeId.create "enrich") with
        | false, _ -> Assert.Fail("composite node missing")
        | true, node ->
            Assert.Equal(FlowNodeKind.Composite, node.Kind)
            Assert.Equal(Some "enrich", node.InnerFlowId)

        let toEnrich = module'.Graph.Edges |> List.find (fun e -> e.To.NodeId = FlowNodeId.create "enrich")
        Assert.Equal(PortName.create "in", toEnrich.To.PortName)
        Assert.Equal("in", module'.NestedFlows.[0].ExternalInputs.[0].ExternalName)
        Assert.Equal("one", module'.NestedFlows.[0].ExternalInputs.[0].InnerNodeId)

    [<Fact>]
    let ``parent short port is ambiguous when two boundary nodes share inner port name`` () =
        let ex =
            Assert.Throws<DashSpecParseException>(fun () ->
                parseWith "row_types.ds" "parent_ambiguous.ds" |> ignore)

        Assert.Contains("ambiguous", ex.Message)

    [<Fact>]
    let ``parent qualified port targets one boundary when inner names collide`` () =
        let module' = parseWith "row_types.ds" "parent_qualified.ds"

        Assert.Empty(module'.Diagnostics)
        let edge = module'.Graph.Edges |> List.exactlyOne
        Assert.Equal(PortName.create "alpha.alpha1", edge.To.PortName)

    [<Fact>]
    let ``rejects dataflow and bare flow roots`` () =
        Assert.Throws<DashSpecUnitHeaderException>(fun () ->
            DataFlowProjector.parseModule "dataflow x\nend flow x\n" TypeCatalog.empty |> ignore)
        |> ignore

        Assert.Throws<DashSpecUnitHeaderException>(fun () ->
            DataFlowProjector.parseModule "flow x\nend flow x\n" TypeCatalog.empty |> ignore)
        |> ignore

    [<Fact>]
    let ``iana_to_timeshift converts IANA zone to offset_minutes`` () =
        let previous = ZoneResolveReference.Utc
        ZoneResolveReference.Utc <- System.DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc)

        try
            let module' = parseWith "utilization_types.ds" "iana_zone.ds"
            let step = module'.Transformers.[0].Steps |> Array.exactlyOne

            Assert.Equal("iana_to_timeshift", step.PluginId)
            Assert.Equal("Europe/Moscow", step.Parameters |> Array.find (fun p -> p.Key = "iana") |> fun p -> p.Value)
            Assert.Equal("180", step.Parameters |> Array.find (fun p -> p.Key = "offset_minutes") |> fun p -> p.Value)
        finally
            ZoneResolveReference.Utc <- previous

    [<Fact>]
    let ``to_zone rejects IANA zone literal`` () =
        Assert.Throws<DashSpecParseException>(fun () ->
            parseWith "utilization_types.ds" "bad_to_zone.ds" |> ignore)
        |> ignore

    [<Fact>]
    let ``iana_to_timeshift rejects unknown zone ids`` () =
        Assert.Throws<DashSpecParseException>(fun () ->
            parseWith "utilization_types.ds" "bad_zone.ds" |> ignore)
        |> ignore

    [<Fact>]
    let ``timeshift_to_iana resolves offset to representative iana`` () =
        let previous = ZoneResolveReference.Utc
        ZoneResolveReference.Utc <- System.DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc)

        try
            let module' = parseWith "utilization_types.ds" "reverse_zone.ds"
            let step = module'.Transformers.[0].Steps |> Array.exactlyOne

            Assert.Equal("timeshift_to_iana", step.PluginId)
            Assert.Equal("180", step.Parameters |> Array.find (fun p -> p.Key = "offset_minutes") |> fun p -> p.Value)
            Assert.Equal("true", step.Parameters |> Array.find (fun p -> p.Key = "lossy") |> fun p -> p.Value)
            Assert.False(String.IsNullOrWhiteSpace(step.Parameters |> Array.find (fun p -> p.Key = "iana") |> fun p -> p.Value))
        finally
            ZoneResolveReference.Utc <- previous

    [<Fact>]
    let ``to_zone accepts offset_minutes only`` () =
        let module' = parseWith "utilization_types.ds" "minutes_only.ds"
        let step = module'.Transformers.[0].Steps |> Array.exactlyOne
        Assert.Equal("180", step.Parameters |> Array.exactlyOne |> fun p -> p.Value)

    [<Fact>]
    let ``legacy from view source parses to Leaf origin`` () =
        let module' = parseWith "utilization_types.ds" "legacy_leaf.ds"

        Assert.Equal(
            SourceOrigin.Leaf(SourceFromKind.View, "demo.v_daily_peak", None),
            module'.Sources.[0].Origin)
        Assert.Equal("UtilizationRow", module'.Sources.[0].OutputRowType)
        Assert.Equal("utilization", module'.Sources.[0].OutputPort)

    [<Fact>]
    let ``new-form source with annotation and View origin parses`` () =
        let module' = parseWith "my_row_types.ds" "new_form_leaf.ds"
        let source = module'.Sources.[0]

        Assert.Equal("s1", source.Id)
        Assert.Equal(SourceOrigin.Leaf(SourceFromKind.View, "demo.v_a", None), source.Origin)
        Assert.Equal("MyRow", source.OutputRowType)
        Assert.Equal(DataFlowProviderBinding.Infer, source.Provider)

    [<Fact>]
    let ``new-form InnerJoin source parses with join condition`` () =
        let module' = parseEmpty "new_form_join.ds"

        Assert.Equal(3, module'.Sources.Length)
        let join = module'.Sources.[2]
        Assert.Equal(SourceOrigin.InnerJoin("a", "b", { On = [ "user_id"; "usage_day" ]; LeftKey = []; RightKey = [] }), join.Origin)
        Assert.Equal("JR", join.OutputRowType)
        Assert.Equal(DataFlowProviderBinding.Infer, join.Provider)
        Assert.Equal("utc", join.TimeZone)

    [<Theory>]
    [<InlineData("provider_mismatch.ds")>]
    [<InlineData("tz_mismatch.ds")>]
    [<InlineData("nested_composition.ds")>]
    [<InlineData("leaf_condition.ds")>]
    [<InlineData("unknown_constituent.ds")>]
    [<InlineData("no_origin.ds")>]
    let ``invalid source composition or origin raises parse error`` (fixtureFile: string) =
        Assert.Throws<DashSpecParseException>(fun () -> parseEmpty fixtureFile |> ignore)
        |> ignore

    [<Fact>]
    let ``a sink is a source kind and carries its id`` () =
        let module' = parseEmpty "sink_source.ds"
        Assert.Equal(SourceOrigin.Leaf(SourceFromKind.Sink, "viewer_layer", None), module'.Sources.[0].Origin)

    [<Fact>]
    let ``a composite source over sinks names the source in the error`` () =
        let ex = Assert.Throws<DashSpecParseException>(fun () -> parseEmpty "sink_composite.ds" |> ignore)
        Assert.Contains("both", ex.Message)

    [<Fact>]
    let ``new-form UnionAll source parses with empty body`` () =
        let module' = parseEmpty "union_all.ds"
        Assert.Equal(SourceOrigin.UnionAll("a", "b"), module'.Sources.[2].Origin)

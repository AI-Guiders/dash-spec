namespace DashSpec.Modeling.Core.Tests

open Xunit
open DashSpec.Modeling.Core

module TypeCatalogTests =

    [<Fact>]
    let ``flatten nested UDT to dotted primitive paths`` () =
        let defs =
            [ { Name = "UtcOffset"
                Fields =
                  [| RowFieldDef.create "TotalMinutes" (DashType.Primitive DashPrimitive.Int) false |] }
              { Name = "Date"
                Fields =
                  [| RowFieldDef.create "Year" (DashType.Primitive DashPrimitive.Int) false
                     RowFieldDef.create "Month" (DashType.Primitive DashPrimitive.Int) false
                     RowFieldDef.create "Day" (DashType.Primitive DashPrimitive.Int) false
                     RowFieldDef.create "Offset" (DashType.Named "UtcOffset") false |] }
              { Name = "UsageDayRow"
                Fields =
                  [| RowFieldDef.create "UsageDay" (DashType.Named "Date") false
                     RowFieldDef.create "PeakConcurrentApps" (DashType.Primitive DashPrimitive.Int) false |] } ]

        let catalog = TypeCatalog.ofDefinitions defs

        match TypeCatalog.flattenRowType catalog "UsageDayRow" with
        | Result.Error message -> Assert.Fail(message)
        | Result.Ok fields ->
            Assert.Contains(fields, fun field -> field.Path = "UsageDay.Year")
            Assert.Contains(fields, fun field -> field.Path = "UsageDay.Offset.TotalMinutes")
            Assert.Contains(fields, fun field -> field.Path = "PeakConcurrentApps")

    [<Fact>]
    let ``flow graph type check rejects row mismatch`` () =
        let catalog =
            TypeCatalog.ofDefinitions
                [ { Name = "A"
                    Fields = [| RowFieldDef.create "X" (DashType.Primitive DashPrimitive.Int) false |] }
                  { Name = "B"
                    Fields = [| RowFieldDef.create "Y" (DashType.Primitive DashPrimitive.String) false |] } ]

        let graph =
            FlowGraph.ofNodes
                [ { Id = "s"
                    Kind = FlowNodeKind.Source
                    InnerFlowId = None
                    Inputs = Array.empty
                    Outputs = [| { Name = "out"; Type = DashPortType.Rows "A" } |] }
                  { Id = "t"
                    Kind = FlowNodeKind.Transformer
                    InnerFlowId = None
                    Inputs = [| { Name = "in"; Type = DashPortType.Rows "B" } |]
                    Outputs = Array.empty } ]
                [ { From = { NodeId = "s"; PortName = "out" }
                    To = { NodeId = "t"; PortName = "in" } } ]

        let diagnostics = FlowGraph.typeCheck graph catalog
        Assert.Contains(diagnostics, fun diag -> diag.Code = "DFLOW003")

    [<Fact>]
    let ``flow graph type check reports cycle as DFLOW005`` () =
        let catalog =
            TypeCatalog.ofDefinitions
                [ { Name = "A"
                    Fields = [| RowFieldDef.create "X" (DashType.Primitive DashPrimitive.Int) false |] } ]

        let graph =
            FlowGraph.ofNodes
                [ { Id = "t1"
                    Kind = FlowNodeKind.Transformer
                    InnerFlowId = None
                    Inputs = [| { Name = "in"; Type = DashPortType.Stream "A" } |]
                    Outputs = [| { Name = "out"; Type = DashPortType.Stream "A" } |] }
                  { Id = "t2"
                    Kind = FlowNodeKind.Transformer
                    InnerFlowId = None
                    Inputs = [| { Name = "in"; Type = DashPortType.Stream "A" } |]
                    Outputs = [| { Name = "out"; Type = DashPortType.Stream "A" } |] } ]
                [ { From = { NodeId = "t1"; PortName = "out" }
                    To = { NodeId = "t2"; PortName = "in" } }
                  { From = { NodeId = "t2"; PortName = "out" }
                    To = { NodeId = "t1"; PortName = "in" } } ]

        let diagnostics = FlowGraph.typeCheck graph catalog
        Assert.Contains(diagnostics, fun diag -> diag.Code = "DFLOW005")

    [<Fact>]
    let ``flow graph and wiring graph sliceNeighborhood respect hop distance`` () =
        let flow =
            FlowGraph.ofNodes
                [ { Id = "s"; Kind = FlowNodeKind.Source; InnerFlowId = None; Inputs = [||]; Outputs = [||] }
                  { Id = "t1"; Kind = FlowNodeKind.Transformer; InnerFlowId = None; Inputs = [||]; Outputs = [||] }
                  { Id = "t2"; Kind = FlowNodeKind.Transformer; InnerFlowId = None; Inputs = [||]; Outputs = [||] }
                  { Id = "t3"; Kind = FlowNodeKind.Transformer; InnerFlowId = None; Inputs = [||]; Outputs = [||] } ]
                [ { From = { NodeId = "s"; PortName = "out" }; To = { NodeId = "t1"; PortName = "in" } }
                  { From = { NodeId = "t1"; PortName = "out" }; To = { NodeId = "t2"; PortName = "in" } }
                  { From = { NodeId = "t2"; PortName = "out" }; To = { NodeId = "t3"; PortName = "in" } } ]

        let slicedFlow = FlowGraph.sliceNeighborhood "S" 1 flow
        Assert.True(slicedFlow.Nodes.ContainsKey "s")
        Assert.True(slicedFlow.Nodes.ContainsKey "t1")
        Assert.False(slicedFlow.Nodes.ContainsKey "t2")
        Assert.False(slicedFlow.Nodes.ContainsKey "t3")

        let wiring =
            WiringGraph.create
                [ { Id = "a"; Kind = WiringNodeKind.Filter; Scope = None }
                  { Id = "b"; Kind = WiringNodeKind.Card; Scope = None }
                  { Id = "c"; Kind = WiringNodeKind.Slot; Scope = None } ]
                [ { From = "a"; FromPort = None; To = "B"; ToPort = None; Kind = WiringEdgeKind.Route; Scope = None }
                  { From = "b"; FromPort = None; To = "c"; ToPort = None; Kind = WiringEdgeKind.Flow; Scope = None } ]

        let slicedWiring = WiringGraph.sliceNeighborhood "a" 1 wiring
        Assert.True(slicedWiring.Nodes.ContainsKey "a")
        Assert.True(slicedWiring.Nodes.ContainsKey "b")
        Assert.False(slicedWiring.Nodes.ContainsKey "c")

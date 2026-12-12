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
                [ { Id = FlowNodeId.create "s"
                    Kind = FlowNodeKind.Source
                    InnerFlowId = None
                    Inputs = Array.empty
                    Outputs = [| { Name = PortName.create "out"; Type = DashPortType.Rows "A" } |] }
                  { Id = FlowNodeId.create "t"
                    Kind = FlowNodeKind.Transformer
                    InnerFlowId = None
                    Inputs = [| { Name = PortName.create "in"; Type = DashPortType.Rows "B" } |]
                    Outputs = Array.empty } ]
                [ { From = { NodeId = FlowNodeId.create "s"; PortName = PortName.create "out" }
                    To = { NodeId = FlowNodeId.create "t"; PortName = PortName.create "in" } } ]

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
                [ { Id = FlowNodeId.create "t1"
                    Kind = FlowNodeKind.Transformer
                    InnerFlowId = None
                    Inputs = [| { Name = PortName.create "in"; Type = DashPortType.Stream "A" } |]
                    Outputs = [| { Name = PortName.create "out"; Type = DashPortType.Stream "A" } |] }
                  { Id = FlowNodeId.create "t2"
                    Kind = FlowNodeKind.Transformer
                    InnerFlowId = None
                    Inputs = [| { Name = PortName.create "in"; Type = DashPortType.Stream "A" } |]
                    Outputs = [| { Name = PortName.create "out"; Type = DashPortType.Stream "A" } |] } ]
                [ { From = { NodeId = FlowNodeId.create "t1"; PortName = PortName.create "out" }
                    To = { NodeId = FlowNodeId.create "t2"; PortName = PortName.create "in" } }
                  { From = { NodeId = FlowNodeId.create "t2"; PortName = PortName.create "out" }
                    To = { NodeId = FlowNodeId.create "t1"; PortName = PortName.create "in" } } ]

        let diagnostics = FlowGraph.typeCheck graph catalog
        Assert.Contains(diagnostics, fun diag -> diag.Code = "DFLOW005")

    [<Fact>]
    let ``flow graph and wiring graph sliceNeighborhood respect hop distance and case-insensitive Identity`` () =
        let flow =
            FlowGraph.ofNodes
                [ { Id = FlowNodeId.create "s"; Kind = FlowNodeKind.Source; InnerFlowId = None; Inputs = [||]; Outputs = [||] }
                  { Id = FlowNodeId.create "t1"; Kind = FlowNodeKind.Transformer; InnerFlowId = None; Inputs = [||]; Outputs = [||] }
                  { Id = FlowNodeId.create "t2"; Kind = FlowNodeKind.Transformer; InnerFlowId = None; Inputs = [||]; Outputs = [||] }
                  { Id = FlowNodeId.create "t3"; Kind = FlowNodeKind.Transformer; InnerFlowId = None; Inputs = [||]; Outputs = [||] } ]
                [ { From = { NodeId = FlowNodeId.create "s"; PortName = PortName.create "out" }
                    To = { NodeId = FlowNodeId.create "t1"; PortName = PortName.create "in" } }
                  { From = { NodeId = FlowNodeId.create "t1"; PortName = PortName.create "out" }
                    To = { NodeId = FlowNodeId.create "t2"; PortName = PortName.create "in" } }
                  { From = { NodeId = FlowNodeId.create "t2"; PortName = PortName.create "out" }
                    To = { NodeId = FlowNodeId.create "t3"; PortName = PortName.create "in" } } ]

        let slicedFlow = FlowGraph.sliceNeighborhood "S" 1 flow
        Assert.True(slicedFlow.Nodes.ContainsKey (FlowNodeId.create "s"))
        Assert.True(slicedFlow.Nodes.ContainsKey (FlowNodeId.create "T1"))
        Assert.False(slicedFlow.Nodes.ContainsKey (FlowNodeId.create "t2"))
        Assert.False(slicedFlow.Nodes.ContainsKey (FlowNodeId.create "t3"))

        let wiring =
            WiringGraph.create
                [ { Id = WiringNodeId.create "a"; Kind = WiringNodeKind.Filter; Scope = None }
                  { Id = WiringNodeId.create "b"; Kind = WiringNodeKind.Card; Scope = None }
                  { Id = WiringNodeId.create "c"; Kind = WiringNodeKind.Slot; Scope = None } ]
                [ { From = WiringNodeId.create "a"; FromPort = None; To = WiringNodeId.create "B"; ToPort = None; Kind = WiringEdgeKind.Route; Scope = None }
                  { From = WiringNodeId.create "b"; FromPort = None; To = WiringNodeId.create "c"; ToPort = None; Kind = WiringEdgeKind.Flow; Scope = None } ]

        let slicedWiring = WiringGraph.sliceNeighborhood "a" 1 wiring
        Assert.True(slicedWiring.Nodes.ContainsKey (WiringNodeId.create "A"))
        Assert.True(slicedWiring.Nodes.ContainsKey (WiringNodeId.create "b"))
        Assert.False(slicedWiring.Nodes.ContainsKey (WiringNodeId.create "c"))

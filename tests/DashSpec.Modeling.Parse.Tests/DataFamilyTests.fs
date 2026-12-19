namespace DashSpec.Modeling.Parse.Tests

open System
open Xunit
open DashSpec.Modeling.Parse
open DashSpec.Modeling.Parse.Diagram

/// <summary>language/diagram/data-families-by-plugins: a data family is declared, not enumerated.</summary>
[<Xunit.Collection("GridDefault")>]
module DataFamilyTests =

    let private memoFamily : DataFamilyDescriptor =
        { Id = "memo"
          Properties = []
          FullWidth = true
          InputOnly = false }

    [<Fact>]
    let ``a declared family carries its kinds`` () =
        DataFamilyRegistry.declare memoFamily
        DiagramKindRegistry.registerPluginKind "memo_kind" "memo" false []
        let found, spec = DiagramKindRegistry.tryResolve "memo_kind"
        Assert.True found
        Assert.Equal("memo", spec.DataFamily)

    [<Fact>]
    let ``a kind of an unknown family is an error that lists the known families`` () =
        let ex =
            Assert.Throws<InvalidOperationException>(fun () ->
                DiagramKindRegistry.registerPluginKind "ghost_kind" "no_such_family" false [])
        Assert.Contains("no_such_family", ex.Message)
        Assert.Contains("chart", ex.Message)
        Assert.False(fst (DiagramKindRegistry.tryResolve "ghost_kind"))

    [<Fact>]
    let ``the five builtin families are declared through the same registry`` () =
        for family in [ "chart"; "table"; "scalar"; "matrix"; "gantt" ] do
            Assert.True(DataFamilyRegistry.isDeclared family, family)

    [<Fact>]
    let ``layout width comes from the descriptor`` () =
        DataFamilyRegistry.declare memoFamily
        Assert.True(DataFamilyRegistry.isFullWidth "table")
        Assert.True(DataFamilyRegistry.isFullWidth "matrix")
        Assert.True(DataFamilyRegistry.isFullWidth "gantt")
        Assert.False(DataFamilyRegistry.isFullWidth "chart")
        Assert.False(DataFamilyRegistry.isFullWidth "scalar")
        Assert.True(DataFamilyRegistry.isFullWidth "memo")

    [<Fact>]
    let ``declaring a family with an empty id is an error`` () =
        Assert.Throws<ArgumentException>(fun () ->
            DataFamilyRegistry.declare { Id = " "; Properties = []; FullWidth = false; InputOnly = false })
        |> ignore

    [<Theory>]
    [<InlineData("boxplot")>]
    [<InlineData("box")>]
    [<InlineData("treemap")>]
    [<InlineData("gauge")>]
    [<InlineData("windrose")>]
    [<InlineData("wind_rose")>]
    [<InlineData("sparkline")>]
    let ``a kind no renderer draws is not in the language`` (kind: string) =
        Assert.False(fst (DiagramKindRegistry.tryResolve kind), kind)
        Assert.DoesNotContain(kind, DashSpec.Modeling.Parse.Lexing.DashSpecKeywords.diagramKinds)

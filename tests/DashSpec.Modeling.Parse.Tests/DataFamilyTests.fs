namespace DashSpec.Modeling.Parse.Tests

open System
open Xunit
open DashSpec.Modeling.Parse
open DashSpec.Modeling.Parse.Diagram

/// <summary>dash/language/data-families-by-plugins: a data family is declared, not enumerated.</summary>
[<Xunit.Collection("GridDefault")>]
module DataFamilyTests =

    let private formFamily : DataFamilyDescriptor =
        { Id = "form"
          Properties = []
          FullWidth = true }

    [<Fact>]
    let ``a declared family carries its kinds`` () =
        DataFamilyRegistry.declare formFamily
        DiagramKindRegistry.registerPluginKind "form_kind" "form" false []
        let found, spec = DiagramKindRegistry.tryResolve "form_kind"
        Assert.True found
        Assert.Equal("form", spec.DataFamily)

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
        DataFamilyRegistry.declare formFamily
        Assert.True(DataFamilyRegistry.isFullWidth "table")
        Assert.True(DataFamilyRegistry.isFullWidth "matrix")
        Assert.True(DataFamilyRegistry.isFullWidth "gantt")
        Assert.False(DataFamilyRegistry.isFullWidth "chart")
        Assert.False(DataFamilyRegistry.isFullWidth "scalar")
        Assert.True(DataFamilyRegistry.isFullWidth "form")

    [<Fact>]
    let ``declaring a family with an empty id is an error`` () =
        Assert.Throws<ArgumentException>(fun () ->
            DataFamilyRegistry.declare { Id = " "; Properties = []; FullWidth = false })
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

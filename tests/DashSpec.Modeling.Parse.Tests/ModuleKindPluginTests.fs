namespace DashSpec.Modeling.Parse.Tests

open System
open System.IO
open Xunit
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse
open DashSpec.Modeling.Parse.Document
open DashSpec.Modeling.Parse.Import
open DashSpec.Modeling.Parse.Syntax

/// <summary>Result type of the synthetic module kind used to prove the mechanism (dash/language/module-kinds-by-plugins).</summary>
type GizmoSpec = { Id: string; Words: string list }

type OtherResult = { Count: int }

[<Xunit.Collection("GridDefault")>]
module ModuleKindPluginTests =

    let private gizmoKind : UnitKind<GizmoSpec> =
        { KindKeyword = "gizmo"
          ImportKeyword = Some "gizmos"
          Role = UnitCompileRole.Declaration
          Project = fun env -> { Id = env.Id; Words = env.View.Properties |> Seq.map (fun p -> p.Key) |> List.ofSeq }
          Vocabulary = [ "wobble", "Wobble amount"; "spin", "Spin direction" ] }

    let private gizmoKey = lazy (UnitProjector.declare gizmoKind)

    let private withDir (body: string -> unit) =
        let dir = Path.Combine(Path.GetTempPath(), "module-kinds-" + Guid.NewGuid().ToString("N"))
        Directory.CreateDirectory dir |> ignore
        try
            body dir
        finally
            try Directory.Delete(dir, true) with _ -> ()

    let private resolve (dir: string) (header: string) =
        let reader = ParserUtilities.createReader (header + "\nruntime\n")
        let parsed = ModuleHeaderParser.parse reader
        let includes = ModuleImportState()
        ModuleImportResolver.applyHeaderImports parsed (Some dir) DocumentModuleKind.Dashboard includes (ResizeArray())
        includes

    [<Fact>]
    let ``a declared kind is imported and its typed result is delivered`` () =
        let key = gizmoKey.Force()
        withDir (fun dir ->
            File.WriteAllText(Path.Combine(dir, "g.ds"), "module gizmo g1\nnamespace Test.Gizmos\n\nwobble = 3\nspin = left\n")
            let includes = resolve dir "namespace Test.App\nimport gizmos from Test.Gizmos"
            let units = includes.TryGetUnits key
            Assert.True(units.ContainsKey "g1")
            Assert.Equal<string list>([ "wobble"; "spin" ], units.["g1"].Words))

    [<Fact>]
    let ``a duplicate import of a declared kind is rejected like a core kind`` () =
        gizmoKey.Force() |> ignore
        withDir (fun dir ->
            File.WriteAllText(Path.Combine(dir, "g.ds"), "module gizmo g1\nnamespace Test.Gizmos\n\nwobble = 3\n")
            Assert.Throws<DashSpecParseException>(fun () ->
                resolve dir "namespace Test.App\nimport gizmos from Test.Gizmos\nimport gizmos from Test.Gizmos" |> ignore)
            |> ignore)

    [<Fact>]
    let ``an undeclared import keyword is an error`` () =
        gizmoKey.Force() |> ignore
        withDir (fun dir ->
            Assert.Throws<DashSpecParseException>(fun () ->
                resolve dir "namespace Test.App\nimport widgets from Test.Widgets" |> ignore)
            |> ignore)

    [<Fact>]
    let ``the vocabulary of a declared kind reaches the grammar graph`` () =
        gizmoKey.Force() |> ignore
        let starters = DashSpecGrammarGraph.containerStarters (GrammarScope.Module(DashSpecModuleKind.Custom "gizmo"))
        let words =
            starters
            |> List.choose (function
                | GrammarExpectation.Keyword(word, _) -> Some word
                | _ -> None)
        Assert.Contains("wobble", words)
        Assert.Contains("spin", words)

    [<Fact>]
    let ``declaring a keyword again with another result type is an error`` () =
        gizmoKey.Force() |> ignore
        let clash : UnitKind<OtherResult> =
            { KindKeyword = "gizmo"
              ImportKeyword = Some "gizmos"
              Role = UnitCompileRole.Declaration
              Project = fun _ -> { Count = 0 }
              Vocabulary = [] }
        Assert.Throws<InvalidOperationException>(fun () -> UnitProjector.declare clash |> ignore) |> ignore

    [<Fact>]
    let ``commands goes through the same path as a declared kind`` () =
        withDir (fun dir ->
            File.WriteAllText(
                Path.Combine(dir, "c.ds"),
                "module commands cmds\nnamespace Test.Commands\n\n| alias | target     |\n| date  | usage_date |\n")
            let includes = resolve dir "namespace Test.App\nimport commands from Test.Commands"
            let units = includes.TryGetUnits (DashSpec.Modeling.Parse.Toolbar.CommandAliasesParser.unitKey ())
            Assert.Equal("usage_date", units.["cmds"].["date"]))

    [<Fact>]
    let ``no stage compares a module kind with a name literal`` () =
        let root = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "src"))
        let offenders =
            Directory.EnumerateFiles(root, "*.fs", SearchOption.AllDirectories)
            |> Seq.filter (fun p -> not (p.Contains "\\obj\\" || p.Contains "\\bin\\" || p.Contains "/obj/" || p.Contains "/bin/"))
            |> Seq.filter (fun p ->
                let text = File.ReadAllText p
                text.Contains "DashSpecModuleKind.Custom \"" || text.Contains "ImportKind.Commands")
            |> Seq.map Path.GetFileName
            |> List.ofSeq
        Assert.True(List.isEmpty offenders, "name-specific module kind handling in: " + String.Join(", ", offenders))

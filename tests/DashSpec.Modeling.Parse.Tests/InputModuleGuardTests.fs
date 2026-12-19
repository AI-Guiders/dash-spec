namespace DashSpec.Modeling.Parse.Tests

open System
open Xunit
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse
open DashSpec.Modeling.Parse.Diagram
open DashSpec.Modeling.Parse.Document

/// <summary>plugins/input/input-module: a diagram kind whose family writes to a data sink lives only in a built-in module.</summary>
[<Xunit.Collection("GridDefault")>]
module InputModuleGuardTests =

    // A family that writes, with one diagram kind over it — declared the way the Input plugin declares `form`.
    let private declareWritingKind () =
        DataFamilyRegistry.declare
            { Id = "test_form"; Properties = []; FullWidth = false; InputOnly = true }

        DiagramKindRegistry.register
            { Id = "test_form"
              DataFamily = "test_form"
              Properties = []
              RequiredRoles = []
              SupportsTopLimit = false
              AllowExtensionProperties = true }

    let private trustedScreen : UnitKind<string> =
        { KindKeyword = "trusted_screen"
          ImportKeyword = None
          Role = UnitCompileRole.Consumer
          Shape = UnitShape.Section
          TrustedOnly = true
          Project = fun env -> env.Id
          Vocabulary = [] }

    let private compile word body =
        DashboardComposer.parse (sprintf "module %s demo\n%s\nend %s\n" word body word) None DashSpecParseOptions.defaultOptions

    let private card kind bindings =
        [ "report \"Form\""
          "  type R"
          "    date d"
          "    string a"
          "    decimal v"
          "  end type"
          "  card settings_form as \"C\""
          sprintf "    diagram %s" kind
          yield! bindings
          sprintf "    end %s" kind
          "    data flow { src [rows] -> [rows] __diagram__ }"
          "  end card"
          "end report" ]
        |> String.concat "\n"

    let private formCard = card "test_form" []

    let private heatmapCard =
        card "heatmap" [ "      x = d"; "      y = a"; "      value = v" ]

    [<Fact>]
    let ``a kind that writes is rejected in an ordinary report with the card and the kind`` () =
        declareWritingKind ()

        let ex = Assert.Throws<DashSpecParseException>(fun () -> compile "dashboard" formCard |> ignore)

        Assert.Contains("settings_form", ex.Message)
        Assert.Contains("test_form", ex.Message)

    [<Fact>]
    let ``a kind that writes is accepted in a trusted module`` () =
        declareWritingKind ()
        UnitProjector.declare trustedScreen |> ignore

        let document = compile "trusted_screen" formCard

        Assert.Equal(1, document.Cards.Count)

    [<Fact>]
    let ``a kind that only reads is still accepted in an ordinary report`` () =
        declareWritingKind ()

        let document = compile "dashboard" heatmapCard

        Assert.Equal(1, document.Cards.Count)

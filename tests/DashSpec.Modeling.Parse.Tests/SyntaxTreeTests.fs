namespace DashSpec.Modeling.Parse.Tests

open Xunit
open DashSpec.Modeling.Parse.Syntax

module SyntaxTreeTests =

    let private nestedSectionText =
        "        section analytics as \"Analytics\" dashspec \"demo-analytics.ds\"\n            section detail as \"Detail\"\n                cards\n                    events_detail\n"

    [<Fact>]
    let ``parse builds nested block nodes`` () =
        let tree = SyntaxTree.parse nestedSectionText
        let blocks =
            DashSpecAst.descendants tree.Root
            |> Seq.filter (function DashSpecAstNode.BlockDeclaration _ -> true | _ -> false)
            |> Seq.toArray

        Assert.True(blocks.Length >= 2)
        Assert.Contains(blocks, fun node ->
            match node with
            | DashSpecAstNode.BlockDeclaration { Opener = DashSpecBlockOpener.Named(DashSpecBlockKeyword.Section, "detail") } -> true
            | _ -> false)

    [<Fact>]
    let ``parse builds card reference inside cards block`` () =
        let tree = SyntaxTree.parse nestedSectionText

        Assert.Contains(
            DashSpecAst.descendants tree.Root,
            fun node ->
                match node with
                | DashSpecAstNode.CardReference { CardId = "events_detail" } -> true
                | _ -> false)

    [<Fact>]
    let ``findNodeAt resolves nested section line`` () =
        let tree = SyntaxTree.parse nestedSectionText
        let offset = tree.Text.IndexOf("section detail")
        Assert.True(offset >= 0)

        match SyntaxTree.findNodeAt tree offset with
        | Some(DashSpecAstNode.BlockDeclaration block) ->
            Assert.Equal(DashSpecBlockKeyword.Section, match block.Opener with | DashSpecBlockOpener.Named(k, _) -> k | _ -> failwith "expected named section")
            Assert.True(block.Tokens |> Array.exists (fun token -> token.Text = "section"))
        | _ -> Assert.Fail("expected block node at nested section offset")

    [<Fact>]
    let ``classified spans match classifier projection`` () =
        let text = "// comment\nmodule dashboard demo\nend dashboard\n"
        let fromTree = text |> SyntaxTree.parse |> SyntaxTree.classifiedSpans
        let fromClassifier = DashSpecSyntaxClassifier.classify text
        Assert.Equal<string>(fromClassifier |> Seq.map (fun s -> $"{s.Start}:{s.Length}:{s.Kind}"), fromTree |> Seq.map (fun s -> $"{s.Start}:{s.Length}:{s.Kind}"))

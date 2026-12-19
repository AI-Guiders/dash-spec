namespace DashSpec.CodeCenter

open AIGuiders.Platform.Modeling.CodeCenter
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse.Diagram
open DashSpec.Modeling.Parse.Syntax

/// CodeCenter completion provider backed directly by <see cref="DashSpecGrammarGraph"/> (language/syntax/declarative-syntax-grammar-graph).
module DashSpecCompletion =

    let private mapExpectation (exp: GrammarExpectation) : CompletionItem list =
        match exp with
        | GrammarExpectation.Keyword(word, _) ->
            [ { Label = word; Kind = "keyword"; Edit = None } ]
        | GrammarExpectation.PropertyKey(spec, _) ->
            [ { Label = spec.Name; Kind = "property"; Edit = None } ]
        | GrammarExpectation.ClosingKeyword word ->
            [ { Label = "end"; Kind = "keyword"; Edit = None }
              { Label = word; Kind = "keyword"; Edit = None } ]
        | GrammarExpectation.UnitKindKeyword ->
            ImportKindRegistry.allEntries ()
            |> Array.map (fun e -> { Label = e.UnitKeyword; Kind = "keyword"; Edit = None })
            |> Array.toList
        | GrammarExpectation.ImportKindKeyword ->
            ImportKindRegistry.allDefinitions ()
            |> Array.map (fun d -> { Label = d.Keyword; Kind = "keyword"; Edit = None })
            |> Array.toList
        | GrammarExpectation.TransformPluginId ->
            TransformDeclarations.registered ()
            |> List.map (fun t -> { Label = t.Id; Kind = "transform"; Edit = None })
        | GrammarExpectation.DiagramKindId ->
            DiagramKindRegistry.knownKinds ()
            |> List.map (fun k -> { Label = k; Kind = "diagram"; Edit = None })
        | GrammarExpectation.ValueDomain(_, values) ->
            values |> List.map (fun v -> { Label = v; Kind = "literal"; Edit = None })
        | GrammarExpectation.SymbolRef _ ->
            []

    let getCompletions (snapshot: DocumentSnapshot) (anchor: SessionAnchor) : CompletionItem list =
        let tree = SyntaxTree.parse snapshot.Text
        let query = DashSpecGrammarGraph.expectedAt tree anchor.Offset
        query.Expectations
        |> List.collect mapExpectation
        |> List.filter (fun item ->
            System.String.IsNullOrEmpty query.Prefix
            || item.Label.StartsWith(query.Prefix, System.StringComparison.OrdinalIgnoreCase))

    let getStructuralCompletions (snapshot: DocumentSnapshot) (anchor: SessionAnchor) : StructuralCompletionItem list =
        match DocumentGraph.findNodeAt snapshot anchor.Offset with
        | None -> []
        | Some node ->
            let tree = SyntaxTree.parse snapshot.Text
            let query = DashSpecGrammarGraph.expectedAt tree anchor.Offset
            query.Expectations
            |> List.choose (function
                | GrammarExpectation.Keyword(word, detail) ->
                    Some
                        { Label = word
                          Description = detail
                          Edit = InsertBlock(node.Id, word) }
                | _ -> None)

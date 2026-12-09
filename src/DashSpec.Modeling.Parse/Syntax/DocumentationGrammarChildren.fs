namespace DashSpec.Modeling.Parse.Syntax

open System
open System.Collections.Generic

module internal DocumentationGrammarChildren =

    let targetOf (rawKind: string) (rawId: string) : LanguageObjectRef =
        LanguageObjectRef.ofKindAndId (LanguageObjectKind.ofRawKind rawKind) rawId

    /// Resolve `@text(<key>)` placeholders and `<kind>.<id>.doc` / `<id>.doc` overrides from `module texts`.
    let resolveLocalizedMarkdown
        (tryResolveText: string -> string option)
        (kind: string)
        (symbolId: string)
        (parentId: string option)
        (rawMarkdown: string)
        : string =
        let candidates =
            [ match parentId with
              | Some p when not (String.IsNullOrWhiteSpace p) ->
                  yield $"{kind}.{p}.{symbolId}.doc"
                  yield $"{p}.{symbolId}.doc"
              | _ -> ()
              yield $"{kind}.{symbolId}.doc"
              yield $"rule.{symbolId}"
              yield $"{symbolId}.doc" ]

        let baseText =
            candidates
            |> List.tryPick tryResolveText
            |> Option.defaultValue rawMarkdown

        DashSpec.Modeling.Parse.Lexing.DashSpecLexer.substituteTextPlaceholders tryResolveText baseText

    /// Extract grammar starter keywords, blocks, and property schemas for a given <c>module &lt;unit&gt;</c>
    /// directly from <see cref="DashSpecGrammarGraph"/>.
    let buildUnitGrammarChildren
        (unitKeyword: string)
        (ns: string option)
        (sourcePath: string option)
        (line: int)
        : DashSpecSymbolDoc[] =
        let modKind = DashSpecModuleKind.ofKeyword unitKeyword false
        let expectations =
            DashSpecGrammarGraph.containerStarters (GrammarScope.Module modKind)
        let items = ResizeArray<DashSpecSymbolDoc>()
        let seen = HashSet<string>(StringComparer.OrdinalIgnoreCase)

        let addGrammarChild (kind: string) (id: string) (sigText: string) (desc: string) (subChildren: DashSpecSymbolDoc[]) =
            let dedupKey = $"{kind}:{id}"
            if seen.Add dedupKey then
                items.Add
                    { Target = targetOf kind id
                      Title = None
                      Namespace = ns
                      Signature = sigText
                      Markdown = desc
                      RenderedHtml = DocMarkupBridge.compile desc
                      SourcePath = sourcePath
                      Line = line
                      Tags = [||]
                      ReferencedSymbols = [||]
                      Children = subChildren }

        for exp in expectations do
            match exp with
            | GrammarExpectation.Keyword(word, detail) ->
                let blockSubChildren =
                    match DashSpecBlockKeyword.tryOfName word with
                    | Some bkw ->
                        let blockScope =
                            GrammarScope.Block(
                                bkw,
                                None,
                                GrammarScope.Module modKind)
                        DashSpecGrammarGraph.containerStarters blockScope
                        |> List.choose (function
                            | GrammarExpectation.Keyword(bw, bd) ->
                                Some
                                    { Target = targetOf "clause" bw
                                      Title = None
                                      Namespace = ns
                                      Signature = bw
                                      Markdown = bd
                                      RenderedHtml = DocMarkupBridge.compile bd
                                      SourcePath = sourcePath
                                      Line = line
                                      Tags = [||]
                                      ReferencedSymbols = [||]
                                      Children = [||] }
                            | GrammarExpectation.PropertyKey(spec, ctx) ->
                                let propMd = $"Свойство блока `{ctx}`."
                                Some
                                    { Target = targetOf "property" spec.Name
                                      Title = None
                                      Namespace = ns
                                      Signature = $"{spec.Name} = <{spec.ValueType}>"
                                      Markdown = propMd
                                      RenderedHtml = DocMarkupBridge.compile propMd
                                      SourcePath = sourcePath
                                      Line = line
                                      Tags = [||]
                                      ReferencedSymbols = [||]
                                      Children = [||] }
                            | _ -> None)
                        |> List.distinctBy (fun c -> c.Id.ToLowerInvariant())
                        |> List.toArray
                    | None -> [||]

                let isBlock = blockSubChildren.Length > 0 || DashSpecBlockKeyword.isNamedBlockKeyword word
                let childKind = if isBlock then "block" else "clause"
                let sigText =
                    if DashSpecBlockKeyword.isNamedBlockKeyword word then
                        $"{word} <id> … end {word}"
                    elif isBlock then
                        $"{word} … end {word}"
                    else
                        detail
                addGrammarChild childKind word sigText detail blockSubChildren
            | GrammarExpectation.PropertyKey(spec, ctx) ->
                let domainStr =
                    DashSpecGrammarGraph.propertyValueDomain spec.Name
                    |> List.tryPick (function
                        | GrammarExpectation.ValueDomain(_, vals) ->
                            Some(String.Join(" | ", vals))
                        | _ -> None)
                    |> Option.defaultValue $"{spec.ValueType}"
                addGrammarChild
                    "property"
                    spec.Name
                    $"{spec.Name} = {domainStr}"
                    $"Допустимое свойство модуля `{ctx}`."
                    [||]
            | GrammarExpectation.DiagramKindId ->
                addGrammarChild
                    "block"
                    "<diagram_kind>"
                    "line | area | bar | donut | pie | heatmap | histogram | scatter | treemap | windrose | box | gauge | gantt | number | table"
                    "Блок визуализации диаграммы (`<kind> … end <kind>`)."
                    [||]
            | _ -> ()

        items.ToArray()

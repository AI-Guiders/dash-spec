namespace DashSpec.Modeling.Parse.Syntax

open System
open System.Collections.Generic
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse

/// <summary>
/// Compile-time bridge for documentation markup notations (Markdown, LaTeX math, fenced blocks — DASHSPEC-ADR-0143).
/// Allows the outer execution layer (<c>DashSpec.Execution.Core</c> / markup plugins) to register a rich
/// markup compiler (Markdig + KaTeX + DashSpecSyntaxClassifier) without adding external dependencies to <c>DashSpec.Modeling.Parse</c>.
/// </summary>
module DocMarkupBridge =

    type ExternalCompilerDelegate = delegate of string -> string

    let mutable private externalCompiler: ExternalCompilerDelegate option = None

    /// Register the external Markdown + LaTeX + fenced-block HTML compiler.
    let registerExternalCompiler (compiler: ExternalCompilerDelegate) =
        externalCompiler <- Some compiler

    let private fallbackCompile (markdown: string) : string =
        if String.IsNullOrWhiteSpace markdown then
            ""
        else
            $"<p>{System.Net.WebUtility.HtmlEncode markdown}</p>"

    /// Compile raw Markdown/LaTeX/fenced-block documentation text into rendered HTML.
    let compile (markdown: string) : string =
        if String.IsNullOrWhiteSpace markdown then
            ""
        else
            match externalCompiler with
            | Some compiler -> compiler.Invoke markdown
            | None -> fallbackCompile markdown

/// <summary>
/// Typed key-value facet attached to a <see cref="DashSpecSymbolDoc"/> for Doxygen query/filtering/grouping
/// (e.g., <c>role = declaration</c>, <c>locality = database</c>, <c>severity = error</c>, <c>type_effect = projection</c>).
/// </summary>
[<CLIMutable>]
type DashSpecSymbolTag =
    { TagKey: string
      TagValue: string }

/// <summary>
/// Typed documentation node extracted from <c>///</c> doc comments, AST structure, and <see cref="DashSpecGrammarGraph"/>
/// during compilation (DASHSPEC-ADR-0138 / DASHSPEC-ADR-0142 / DASHSPEC-ADR-0143).
/// </summary>
[<CLIMutable>]
type DashSpecSymbolDoc =
    { Target: LanguageObjectRef
      Title: string option
      Namespace: string option
      Signature: string
      Markdown: string
      RenderedHtml: string
      SourcePath: string option
      Line: int
      Tags: DashSpecSymbolTag[]
      ReferencedSymbols: LanguageObjectRef[]
      Children: DashSpecSymbolDoc[] }

    member this.ObjectKind : LanguageObjectKind option =
        this.Target.Kind

    member this.Kind : string =
        match this.Target.Kind with
        | Some k -> LanguageObjectKind.toKeyword k
        | None -> ""

    member this.Id : string =
        this.Target.Path.Text

module DashSpecSymbolDoc =

    let tryGetTag (key: string) (doc: DashSpecSymbolDoc) : string option =
        doc.Tags
        |> Array.tryPick (fun t ->
            if String.Equals(t.TagKey, key, StringComparison.OrdinalIgnoreCase) then
                Some t.TagValue
            else
                None)

module DashSpecDocumentationExtractor =

    let private lineOfOffset (text: string) (offset: int) : int =
        TextSpan.lineOfOffset text offset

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

    let private nodeDoc (docs: IReadOnlyDictionary<AIGuiders.Platform.Modeling.Core.Identity.NodeId, string>) (nodeId: AIGuiders.Platform.Modeling.Core.Identity.NodeId) =
        match docs.TryGetValue nodeId with
        | true, md -> md
        | false, _ -> ""

    let private formatDashType (dt: DashType) =
        match dt with
        | DashType.Primitive p -> DashPrimitive.toString p
        | DashType.Named name -> name
        | DashType.FixedArray(el, len) -> $"{DashPrimitive.toString el}[{len}]"

    let private targetOf (rawKind: string) (rawId: string) : LanguageObjectRef =
        LanguageObjectRef.ofKindAndId (LanguageObjectKind.ofRawKind rawKind) rawId

    let private collectPropertyRefs (v: PropertyValueSyntax) : LanguageObjectRef[] =
        match v with
        | PropertyValueSyntax.Member d -> [| LanguageObjectRef.ofDotSyntax d |]
        | PropertyValueSyntax.Aliased(inner, _) ->
            match inner with
            | PropertyValueSyntax.Member d -> [| LanguageObjectRef.ofDotSyntax d |]
            | _ -> [||]
        | _ -> [||]

    let private collectBlockRefs (members: DashSpecAstNode[]) (typeAnnotation: string option) : LanguageObjectRef[] =
        let refs = ResizeArray<LanguageObjectRef>()
        match typeAnnotation with
        | Some t when not (String.IsNullOrWhiteSpace t) -> refs.Add(LanguageObjectRef.parse t)
        | _ -> ()
        for m in members do
            match m with
            | DashSpecAstNode.ClauseDeclaration c ->
                match c.Kind with
                | ClauseKind.UsePresetClause target -> refs.Add(LanguageObjectRef.parse target)
                | ClauseKind.UseClause(_, target) -> refs.Add(LanguageObjectRef.parse target)
                | ClauseKind.DirectiveClause("rows", args) when args.Length > 0 -> refs.Add(LanguageObjectRef.parse args.[0])
                | _ -> ()
            | DashSpecAstNode.PropertyAssignment p ->
                for r in collectPropertyRefs p.Value do
                    refs.Add r
            | DashSpecAstNode.BlockDeclaration b ->
                match b.Opener with
                | DashSpecBlockOpener.Named(DashSpecBlockKeyword.Transform, pluginId) -> refs.Add(LanguageObjectRef.parse pluginId)
                | _ -> ()
            | _ -> ()
        refs |> Seq.distinct |> Seq.toArray

    let private collectPropertyTags (members: DashSpecAstNode[]) : DashSpecSymbolTag[] =
        let tags = ResizeArray<DashSpecSymbolTag>()
        for m in members do
            match m with
            | DashSpecAstNode.PropertyAssignment p ->
                let k = p.Key.Trim().ToLowerInvariant()
                match k with
                | "kind"
                | "target"
                | "locality"
                | "type_effect"
                | "requires_block"
                | "scope"
                | "language"
                | "role"
                | "severity"
                | "scroll" ->
                    tags.Add({ TagKey = k; TagValue = p.Value.Text.Trim() })
                | _ -> ()
            | DashSpecAstNode.ClauseDeclaration c ->
                match c.Kind with
                | ClauseKind.DirectiveClause("scope", args) when args.Length > 0 ->
                    tags.Add({ TagKey = "scope"; TagValue = args.[0].Trim() })
                | _ -> ()
            | _ -> ()
        tags.ToArray()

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
            DashSpecGrammarGraph.containerStarters (DashSpecGrammarGraph.GrammarScope.Module modKind)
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
            | DashSpecGrammarGraph.GrammarExpectation.Keyword(word, detail) ->
                let blockSubChildren =
                    match DashSpecBlockKeyword.tryOfName word with
                    | Some bkw ->
                        let blockScope =
                            DashSpecGrammarGraph.GrammarScope.Block(
                                bkw,
                                None,
                                DashSpecGrammarGraph.GrammarScope.Module modKind)
                        DashSpecGrammarGraph.containerStarters blockScope
                        |> List.choose (function
                            | DashSpecGrammarGraph.GrammarExpectation.Keyword(bw, bd) ->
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
                            | DashSpecGrammarGraph.GrammarExpectation.PropertyKey(spec, ctx) ->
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
            | DashSpecGrammarGraph.GrammarExpectation.PropertyKey(spec, ctx) ->
                let domainStr =
                    DashSpecGrammarGraph.propertyValueDomain spec.Name
                    |> List.tryPick (function
                        | DashSpecGrammarGraph.GrammarExpectation.ValueDomain(_, vals) ->
                            Some(String.Join(" | ", vals))
                        | _ -> None)
                    |> Option.defaultValue $"{spec.ValueType}"
                addGrammarChild
                    "property"
                    spec.Name
                    $"{spec.Name} = {domainStr}"
                    $"Допустимое свойство модуля `{ctx}`."
                    [||]
            | DashSpecGrammarGraph.GrammarExpectation.DiagramKindId ->
                addGrammarChild
                    "block"
                    "<diagram_kind>"
                    "line | area | bar | donut | pie | heatmap | histogram | scatter | treemap | windrose | box | gauge | gantt | number | table"
                    "Блок визуализации диаграммы (`<kind> … end <kind>`)."
                    [||]
            | _ -> ()

        items.ToArray()

    let rec private extractBlockChildren
        (text: string)
        (sourcePath: string option)
        (ns: string option)
        (docs: IReadOnlyDictionary<AIGuiders.Platform.Modeling.Core.Identity.NodeId, string>)
        (tryResolveText: string -> string option)
        (parentKind: string)
        (parentId: string)
        (members: DashSpecAstNode[])
        : DashSpecSymbolDoc[] =
        let children = ResizeArray<DashSpecSymbolDoc>()
        for m in members do
            match m with
            | DashSpecAstNode.TypeFieldDeclaration f ->
                let optPrefix = if f.Optional then "optional " else ""
                let typeName = formatDashType f.FieldType
                let fieldRefs =
                    match f.FieldType with
                    | DashType.Named name -> [| LanguageObjectRef.parse name |]
                    | _ -> [||]
                let sigText = $"{optPrefix}{typeName} {f.FieldName}"
                let rawMd = nodeDoc docs f.Id
                let md = resolveLocalizedMarkdown tryResolveText "field" f.FieldName (Some parentId) rawMd
                children.Add
                    { Target = targetOf "field" f.FieldName
                      Title = None
                      Namespace = ns
                      Signature = sigText
                      Markdown = md
                      RenderedHtml = DocMarkupBridge.compile md
                      SourcePath = sourcePath
                      Line = lineOfOffset text f.Span.Start
                      Tags = [| { TagKey = "field_type"; TagValue = typeName } |]
                      ReferencedSymbols = fieldRefs
                      Children = [||] }
            | DashSpecAstNode.PortDeclaration p ->
                let roleStr =
                    match p.Role with
                    | PortDeclRole.PortInput -> "input"
                    | PortDeclRole.PortOutput -> "output"
                    | PortDeclRole.PortParam -> "param"
                let shapeStr =
                    match p.PortShape with
                    | Some PortShapeSyntax.Stream -> " stream"
                    | Some PortShapeSyntax.Scalar -> " scalar"
                    | None -> ""
                let typeStr = p.ValueType |> Option.map (fun t -> $": {t}") |> Option.defaultValue ""
                let portRefs = p.ValueType |> Option.map (fun t -> [| LanguageObjectRef.parse t |]) |> Option.defaultValue [||]
                let sigText = $"{roleStr}{shapeStr} {p.PortName}{typeStr}"
                let rawMd = nodeDoc docs p.Id
                let md = resolveLocalizedMarkdown tryResolveText "port" p.PortName (Some parentId) rawMd
                children.Add
                    { Target = targetOf "port" p.PortName
                      Title = None
                      Namespace = ns
                      Signature = sigText
                      Markdown = md
                      RenderedHtml = DocMarkupBridge.compile md
                      SourcePath = sourcePath
                      Line = lineOfOffset text p.Span.Start
                      Tags = [| { TagKey = "port_role"; TagValue = roleStr } |]
                      ReferencedSymbols = portRefs
                      Children = [||] }
            | DashSpecAstNode.PropertyAssignment p ->
                let rawMd = nodeDoc docs p.Id
                let isParam =
                    p.KeyTokens.Length = 2
                    && String.Equals(p.KeyTokens.[0].Text, "param", StringComparison.OrdinalIgnoreCase)
                let isTopConfig =
                    parentKind = "presentation"
                    || parentKind = "defaults"
                    || parentKind = "palette"
                    || parentKind = "transform"
                    || parentKind = "hotkeys"
                if isParam || isTopConfig || not (String.IsNullOrWhiteSpace rawMd) then
                    let propId = if isParam then p.KeyTokens.[1].Text else p.Key
                    let propKind = if isParam then "param" else "property"
                    let sigText = $"{p.Key} = {p.ValueText}"
                    let md = resolveLocalizedMarkdown tryResolveText propKind propId (Some parentId) rawMd
                    children.Add
                        { Target = targetOf propKind propId
                          Title = None
                          Namespace = ns
                          Signature = sigText
                          Markdown = md
                          RenderedHtml = DocMarkupBridge.compile md
                          SourcePath = sourcePath
                          Line = lineOfOffset text p.Span.Start
                          Tags = [||]
                          ReferencedSymbols = collectPropertyRefs p.Value
                          Children = [||] }
            | DashSpecAstNode.BlockDeclaration innerBlock ->
                match innerBlock.Opener with
                | DashSpecBlockOpener.Anonymous DashSpecBlockKeyword.Ports
                | DashSpecBlockOpener.Named(DashSpecBlockKeyword.Ports, _) ->
                    for portDoc in extractBlockChildren text sourcePath ns docs tryResolveText parentKind parentId innerBlock.Members do
                        children.Add portDoc
                | DashSpecBlockOpener.Named(kw, childId) ->
                    let childKind = DashSpecBlockKeyword.toEndName kw
                    let title = DashSpecAst.tryTitle m
                    let rawMd = nodeDoc docs innerBlock.Id
                    let md = resolveLocalizedMarkdown tryResolveText childKind childId (Some parentId) rawMd
                    let grandChildren = extractBlockChildren text sourcePath ns docs tryResolveText childKind childId innerBlock.Members
                    children.Add
                        { Target = targetOf childKind childId
                          Title = title
                          Namespace = ns
                          Signature = $"{childKind} {childId}"
                          Markdown = md
                          RenderedHtml = DocMarkupBridge.compile md
                          SourcePath = sourcePath
                          Line = lineOfOffset text innerBlock.Span.Start
                          Tags = collectPropertyTags innerBlock.Members
                          ReferencedSymbols = collectBlockRefs innerBlock.Members innerBlock.TypeAnnotation
                          Children = grandChildren }
                | DashSpecBlockOpener.Anonymous kw ->
                    let childKind = DashSpecBlockKeyword.toEndName kw
                    let rawMd = nodeDoc docs innerBlock.Id
                    let grandChildren = extractBlockChildren text sourcePath ns docs tryResolveText childKind childKind innerBlock.Members
                    if not (String.IsNullOrWhiteSpace rawMd) || grandChildren.Length > 0 then
                        children.Add
                            { Target = targetOf childKind childKind
                              Title = None
                              Namespace = ns
                              Signature = childKind
                              Markdown = rawMd
                              RenderedHtml = DocMarkupBridge.compile rawMd
                              SourcePath = sourcePath
                              Line = lineOfOffset text innerBlock.Span.Start
                              Tags = collectPropertyTags innerBlock.Members
                              ReferencedSymbols = collectBlockRefs innerBlock.Members innerBlock.TypeAnnotation
                              Children = grandChildren }
            | DashSpecAstNode.TableRowDeclaration row ->
                let rawMd = nodeDoc docs row.Id
                match row.Kind with
                | TableRowKind.Header _
                | TableRowKind.Separator -> ()
                | _ when row.Cells.Length > 0 && (not (String.IsNullOrWhiteSpace rawMd) || parentKind = "registry" || parentKind = "hotkeys") ->
                    let rowId = row.Cells.[0].Trim()
                    let rowLine = lineOfOffset text row.Span.Start
                    if parentKind = "registry" && String.Equals(parentId, "units", StringComparison.OrdinalIgnoreCase) && row.Cells.Length >= 3 then
                        let importAs = row.Cells.[1].Trim()
                        let role = row.Cells.[2].Trim().ToLowerInvariant()
                        let importSig =
                            if importAs = "-" || String.IsNullOrWhiteSpace importAs then
                                $"module {rowId} <id> (root entry unit)"
                            else
                                $"module {rowId} <id>  |  import {importAs} from <Namespace>"
                        let md = resolveLocalizedMarkdown tryResolveText "unit" rowId (Some parentId) rawMd
                        let grammarChildren = buildUnitGrammarChildren rowId ns sourcePath rowLine
                        children.Add
                            { Target = targetOf "unit" rowId
                              Title = Some $"module {rowId} ({role})"
                              Namespace = ns
                              Signature = importSig
                              Markdown = md
                              RenderedHtml = DocMarkupBridge.compile md
                              SourcePath = sourcePath
                              Line = rowLine
                              Tags =
                                  [| { TagKey = "role"; TagValue = role }
                                     { TagKey = "import_as"; TagValue = importAs } |]
                              ReferencedSymbols = [||]
                              Children = grammarChildren }
                    elif parentKind = "registry" && String.Equals(parentId, "rules", StringComparison.OrdinalIgnoreCase) && row.Cells.Length >= 2 then
                        let severity = row.Cells.[1].Trim().ToLowerInvariant()
                        let md = resolveLocalizedMarkdown tryResolveText "rule" rowId (Some parentId) rawMd
                        children.Add
                            { Target = targetOf "rule" rowId
                              Title = Some $"[{severity.ToUpperInvariant()}] {rowId}"
                              Namespace = ns
                              Signature = $"rule {rowId} (severity = {severity})"
                              Markdown = md
                              RenderedHtml = DocMarkupBridge.compile md
                              SourcePath = sourcePath
                              Line = rowLine
                              Tags = [| { TagKey = "severity"; TagValue = severity } |]
                              ReferencedSymbols = [||]
                              Children = [||] }
                    elif parentKind = "registry" && String.Equals(parentId, "operators", StringComparison.OrdinalIgnoreCase) && row.Cells.Length >= 5 then
                        let syntax = row.Cells.[1].Trim()
                        let composition = row.Cells.[2].Trim()
                        let opKind = row.Cells.[3].Trim().ToLowerInvariant()
                        let scopes = row.Cells.[4].Trim()
                        let md = resolveLocalizedMarkdown tryResolveText "operator" rowId (Some parentId) rawMd
                        children.Add
                            { Target = targetOf "operator" rowId
                              Title = Some $"operator {syntax} ({rowId})"
                              Namespace = ns
                              Signature = $"{syntax}  ≡  {composition}  [{opKind}, scopes: {scopes}]"
                              Markdown = md
                              RenderedHtml = DocMarkupBridge.compile md
                              SourcePath = sourcePath
                              Line = rowLine
                              Tags =
                                  [| { TagKey = "kind"; TagValue = opKind }
                                     { TagKey = "syntax"; TagValue = syntax }
                                     { TagKey = "composition"; TagValue = composition }
                                     { TagKey = "scopes"; TagValue = scopes } |]
                              ReferencedSymbols = [||]
                              Children = [||] }
                    elif parentKind = "registry" && String.Equals(parentId, "subgrammars", StringComparison.OrdinalIgnoreCase) && row.Cells.Length >= 5 then
                        let subKind = row.Cells.[1].Trim().ToLowerInvariant()
                        let ops = row.Cells.[2].Trim()
                        let scopes = row.Cells.[3].Trim()
                        let astNode = row.Cells.[4].Trim()
                        let md = resolveLocalizedMarkdown tryResolveText "subgrammar" rowId (Some parentId) rawMd
                        children.Add
                            { Target = targetOf "subgrammar" rowId
                              Title = Some $"subgrammar {rowId} ({subKind})"
                              Namespace = ns
                              Signature = $"subgrammar {rowId} → {astNode}  [operators: {ops} | scopes: {scopes}]"
                              Markdown = md
                              RenderedHtml = DocMarkupBridge.compile md
                              SourcePath = sourcePath
                              Line = rowLine
                              Tags =
                                  [| { TagKey = "kind"; TagValue = subKind }
                                     { TagKey = "operators"; TagValue = ops }
                                     { TagKey = "scopes"; TagValue = scopes }
                                     { TagKey = "ast_node"; TagValue = astNode } |]
                              ReferencedSymbols = [||]
                              Children = [||] }
                    elif parentKind = "hotkeys" && row.Cells.Length >= 4 then
                        let gesture = row.Cells.[1].Trim()
                        let scope = row.Cells.[2].Trim().ToLowerInvariant()
                        let action = row.Cells.[3].Trim()
                        let md = resolveLocalizedMarkdown tryResolveText "hotkey" rowId (Some parentId) rawMd
                        children.Add
                            { Target = targetOf "hotkey" rowId
                              Title = Some $"{gesture} → {action}"
                              Namespace = ns
                              Signature = $"hotkey {rowId}: {gesture} (scope = {scope}, action = {action})"
                              Markdown = md
                              RenderedHtml = DocMarkupBridge.compile md
                              SourcePath = sourcePath
                              Line = rowLine
                              Tags =
                                  [| { TagKey = "gesture"; TagValue = gesture }
                                     { TagKey = "scope"; TagValue = scope }
                                     { TagKey = "action"; TagValue = action } |]
                              ReferencedSymbols = [||]
                              Children = [||] }
                    else
                        let sigText = "| " + String.Join(" | ", row.Cells) + " |"
                        let md = resolveLocalizedMarkdown tryResolveText parentKind rowId (Some parentId) rawMd
                        children.Add
                            { Target = targetOf "row" rowId
                              Title = if row.Cells.Length > 1 then Some(row.Cells.[1].Trim()) else None
                              Namespace = ns
                              Signature = sigText
                              Markdown = md
                              RenderedHtml = DocMarkupBridge.compile md
                              SourcePath = sourcePath
                              Line = rowLine
                              Tags = [||]
                              ReferencedSymbols = [||]
                              Children = [||] }
                | _ -> ()
            | _ -> ()
        children.ToArray()

    /// Extract structured <see cref="DashSpecSymbolDoc"/> tree from a parsed <see cref="ParseTree"/>.
    let extractFromTree
        (sourcePath: string option)
        (tryResolveText: string -> string option)
        (tree: ParseTree)
        : DashSpecSymbolDoc[] =
        let docs = DashSpecAst.collectLeadingDocs tree.Root
        let results = ResizeArray<DashSpecSymbolDoc>()

        for topNode in DashSpecAst.members tree.Root do
            match topNode with
            | DashSpecAstNode.ModuleDeclaration m ->
                let unitKind, unitId =
                    match m.Directive with
                    | DashSpecModuleDirective.Dashboard id -> "dashboard", id
                    | DashSpecModuleDirective.Tab id -> "section", id
                    | DashSpecModuleDirective.Module(k, id) -> DashSpecModuleKind.toKeyword k, id

                let ns =
                    m.Members
                    |> Array.tryPick (function
                        | DashSpecAstNode.ClauseDeclaration { Kind = ClauseKind.NamespaceClause n } -> Some n
                        | _ -> None)

                let rawModuleMd = nodeDoc docs m.Id
                let moduleMd = resolveLocalizedMarkdown tryResolveText unitKind unitId None rawModuleMd

                let rec collectNamedBlocks (nodes: DashSpecAstNode[]) (acc: ResizeArray<DashSpecSymbolDoc>) =
                    for node in nodes do
                        match node with
                        | DashSpecAstNode.BlockDeclaration b ->
                            match b.Opener with
                            | DashSpecBlockOpener.Named(kw, blockId) ->
                                let bKind = DashSpecBlockKeyword.toEndName kw
                                let bTitle = DashSpecAst.tryTitle node
                                let rawBMd = nodeDoc docs b.Id
                                let bMd = resolveLocalizedMarkdown tryResolveText bKind blockId (Some unitId) rawBMd
                                let bChildren = extractBlockChildren tree.Text sourcePath ns docs tryResolveText bKind blockId b.Members
                                let sigText =
                                    match bTitle with
                                    | Some t -> $"{bKind} {blockId} as \"{t}\""
                                    | None -> $"{bKind} {blockId}"
                                acc.Add
                                    { Target = targetOf bKind blockId
                                      Title = bTitle
                                      Namespace = ns
                                      Signature = sigText
                                      Markdown = bMd
                                      RenderedHtml = DocMarkupBridge.compile bMd
                                      SourcePath = sourcePath
                                      Line = lineOfOffset tree.Text b.Span.Start
                                      Tags = collectPropertyTags b.Members
                                      ReferencedSymbols = collectBlockRefs b.Members b.TypeAnnotation
                                      Children = bChildren }
                            | DashSpecBlockOpener.Anonymous kw ->
                                let bKind = DashSpecBlockKeyword.toEndName kw
                                // Traverse inside `report`, `connect`, etc. to find cards/filters/pages
                                if kw = DashSpecBlockKeyword.Report || kw = DashSpecBlockKeyword.Connect then
                                    collectNamedBlocks b.Members acc
                                else
                                    let rawBMd = nodeDoc docs b.Id
                                    let bChildren = extractBlockChildren tree.Text sourcePath ns docs tryResolveText bKind bKind b.Members
                                    if not (String.IsNullOrWhiteSpace rawBMd) || bChildren.Length > 0 then
                                        acc.Add
                                            { Target = targetOf bKind bKind
                                              Title = None
                                              Namespace = ns
                                              Signature = bKind
                                              Markdown = rawBMd
                                              RenderedHtml = DocMarkupBridge.compile rawBMd
                                              SourcePath = sourcePath
                                              Line = lineOfOffset tree.Text b.Span.Start
                                              Tags = collectPropertyTags b.Members
                                              ReferencedSymbols = collectBlockRefs b.Members b.TypeAnnotation
                                              Children = bChildren }
                        | _ -> ()

                let moduleChildren = ResizeArray<DashSpecSymbolDoc>()
                collectNamedBlocks m.Members moduleChildren
                for directChild in extractBlockChildren tree.Text sourcePath ns docs tryResolveText unitKind unitId m.Members do
                    if not (moduleChildren |> Seq.exists (fun c -> c.Target = directChild.Target)) then
                        moduleChildren.Add directChild

                let moduleTitle =
                    m.Members
                    |> Array.tryPick (function
                        | DashSpecAstNode.BlockDeclaration b when b.Opener = DashSpecBlockOpener.Anonymous DashSpecBlockKeyword.Report ->
                            DashSpecAst.tryTitle (DashSpecAstNode.BlockDeclaration b)
                        | _ -> None)

                let moduleTags = collectPropertyTags m.Members
                let sigSuffix =
                    let tagParts =
                        moduleTags
                        |> Array.choose (fun t ->
                            if t.TagKey = "locality" || t.TagKey = "type_effect" then
                                Some $"{t.TagKey} = {t.TagValue}"
                            else
                                None)
                    if tagParts.Length > 0 then
                        " [" + String.Join(", ", tagParts) + "]"
                    else
                        ""

                results.Add
                    { Target = targetOf $"module {unitKind}" unitId
                      Title = moduleTitle
                      Namespace = ns
                      Signature =
                          match ns with
                          | Some n -> $"module {unitKind} {unitId} (namespace {n}){sigSuffix}"
                          | None -> $"module {unitKind} {unitId}{sigSuffix}"
                      Markdown = moduleMd
                      RenderedHtml = DocMarkupBridge.compile moduleMd
                      SourcePath = sourcePath
                      Line = lineOfOffset tree.Text m.Span.Start
                      Tags = moduleTags
                      ReferencedSymbols = collectBlockRefs m.Members None
                      Children = moduleChildren.ToArray() }
            | _ -> ()

        results.ToArray()

    /// Extract structured <see cref="DashSpecSymbolDoc"/> tree from raw `.ds` text.
    let extractFromText
        (sourcePath: string option)
        (tryResolveText: string -> string option)
        (text: string)
        : DashSpecSymbolDoc[] =
        if String.IsNullOrWhiteSpace text then
            [||]
        else
            let tree = SyntaxTree.parse text
            extractFromTree sourcePath tryResolveText tree

    /// Flatten a <see cref="DashSpecSymbolDoc"/> hierarchy into a typed symbol dictionary indexed by <see cref="LanguageObjectRef"/> (ADR-0142).
    let indexBySymbol (docs: DashSpecSymbolDoc seq) : IReadOnlyDictionary<LanguageObjectRef, DashSpecSymbolDoc> =
        let map = Dictionary<LanguageObjectRef, DashSpecSymbolDoc>()
        let rec visit (d: DashSpecSymbolDoc) =
            let isNavigable =
                d.ObjectKind
                |> Option.map LanguageObjectKind.isNavigableSymbol
                |> Option.defaultValue true
            if isNavigable && not (String.IsNullOrWhiteSpace d.Id) then
                let unqualified = LanguageObjectRef.create None d.Target.Path
                if not (map.ContainsKey unqualified) || not (String.IsNullOrWhiteSpace d.Markdown) then
                    map.[unqualified] <- d
                map.[d.Target] <- d
                for child in d.Children do
                    visit child
        for d in docs do
            visit d
        map :> IReadOnlyDictionary<_, _>

/// <summary>
/// Graph domain scope for <c>symbols = ...</c> in <c>module documentation &lt;id&gt;</c> (DASHSPEC-ADR-0142):
/// selects whether a page queries the standard library graph (<c>stdlib</c>), the active workspace/report
/// documentation subgraph (<c>workspace</c>), or both (<c>all</c>).
/// </summary>
[<RequireQualifiedAccess>]
type DocumentationSymbolScope =
    | Stdlib
    | Workspace
    | All

module DocumentationSymbolScope =

    let tryParse (raw: string) : DocumentationSymbolScope option =
        match raw.Trim().ToLowerInvariant() with
        | "workspace" | "report" | "project" -> Some DocumentationSymbolScope.Workspace
        | "all" -> Some DocumentationSymbolScope.All
        | "stdlib" | "std" -> Some DocumentationSymbolScope.Stdlib
        | _ -> Some DocumentationSymbolScope.Stdlib

    let toScopeId (scope: DocumentationSymbolScope) : string =
        match scope with
        | DocumentationSymbolScope.Stdlib -> "stdlib"
        | DocumentationSymbolScope.Workspace -> "workspace"
        | DocumentationSymbolScope.All -> "all"

/// <summary>
/// Declarative grouping axis for <c>group_by = ...</c> inside <c>module documentation &lt;id&gt;</c>.
/// </summary>
[<RequireQualifiedAccess>]
type DocumentationGroupBy =
    | Role
    | Locality
    | Severity
    | Kind
    | Namespace
    | NoGrouping

module DocumentationGroupBy =

    let tryParse (raw: string) : DocumentationGroupBy option =
        match raw.Trim().ToLowerInvariant() with
        | "role" -> Some DocumentationGroupBy.Role
        | "locality" -> Some DocumentationGroupBy.Locality
        | "severity" -> Some DocumentationGroupBy.Severity
        | "kind" -> Some DocumentationGroupBy.Kind
        | "namespace" -> Some DocumentationGroupBy.Namespace
        | "none" -> Some DocumentationGroupBy.NoGrouping
        | _ -> None

/// <summary>
/// One chapter/page or sub-section in a <c>module documentation &lt;id&gt;</c> book (DASHSPEC-ADR-0138).
/// Combines authored <c>///</c> Markdown narrative, sub-sections, Doxygen symbol-domain queries
/// (<c>symbols = ...</c>, <c>role = ...</c>, <c>locality = ...</c>, <c>severity = ...</c>, <c>kind = ...</c>, <c>group_by = ...</c>),
/// and live embedded <c>.ds</c> reports (<c>report = "..."</c>).
/// </summary>
[<CLIMutable>]
type DocumentationPageDefinition =
    { Id: string
      Title: string
      Markdown: string
      SymbolScope: DocumentationSymbolScope option
      RoleFilter: string option
      LocalityFilter: string option
      SeverityFilter: string option
      KindFilters: LanguageObjectKind[]
      NamespaceFilter: string option
      GroupBy: DocumentationGroupBy option
      EmbeddedReportUnit: string option
      Sections: DocumentationPageDefinition[] }

/// <summary>
/// First-class <c>module documentation &lt;id&gt;</c> compilation unit (DASHSPEC-ADR-0138).
/// Projected directly from <see cref="UnitGrammar.UnitEnvelope"/> inside <c>UnitProjector</c>.
/// </summary>
[<CLIMutable>]
type DocumentationModuleDocument =
    { Id: string
      Namespace: string option
      Title: string
      TemplateId: string option
      Markdown: string
      Pages: DocumentationPageDefinition[] }

[<CLIMutable>]
type DashSpecDocSection =
    { CategoryId: string
      CategoryTitle: string
      Units: IReadOnlyList<DashSpecSymbolDoc> }

[<CLIMutable>]
type DashSpecDocCatalog =
    { Title: string
      Language: string
      Sections: IReadOnlyList<DashSpecDocSection>
      SymbolIndex: IReadOnlyDictionary<LanguageObjectRef, DashSpecSymbolDoc> }

[<CLIMutable>]
type DashSpecCompiledBookPage =
    { Id: string
      Title: string
      Markdown: string
      RenderedHtml: string
      SymbolsCategory: string
      EmbeddedReportUnit: string
      SubSections: IReadOnlyList<DashSpecCompiledBookPage>
      SymbolSections: IReadOnlyList<DashSpecDocSection> }

[<CLIMutable>]
type DashSpecCompiledBook =
    { Id: string
      Title: string
      Markdown: string
      RenderedHtml: string
      Language: string
      Template: DashSpec.Modeling.Parse.TemplateDocument
      ShellSlots: string[]
      ShellGridColumnsCss: string
      Pages: IReadOnlyList<DashSpecCompiledBookPage>
      GlobalSymbolIndex: IReadOnlyDictionary<LanguageObjectRef, DashSpecSymbolDoc> }

    member this.FormatGridColumns(showTree: bool, showToc: bool) : string =
        this.Template.FormatDocShellGridColumns(showTree, showToc)

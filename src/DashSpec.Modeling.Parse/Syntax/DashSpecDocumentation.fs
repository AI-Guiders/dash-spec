namespace DashSpec.Modeling.Parse.Syntax

open System
open System.Collections.Generic
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse

module DashSpecDocumentationExtractor =

    let private lineOfOffset (text: string) (offset: int) : int =
        TextSpan.lineOfOffset text offset

    let private nodeDoc (docs: IReadOnlyDictionary<AIGuiders.Platform.Modeling.Core.Identity.NodeId, string>) (nodeId: AIGuiders.Platform.Modeling.Core.Identity.NodeId) =
        match docs.TryGetValue nodeId with
        | true, md -> md
        | false, _ -> ""

    let private formatDashType (dt: DashType) =
        match dt with
        | DashType.Primitive p -> DashPrimitive.toString p
        | DashType.Named name -> name
        | DashType.FixedArray(el, len) -> $"{DashPrimitive.toString el}[{len}]"

    let private targetOf = DocumentationGrammarChildren.targetOf

    let private resolveLocalizedMarkdown = DocumentationGrammarChildren.resolveLocalizedMarkdown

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
                    && p.KeyTokens.[0].Keyword = Some DashSpecKeyword.Param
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
                    match parentKind, parentId.ToLowerInvariant() with
                    | "registry", "units" when row.Cells.Length >= 3 ->
                        let importAs = row.Cells.[1].Trim()
                        let role = row.Cells.[2].Trim().ToLowerInvariant()
                        let importSig =
                            if importAs = "-" || String.IsNullOrWhiteSpace importAs then
                                $"module {rowId} <id> (root entry unit)"
                            else
                                $"module {rowId} <id>  |  import {importAs} from <Namespace>"
                        let md = resolveLocalizedMarkdown tryResolveText "unit" rowId (Some parentId) rawMd
                        let grammarChildren = DocumentationGrammarChildren.buildUnitGrammarChildren rowId ns sourcePath rowLine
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
                    | "registry", "rules" when row.Cells.Length >= 2 ->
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
                    | "registry", "operators" when row.Cells.Length >= 5 ->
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
                    | "registry", "subgrammars" when row.Cells.Length >= 5 ->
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
                    | "hotkeys", _ when row.Cells.Length >= 4 ->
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
                    | _ ->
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
                    | DashSpecModuleDirective.Section id -> "section", id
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

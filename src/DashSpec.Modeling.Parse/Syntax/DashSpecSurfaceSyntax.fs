namespace DashSpec.Modeling.Parse.Syntax

open System
open System.Collections.Generic
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse.Formatting
open DashSpec.Modeling.Parse.Lexing
open AIGuiders.Platform.Modeling.Core.Identity

module DashSpecBlockOpenerSyntax =

    let ofLineKind (lineKind: BlockSurfaceLineClassifier.LineKind) =
        match lineKind with
        | BlockSurfaceLineClassifier.BlockOpener(kind, id) ->
            match DashSpecBlockKeyword.tryOfName kind, id with
            | Some keyword, Some identifier -> DashSpecBlockOpener.Named(keyword, identifier)
            | Some keyword, None -> DashSpecBlockOpener.Anonymous keyword
            | None, Some identifier -> DashSpecBlockOpener.Named(DashSpecBlockKeyword.Other kind, identifier)
            | None, None -> DashSpecBlockOpener.Anonymous(DashSpecBlockKeyword.Other kind)
        | _ -> failwith "not a block opener line"

/// Single SSOT entry: lex once → block-surface <see cref="ParseTree"/> (Code Center + authoring bridge).
module DashSpecSurfaceSyntax =

    [<RequireQualifiedAccess>]
    type private NodePayload =
        | CompilationUnit
        | Module of directive: DashSpecModuleDirective
        | Block of opener: DashSpecBlockOpener * typeAnnotation: string option * origin: SourceOriginSyntax option
        | CardRef of cardId: string
        | End of endKeyword: DashSpecBlockKeyword * endId: string option
        | Import of keyword: string * kind: string option * target: string * alias: string option
        | TypeField of optional: bool * fieldType: DashType * fieldName: string
        | Property of key: string * valueText: string * keyTokens: SyntaxToken[] * eqToken: SyntaxToken * valueTokens: SyntaxToken[]
        | Port of role: PortDeclRole * shape: PortShapeSyntax option * portName: string * valueType: string option * defaultValue: string option * columnBinding: string option
        | FlowLink of fromNode: string * fromPort: string option * toNode: string * toPort: string option
        | Clause of kind: ClauseKind
        | GridRow of kind: GridRowKind * typedCells: GridCellSyntax[] * cells: string[]
        | TableRow of kind: TableRowKind * cells: string[]
        | CustomNode of node: DashSpecAstNode
        | Line
        | BlankLine

    type private MutableNode =
        { Payload: NodePayload
          Id: NodeId
          Span: TextSpan
          Tokens: SyntaxToken[]
          Children: ResizeArray<MutableNode> }

    let private mkNode payload id span tokens =
        { Payload = payload
          Id = id
          Span = span
          Tokens = tokens
          Children = ResizeArray() }

    let private nextId (counter: int ref) =
        let id = NodeId.mint (NumericId.ofCounter (int64 counter.Value))
        counter.Value <- counter.Value + 1
        id

    let private isCardsParent (frame: MutableNode) =
        match frame.Payload with
        | NodePayload.Block(DashSpecBlockOpener.Anonymous DashSpecBlockKeyword.Cards, _, _)
        | NodePayload.Block(DashSpecBlockOpener.Named(DashSpecBlockKeyword.Cards, _), _, _) -> true
        | _ -> false

    let private isTypeParent (frame: MutableNode) =
        match frame.Payload with
        | NodePayload.Block(DashSpecBlockOpener.Anonymous kw, _, _)
        | NodePayload.Block(DashSpecBlockOpener.Named(kw, _), _, _) ->
            SubgrammarRegistry.isScopeForSubgrammar "type_field_grammar" (DashSpecBlockKeyword.toEndName kw)
        | _ -> false

    let private isPortsParent (frame: MutableNode) =
        match frame.Payload with
        | NodePayload.Block(DashSpecBlockOpener.Anonymous kw, _, _)
        | NodePayload.Block(DashSpecBlockOpener.Named(kw, _), _, _) ->
            SubgrammarRegistry.isScopeForSubgrammar "port_grammar" (DashSpecBlockKeyword.toEndName kw)
        | _ -> false

    let private isLayoutParent (frame: MutableNode) =
        match frame.Payload with
        | NodePayload.Module(DashSpecModuleDirective.Module(kind, _)) ->
            SubgrammarRegistry.isScopeForSubgrammar "grid_grammar" (DashSpecModuleKind.toKeyword kind)
        | NodePayload.Block(DashSpecBlockOpener.Anonymous kw, _, _)
        | NodePayload.Block(DashSpecBlockOpener.Named(kw, _), _, _) ->
            SubgrammarRegistry.isScopeForSubgrammar "grid_grammar" (DashSpecBlockKeyword.toEndName kw)
        | _ -> false

    let private isLayoutSubBlock (kind: string) =
        match kind.Trim().ToLowerInvariant() with
        | "grid" | "wide" | "mid" | "narrow" | "vstack" | "hstack" | "group" | "nest" | "place" | "import" -> true
        | _ -> false

    let rec private toImmutable (node: MutableNode) : DashSpecAstNode =
        let children = node.Children |> Seq.map toImmutable |> Array.ofSeq

        let span =
            if children.Length = 0 then
                node.Span
            else
                let start =
                    children
                    |> Array.map (fun child -> (DashSpecAst.span child).Start)
                    |> Array.append [| node.Span.Start |]
                    |> Array.min

                let stop =
                    children
                    |> Array.map (fun child -> (DashSpecAst.span child).End)
                    |> Array.append [| node.Span.End |]
                    |> Array.max

                TextSpan.Create start (stop - start)

        match node.Payload with
        | NodePayload.CompilationUnit ->
            DashSpecAstNode.CompilationUnit { Id = node.Id; Span = span; Members = children }
        | NodePayload.Module directive ->
            DashSpecAstNode.ModuleDeclaration
                { Id = node.Id
                  Span = span
                  Directive = directive
                  HeaderSpan = node.Span
                  Tokens = node.Tokens
                  Members = children }
        | NodePayload.Block(opener, typeAnnotation, origin) ->
            DashSpecAstNode.BlockDeclaration
                { Id = node.Id
                  Span = span
                  Opener = opener
                  TypeAnnotation = typeAnnotation
                  Origin = origin
                  HeaderSpan = node.Span
                  Tokens = node.Tokens
                  Members = children }
        | NodePayload.CardRef cardId ->
            DashSpecAstNode.CardReference
                { Id = node.Id
                  Span = span
                  CardId = cardId
                  Tokens = node.Tokens }
        | NodePayload.End(endKeyword, endId) ->
            DashSpecAstNode.EndBlock
                { Id = node.Id
                  Span = span
                  EndKeyword = endKeyword
                  EndId = endId
                  Tokens = node.Tokens }
        | NodePayload.Import(keyword, kind, target, aliasName) ->
            let resolvedImportKind = kind |> Option.bind ImportKindRegistry.tryFindByKeyword
            DashSpecAstNode.ImportDeclaration
                { Id = node.Id
                  Span = span
                  Keyword = keyword
                  Kind = kind
                  ImportKind = resolvedImportKind
                  TargetPath = DotSyntax.parse target
                  Target = target
                  Alias = aliasName
                  Tokens = node.Tokens }
        | NodePayload.TypeField(optional, fieldType, fieldName) ->
            DashSpecAstNode.TypeFieldDeclaration
                { Id = node.Id
                  Span = span
                  Optional = optional
                  FieldType = fieldType
                  FieldPath = DotSyntax.parse fieldName
                  FieldName = fieldName
                  Tokens = node.Tokens }
        | NodePayload.Property(key, valueText, keyTokens, eqToken, valueTokens) ->
            DashSpecAstNode.PropertyAssignment
                { Id = node.Id
                  Span = span
                  KeyPath = DotSyntax.parse key
                  Key = key
                  Value = PropertyLineParser.parseValue valueTokens valueText
                  ValueText = valueText
                  KeyTokens = keyTokens
                  EqualsToken = eqToken
                  ValueTokens = valueTokens
                  Tokens = node.Tokens }
        | NodePayload.Port(role, shape, portName, valueType, defaultValue, columnBinding) ->
            DashSpecAstNode.PortDeclaration
                { Id = node.Id
                  Span = span
                  Role = role
                  PortShape = shape
                  PortName = portName
                  ValueType = valueType
                  DefaultValue = defaultValue
                  ColumnBinding = columnBinding
                  Tokens = node.Tokens }
        | NodePayload.FlowLink(fromNode, fromPort, toNode, toPort) ->
            let sourceEndpoint = FlowEndpointSyntax.create fromNode fromPort
            let targetEndpoint = FlowEndpointSyntax.create toNode toPort
            DashSpecAstNode.FlowLinkDeclaration
                { Id = node.Id
                  Span = span
                  Source = sourceEndpoint
                  Target = targetEndpoint
                  FromPath = sourceEndpoint.Path
                  FromNode = fromNode
                  FromPort = fromPort
                  ToPath = targetEndpoint.Path
                  ToNode = toNode
                  ToPort = toPort
                  Tokens = node.Tokens }
        | NodePayload.Clause kind ->
            DashSpecAstNode.ClauseDeclaration
                { Id = node.Id
                  Span = span
                  Kind = kind
                  Tokens = node.Tokens }
        | NodePayload.GridRow(kind, typedCells, cells) ->
            DashSpecAstNode.GridRowDeclaration
                { Id = node.Id
                  Span = span
                  Kind = kind
                  TypedCells = typedCells
                  Cells = cells
                  Tokens = node.Tokens }
        | NodePayload.TableRow(kind, cells) ->
            DashSpecAstNode.TableRowDeclaration
                { Id = node.Id
                  Span = span
                  Kind = kind
                  Cells = cells
                  Tokens = node.Tokens }
        | NodePayload.CustomNode custom -> custom
        | NodePayload.Line -> DashSpecAstNode.Line { Id = node.Id; Span = span; Tokens = node.Tokens }
        | NodePayload.BlankLine -> DashSpecAstNode.BlankLine { Id = node.Id; Span = span }

    let private appendBlank (parent: MutableNode) (id: int ref) (line: TokenReaderPhysicalLines.PhysicalLine) =
        parent.Children.Add(mkNode NodePayload.BlankLine (nextId id) line.Span Array.empty)

    let private appendLine (parent: MutableNode) (id: int ref) (text: string) (allTokens: Token[]) (line: TokenReaderPhysicalLines.PhysicalLine) =
        parent.Children.Add(
            mkNode NodePayload.Line (nextId id) line.Span (SurfaceLineHelpers.lineSyntaxTokens text allTokens line))

    let private appendTriviaOrBlank (parent: MutableNode) (id: int ref) (text: string) (allTokens: Token[]) (line: TokenReaderPhysicalLines.PhysicalLine) =
        let isComment (token: Token) =
            token.Kind = TokenKind.LineComment || token.Kind = TokenKind.DocComment || token.Kind = TokenKind.BlockComment

        if line.Tokens |> List.exists isComment then
            appendLine parent id text allTokens line
        else
            appendBlank parent id line

    let private appendEndBlock (parent: MutableNode) (id: int ref) (text: string) (allTokens: Token[]) (line: TokenReaderPhysicalLines.PhysicalLine) (kind: string) (endId: string option) =
        let endKeyword =
            DashSpecBlockKeyword.tryOfName kind
            |> Option.defaultWith (fun () -> DashSpecBlockKeyword.Other kind)

        parent.Children.Add(
            mkNode (NodePayload.End(endKeyword, endId)) (nextId id) line.Span (SurfaceLineHelpers.lineSyntaxTokens text allTokens line))

    let private appendCardRef (parent: MutableNode) (id: int ref) (text: string) (allTokens: Token[]) (line: TokenReaderPhysicalLines.PhysicalLine) (cardId: string) =
        parent.Children.Add(
            mkNode (NodePayload.CardRef cardId) (nextId id) line.Span (SurfaceLineHelpers.lineSyntaxTokens text allTokens line))

    let private appendImport (parent: MutableNode) (id: int ref) (text: string) (allTokens: Token[]) (line: TokenReaderPhysicalLines.PhysicalLine) keyword kind target aliasName =
        parent.Children.Add(
            mkNode (NodePayload.Import(keyword, kind, target, aliasName)) (nextId id) line.Span (SurfaceLineHelpers.lineSyntaxTokens text allTokens line))

    let private appendModule (_parent: MutableNode) (id: int ref) (text: string) (allTokens: Token[]) (line: TokenReaderPhysicalLines.PhysicalLine) (kind: string) (moduleId: string) =
        let emitViews =
            SurfaceLineHelpers.significantTokens line.Tokens
            |> List.skip 3
            |> List.exists (fun t -> t.Kind = TokenKind.Ident && DashSpecKeyword.tryParse t.Value = Some(DashSpecKeyword.Block DashSpecBlockKeyword.View))

        let directive =
            match DashSpecModuleKind.ofKeyword kind emitViews with
            | DashSpecModuleKind.Section -> DashSpecModuleDirective.Section moduleId
            | DashSpecModuleKind.Dashboard -> DashSpecModuleDirective.Dashboard moduleId
            | modKind -> DashSpecModuleDirective.Module(modKind, moduleId)

        mkNode (NodePayload.Module directive) (nextId id) line.Span (SurfaceLineHelpers.lineSyntaxTokens text allTokens line)

    let private appendBlock (_parent: MutableNode) (id: int ref) (text: string) (allTokens: Token[]) (line: TokenReaderPhysicalLines.PhysicalLine) (kind: string) (blockId: string option) =
        let opener =
            match kind, blockId with
            | "grid", _ -> DashSpecBlockOpener.Anonymous DashSpecBlockKeyword.Grid
            | "chrome", _ -> DashSpecBlockOpener.Anonymous DashSpecBlockKeyword.Chrome
            | "click", _ -> DashSpecBlockOpener.Anonymous DashSpecBlockKeyword.OnClick
            | "import", Some ns -> DashSpecBlockOpener.Named(DashSpecBlockKeyword.ImportBlock, ns)
            | kind, id -> DashSpecBlockOpenerSyntax.ofLineKind(BlockSurfaceLineClassifier.BlockOpener(kind, id))

        let isSource =
            match opener with
            | DashSpecBlockOpener.Named(DashSpecBlockKeyword.Source, _)
            | DashSpecBlockOpener.Anonymous DashSpecBlockKeyword.Source -> true
            | _ -> false

        let typeAnnotation, origin, headerValid =
            if isSource then SourceOriginParser.parseSourceHeaderMetadata line.Tokens
            else None, None, true

        let payload =
            if headerValid then NodePayload.Block(opener, typeAnnotation, origin)
            else NodePayload.Line

        mkNode payload (nextId id) line.Span (SurfaceLineHelpers.lineSyntaxTokens text allTokens line)

    /// Context passed to a registered surface line-grammar plugin.
    type LineGrammarContext =
        { ContainerOpener: DashSpecBlockOpener option
          ExistingTableHeader: string[] option
          NodeId: NodeId
          Span: TextSpan
          RawTokens: Token list
          SyntaxTokens: SyntaxToken[] }

    type LineGrammarDescriptor =
        { Id: string
          TryParse: LineGrammarContext -> DashSpecAstNode option }

    let private lineGrammarOrder = ResizeArray<string>()
    let private customLineGrammars = Dictionary<string, LineGrammarDescriptor>(StringComparer.OrdinalIgnoreCase)

    /// Register or replace a pluggable line-grammar contributor in the surface syntax microkernel.
    let registerLineGrammar (descriptor: LineGrammarDescriptor) =
        if not (String.IsNullOrWhiteSpace descriptor.Id) then
            let key = descriptor.Id.Trim()
            if not (customLineGrammars.ContainsKey key) then
                lineGrammarOrder.Add key
            customLineGrammars.[key] <- descriptor

    let private appendContentNode (container: MutableNode) (id: int ref) (text: string) (allTokens: Token[]) (line: TokenReaderPhysicalLines.PhysicalLine) =
        let syntaxTokens = SurfaceLineHelpers.lineSyntaxTokens text allTokens line
        let containerOpener =
            match container.Payload with
            | NodePayload.Block(opener, _, _) -> Some opener
            | _ -> None

        let existingTableHeader =
            container.Children
            |> Seq.tryPick (fun child ->
                match child.Payload with
                | NodePayload.TableRow(TableRowKind.Header cols, _)
                | NodePayload.CustomNode(DashSpecAstNode.TableRowDeclaration { Kind = TableRowKind.Header cols }) -> Some cols
                | _ -> None)

        let candidateId = nextId id
        let ctx =
            { ContainerOpener = containerOpener
              ExistingTableHeader = existingTableHeader
              NodeId = candidateId
              Span = line.Span
              RawTokens = line.Tokens
              SyntaxTokens = syntaxTokens }

        let grammarHit =
            lineGrammarOrder
            |> Seq.tryPick (fun key -> customLineGrammars.[key].TryParse ctx)

        match grammarHit with
        | Some customNode ->
            container.Children.Add(mkNode (NodePayload.CustomNode customNode) (DashSpecAst.id customNode) line.Span syntaxTokens)
        | None ->
            match containerOpener with
            | Some(DashSpecBlockOpener.Anonymous DashSpecBlockKeyword.Ports)
            | Some(DashSpecBlockOpener.Named(DashSpecBlockKeyword.Ports, _)) ->
                container.Children.Add(mkNode NodePayload.Line candidateId line.Span syntaxTokens)
            | _ ->
                match PropertyLineParser.tryParsePropertyLine syntaxTokens with
                | Some(key, valueText, keyTokens, eqToken, valueTokens) ->
                    container.Children.Add(
                        mkNode (NodePayload.Property(key, valueText, keyTokens, eqToken, valueTokens)) candidateId line.Span syntaxTokens)
                | None ->
                    container.Children.Add(mkNode NodePayload.Line candidateId line.Span syntaxTokens)

    do
        registerLineGrammar
            { Id = "types.field"
              TryParse = fun ctx ->
                  match ctx.ContainerOpener with
                  | Some(DashSpecBlockOpener.Anonymous DashSpecBlockKeyword.Type)
                  | Some(DashSpecBlockOpener.Named(DashSpecBlockKeyword.Type, _)) ->
                      match TypeAndPortLineParsers.tryParseTypeFieldLine ctx.RawTokens with
                      | Some(optional, dashType, fieldName) ->
                          Some(
                              DashSpecAstNode.TypeFieldDeclaration
                                  { Id = ctx.NodeId
                                    Span = ctx.Span
                                    Optional = optional
                                    FieldType = dashType
                                    FieldPath = DotSyntax.parse fieldName
                                    FieldName = fieldName
                                    Tokens = ctx.SyntaxTokens })
                      | None -> None
                  | _ -> None }

        registerLineGrammar
            { Id = "ports.declaration"
              TryParse = fun ctx ->
                  match ctx.ContainerOpener with
                  | Some(DashSpecBlockOpener.Anonymous DashSpecBlockKeyword.Ports)
                  | Some(DashSpecBlockOpener.Named(DashSpecBlockKeyword.Ports, _)) ->
                      match ClauseAndFlowLineParsers.tryParseClauseLine ctx.RawTokens with
                      | Some(ClauseKind.DefaultPortClause _ as kind) ->
                          Some(
                              DashSpecAstNode.ClauseDeclaration
                                  { Id = ctx.NodeId
                                    Span = ctx.Span
                                    Kind = kind
                                    Tokens = ctx.SyntaxTokens })
                      | _ ->
                          match TypeAndPortLineParsers.tryParsePortLine ctx.RawTokens with
                          | Some(role, shape, portName, valueType, defaultValue, columnBinding) ->
                              Some(
                                  DashSpecAstNode.PortDeclaration
                                      { Id = ctx.NodeId
                                        Span = ctx.Span
                                        Role = role
                                        PortShape = shape
                                        PortName = portName
                                        ValueType = valueType
                                        DefaultValue = defaultValue
                                        ColumnBinding = columnBinding
                                        Tokens = ctx.SyntaxTokens })
                          | None -> None
                  | _ -> None }

        registerLineGrammar
            { Id = "layout.grid_row"
              TryParse = fun ctx ->
                  match ctx.RawTokens |> SurfaceLineHelpers.significantTokens |> List.tryHead |> Option.map (fun t -> t.Kind) with
                  | Some TokenKind.LBracket
                  | Some TokenKind.EmptyCell ->
                      match GridAndTableLineParsers.tryParseGridRowLine ctx.RawTokens with
                      | Some(kind, typedCells, cells) ->
                          Some(
                              DashSpecAstNode.GridRowDeclaration
                                  { Id = ctx.NodeId
                                    Span = ctx.Span
                                    Kind = kind
                                    TypedCells = typedCells
                                    Cells = cells
                                    Tokens = ctx.SyntaxTokens })
                      | None -> None
                  | _ -> None }

        registerLineGrammar
            { Id = "table.pipe_row"
              TryParse = fun ctx ->
                  if ctx.RawTokens |> List.exists (fun t -> t.Kind = TokenKind.TableRow) then
                      match GridAndTableLineParsers.tryParseTableRowLine ctx.RawTokens with
                      | Some cells ->
                          let rowKind = GridAndTableLineParsers.classifyTableRow ctx.ContainerOpener ctx.ExistingTableHeader cells
                          Some(
                              DashSpecAstNode.TableRowDeclaration
                                  { Id = ctx.NodeId
                                    Span = ctx.Span
                                    Kind = rowKind
                                    Cells = cells
                                    Tokens = ctx.SyntaxTokens })
                      | None -> None
                  else
                      None }

        registerLineGrammar
            { Id = "flow.arrow_link"
              TryParse = fun ctx ->
                  if ctx.RawTokens |> List.exists (fun t -> t.Kind = TokenKind.FlowArrow) then
                      match ClauseAndFlowLineParsers.tryParseFlowLinkLine ctx.RawTokens with
                      | Some(fromNode, fromPort, toNode, toPort) ->
                          let sourceEndpoint = FlowEndpointSyntax.create fromNode fromPort
                          let targetEndpoint = FlowEndpointSyntax.create toNode toPort
                          Some(
                              DashSpecAstNode.FlowLinkDeclaration
                                  { Id = ctx.NodeId
                                    Span = ctx.Span
                                    Source = sourceEndpoint
                                    Target = targetEndpoint
                                    FromPath = sourceEndpoint.Path
                                    FromNode = fromNode
                                    FromPort = fromPort
                                    ToPath = targetEndpoint.Path
                                    ToNode = toNode
                                    ToPort = toPort
                                    Tokens = ctx.SyntaxTokens })
                      | None -> None
                  else
                      None }

        registerLineGrammar
            { Id = "clause.directive"
              TryParse = fun ctx ->
                  match ctx.ContainerOpener with
                  | Some(DashSpecBlockOpener.Anonymous DashSpecBlockKeyword.Type)
                  | Some(DashSpecBlockOpener.Named(DashSpecBlockKeyword.Type, _))
                  | Some(DashSpecBlockOpener.Anonymous DashSpecBlockKeyword.Ports)
                  | Some(DashSpecBlockOpener.Named(DashSpecBlockKeyword.Ports, _)) -> None
                  | _ ->
                      match ClauseAndFlowLineParsers.tryParseClauseLine ctx.RawTokens with
                      | Some kind ->
                          Some(
                              DashSpecAstNode.ClauseDeclaration
                                  { Id = ctx.NodeId
                                    Span = ctx.Span
                                    Kind = kind
                                    Tokens = ctx.SyntaxTokens })
                      | None -> None }

    let private tryExtractInlineBodyAfterOpenBrace (line: TokenReaderPhysicalLines.PhysicalLine) : TokenReaderPhysicalLines.PhysicalLine option =
        let sigTokens = SurfaceLineHelpers.significantTokens line.Tokens
        match sigTokens |> List.tryFindIndex (fun t -> t.Kind = TokenKind.LBrace) with
        | None -> None
        | Some braceIdx ->
            let afterBrace =
                sigTokens
                |> List.skip (braceIdx + 1)
                |> List.filter (fun t -> t.Kind <> TokenKind.RBrace)

            if afterBrace.IsEmpty then
                None
            else
                let first = afterBrace.Head
                let last = List.last afterBrace
                let span = TextSpan.Create first.Start (max 1 (last.Start + max 1 last.Length - first.Start))
                Some { Span = span; Tokens = afterBrace }

    let private blockOpenerHasBody (opener: DashSpecBlockOpener) (lineTokens: Token list) (braceOpens: int) (braceCloses: int) : bool * bool =
        let blockKw =
            match opener with
            | DashSpecBlockOpener.Named(kw, _)
            | DashSpecBlockOpener.Anonymous kw -> kw

        if braceOpens > braceCloses then
            true, true
        elif braceOpens > 0 && braceOpens = braceCloses then
            false, true
        else
            match blockKw with
            | DashSpecBlockKeyword.Source ->
                let _, originOpt, _ = SourceOriginParser.parseSourceHeaderMetadata lineTokens
                match originOpt with
                | Some _ -> false, false
                | None -> true, false
            | DashSpecBlockKeyword.Transform ->
                false, false
            | _ ->
                true, false

    let rec private parseContainerBody
        (container: MutableNode)
        (id: int ref)
        (text: string)
        (allTokens: Token[])
        (reader: TokenReader)
        (closeContainer: bool)
        (closeOnBrace: bool)
        =
        let mutable continueParsing = true
        let mutable skipPendingUpdate = false
        let mutable pendingInnerBraces = 0

        while continueParsing && not reader.IsEofKeepingTrivia do
            match TokenReaderPhysicalLines.readNext reader with
            | None -> continueParsing <- false
            | Some line ->
                skipPendingUpdate <- false
                let lineKind = BlockSurfaceLineClassifier.classifyLineTokens line.Tokens

                let braceOpens = line.Tokens |> List.filter (fun t -> t.Kind = TokenKind.LBrace) |> List.length
                let braceCloses = line.Tokens |> List.filter (fun t -> t.Kind = TokenKind.RBrace) |> List.length

                let closesThisContainer =
                    closeOnBrace
                    && pendingInnerBraces = 0
                    && braceCloses > braceOpens

                match lineKind with
                | BlockSurfaceLineClassifier.Blank -> appendTriviaOrBlank container id text allTokens line
                | _ ->
                    let cardRef =
                        if isCardsParent container then
                            match line.Tokens with
                            | [ { Kind = TokenKind.Ident; Value = cardId } ] -> Some cardId
                            | _ -> None
                        else
                            None

                    match cardRef with
                    | Some cardId -> appendCardRef container id text allTokens line cardId
                    | None ->
                        match lineKind with
                        | BlockSurfaceLineClassifier.ModuleHeader(kind, moduleId) ->
                            let moduleNode = appendModule container id text allTokens line kind moduleId
                            container.Children.Add moduleNode
                            parseContainerBody moduleNode id text allTokens reader true false
                        | BlockSurfaceLineClassifier.BlockOpener(kind, blockId) when
                            not (isTypeParent container)
                            && not (isPortsParent container)
                            && (not (isLayoutParent container) || isLayoutSubBlock kind) ->
                            let blockNode = appendBlock container id text allTokens line kind blockId
                            container.Children.Add blockNode

                            match blockNode.Payload with
                            | NodePayload.Block(opener, _, _) ->
                                match tryExtractInlineBodyAfterOpenBrace line with
                                | Some inlineLine ->
                                    appendContentNode blockNode id text allTokens inlineLine
                                | None -> ()

                                let hasBody, braceOpened = blockOpenerHasBody opener line.Tokens braceOpens braceCloses

                                if hasBody then
                                    parseContainerBody blockNode id text allTokens reader true braceOpened

                                skipPendingUpdate <- true
                            | _ -> ()
                        | BlockSurfaceLineClassifier.End(kind, endId) ->
                            appendEndBlock container id text allTokens line kind endId

                            if closeContainer && not closeOnBrace then
                                continueParsing <- false
                        | BlockSurfaceLineClassifier.Blank -> ()
                        | BlockSurfaceLineClassifier.BraceOpen -> ()
                        | BlockSurfaceLineClassifier.BraceClose when closesThisContainer -> ()
                        | BlockSurfaceLineClassifier.BraceClose ->
                            appendContentNode container id text allTokens line
                        | BlockSurfaceLineClassifier.BlockOpener _
                        | BlockSurfaceLineClassifier.Content ->
                            match ImportLineParser.tryParseImportLine line.Tokens with
                            | Some(keyword, kindOpt, target, aliasName) ->
                                appendImport container id text allTokens line keyword kindOpt target aliasName
                            | None ->
                                appendContentNode container id text allTokens line

                if closeOnBrace && not skipPendingUpdate then
                    pendingInnerBraces <- max 0 (pendingInnerBraces + braceOpens - braceCloses)

                if closesThisContainer then
                    appendEndBlock container id text allTokens line "}" None
                    continueParsing <- false

    let parse (text: string) : ParseTree =
        let allTokens = DashSpecLexer.tokenize text |> Array.ofSeq
        let reader = TokenReader(allTokens, text)
        let id = ref 1

        let root =
            mkNode NodePayload.CompilationUnit (nextId id) (TextSpan.Create 0 (max 0 text.Length)) Array.empty

        parseContainerBody root id text allTokens reader false false

        let syntaxTokens =
            allTokens
            |> Array.choose (fun token ->
                match token.Kind with
                | TokenKind.Newline | TokenKind.Eof -> None
                | _ -> Some token)
            |> Array.map (fun token ->
                SyntaxTokenClassifier.toSyntaxToken text allTokens (SurfaceLineHelpers.tokenIndex allTokens token) token)

        { Text = text
          Root = toImmutable root
          Tokens = syntaxTokens }

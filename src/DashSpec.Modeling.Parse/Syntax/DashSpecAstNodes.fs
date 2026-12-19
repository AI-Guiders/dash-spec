namespace DashSpec.Modeling.Parse.Syntax

open AIGuiders.Platform.Modeling.Core.Identity
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse.Lexing

/// Roslyn-style typed syntax tree for DashSpec block surface (planet SSOT).
[<RequireQualifiedAccess>]
type DashSpecAstNode =
    | CompilationUnit of CompilationUnitSyntax
    | ModuleDeclaration of ModuleDeclarationSyntax
    | BlockDeclaration of BlockDeclarationSyntax
    | CardReference of CardReferenceSyntax
    | EndBlock of EndBlockSyntax
    | Line of LineSyntax
    | BlankLine of BlankLineSyntax
    | ImportDeclaration of ImportDeclarationSyntax
    | TypeFieldDeclaration of TypeFieldSyntax
    | PropertyAssignment of PropertySyntax
    | PortDeclaration of PortDeclarationSyntax
    | FlowLinkDeclaration of FlowLinkSyntax
    | ClauseDeclaration of ClauseSyntax
    | GridRowDeclaration of GridRowSyntax
    | TableRowDeclaration of TableRowSyntax

and CompilationUnitSyntax =
    { Id: NodeId
      Span: TextSpan
      Members: DashSpecAstNode[] }

and ModuleDeclarationSyntax =
    { Id: NodeId
      Span: TextSpan
      Directive: DashSpecModuleDirective
      HeaderSpan: TextSpan
      Tokens: SyntaxToken[]
      Members: DashSpecAstNode[] }

and BlockDeclarationSyntax =
    { Id: NodeId
      Span: TextSpan
      Opener: DashSpecBlockOpener
      TypeAnnotation: string option
      Origin: SourceOriginSyntax option
      HeaderSpan: TextSpan
      Tokens: SyntaxToken[]
      Members: DashSpecAstNode[] }

and EndBlockSyntax =
    { Id: NodeId
      Span: TextSpan
      EndKeyword: DashSpecBlockKeyword
      EndId: string option
      Tokens: SyntaxToken[] }

and CardReferenceSyntax =
    { Id: NodeId
      Span: TextSpan
      CardId: string
      Tokens: SyntaxToken[] }

and LineSyntax =
    { Id: NodeId
      Span: TextSpan
      Tokens: SyntaxToken[] }

and BlankLineSyntax = { Id: NodeId; Span: TextSpan }

/// <summary>Module-header import edge: `import &lt;kind&gt; from &lt;namespace&gt; [as &lt;alias&gt;]` (language/document/import-namespaces).</summary>
and ImportDeclarationSyntax =
    { Id: NodeId
      Span: TextSpan
      /// Surface keyword (`import`).
      Keyword: string
      /// Unit kind keyword (`types`/`flows`/`layouts`/…).
      Kind: string option
      /// Resolved typed ImportKind when recognized by ImportKindRegistry.
      ImportKind: ImportKind option
      /// Imported namespace as structured DotSyntax.
      TargetPath: DotSyntax
      /// Imported namespace text.
      Target: string
      Alias: string option
      Tokens: SyntaxToken[] }

/// <summary>Typed field declaration inside a `type &lt;Name&gt;` block: `[optional] &lt;type&gt; &lt;name&gt;` (language/syntax/unified-graph-pipeline-and-typed-ast).</summary>
and TypeFieldSyntax =
    { Id: NodeId
      Span: TextSpan
      Optional: bool
      FieldType: DashType
      FieldPath: DotSyntax
      FieldName: string
      Tokens: SyntaxToken[] }

/// <summary>Typed property assignment inside a block: `&lt;key&gt; = &lt;value&gt;` (language/syntax/unified-graph-pipeline-and-typed-ast).</summary>
and PropertySyntax =
    { Id: NodeId
      Span: TextSpan
      KeyPath: DotSyntax
      Key: string
      Value: PropertyValueSyntax
      ValueText: string
      KeyTokens: SyntaxToken[]
      EqualsToken: SyntaxToken
      ValueTokens: SyntaxToken[]
      Tokens: SyntaxToken[] }

    member this.Operator : Operator =
        this.EqualsToken.Operator |> Option.defaultValue Operator.eq

/// <summary>Port-role of a ports-block member (language/syntax/unified-graph-pipeline-and-typed-ast).</summary>
and PortDeclRole =
    | PortInput
    | PortOutput
    | PortParam

/// <summary>Typed member of a `ports … end ports` block (language/syntax/unified-graph-pipeline-and-typed-ast):
/// `input stream|scalar Name: Type`, `output stream Name: Type`,
/// `param name: type [= default] [bind column]`.</summary>
and PortDeclarationSyntax =
    { Id: NodeId
      Span: TextSpan
      Role: PortDeclRole
      PortShape: PortShapeSyntax option
      PortName: string
      ValueType: string option
      DefaultValue: string option
      ColumnBinding: string option
      Tokens: SyntaxToken[] }

/// <summary>Typed flow edge inside a flow module (language/syntax/unified-graph-pipeline-and-typed-ast):
/// `Source -&gt; Target` (`producer [outPort] -&gt; [inPort] consumer`).</summary>
and FlowLinkSyntax =
    { Id: NodeId
      Span: TextSpan
      Source: FlowEndpointSyntax
      Target: FlowEndpointSyntax
      FromPath: DotSyntax
      FromNode: string
      FromPort: string option
      ToPath: DotSyntax
      ToNode: string
      ToPort: string option
      Tokens: SyntaxToken[] }

    member this.Operator : Operator =
        this.Tokens
        |> Array.tryPick (fun t ->
            match t.Operator with
            | Some op when Operator.isFlowArrow op -> Some op
            | _ -> None)
        |> Option.defaultValue Operator.flowArrow

/// <summary>Positional directive line without an assignment (language/syntax/unified-graph-pipeline-and-typed-ast):
/// `namespace`, `scope`, `use`, `from`, `default input|output`, or positional directives.</summary>
and ClauseSyntax =
    { Id: NodeId
      Span: TextSpan
      Kind: ClauseKind
      Tokens: SyntaxToken[] }

/// <summary>Target of a cell inside a bracket layout / grid row: either an empty slot `[]` or a named slot/reference.</summary>
and [<RequireQualifiedAccess>] GridCellTarget =
    | EmptySlot
    | Slot of target: DotSyntax

/// <summary>Typed cell inside a grid drawing row `[ card:weight ] [ ]` (presentation/layout/assembled-slot-plane, slot-plane.cell-model-star-sizing; language/syntax/unified-graph-pipeline-and-typed-ast; language/construct/pluggable-compiler-microkernel-and-value-types).</summary>
and GridCellSyntax =
    { Target: GridCellTarget
      Weight: int option }

    member this.IsEmptySlot =
        match this.Target with
        | GridCellTarget.EmptySlot -> true
        | GridCellTarget.Slot _ -> false

    member this.TargetText =
        match this.Target with
        | GridCellTarget.EmptySlot -> "[]"
        | GridCellTarget.Slot d -> d.Text

    member this.EffectiveWeight = defaultArg this.Weight 1

    member this.RawText =
        match this.Weight with
        | Some w -> $"{this.TargetText}:{w}"
        | None -> this.TargetText

    member this.Operator : Operator option =
        match this.Target, this.Weight with
        | GridCellTarget.EmptySlot, None -> Some Operator.emptyCell
        | GridCellTarget.EmptySlot, Some _ -> Some(Operator.Composite(Operator.emptyCell, Operator.colon))
        | GridCellTarget.Slot _, Some _ -> Some Operator.colon
        | GridCellTarget.Slot _, None -> None

/// <summary>Structural kind of a grid / layout row: either a bare `[] [] …` ruler row or a bracketed `[ a:4 [] b:8 ]` board row.</summary>
and [<RequireQualifiedAccess>] GridRowKind =
    | RulerRow of columns: int
    | BoardRow of cells: GridCellSyntax[]

/// <summary>Grid drawing row `[ card:weight ] [ ]` (presentation/layout/assembled-slot-plane, slot-plane.cell-model-star-sizing, slot-plane.grid-drawn-with-empty-cells) — empty cell is
/// the whole `[]` token; cells carry structured `Kind`, `TypedCells`, and `Cells` text.</summary>
and GridRowSyntax =
    { Id: NodeId
      Span: TextSpan
      Kind: GridRowKind
      TypedCells: GridCellSyntax[]
      Cells: string[]
      Tokens: SyntaxToken[] }

    member this.Operator : Operator =
        match this.Kind with
        | GridRowKind.RulerRow _ -> Operator.emptyCell
        | GridRowKind.BoardRow _ -> Operator.brackets

/// <summary>Markdown-style table row `| a | b |` — carries its typed domain representation (<see cref="TableRowKind"/>) and raw cells.</summary>
and TableRowSyntax =
    { Id: NodeId
      Span: TextSpan
      Kind: TableRowKind
      Cells: string[]
      Tokens: SyntaxToken[] }

[<CLIMutable>]
type ParseTree =
    { Text: string
      Root: DashSpecAstNode
      Tokens: SyntaxToken[] }

/// DU discriminant for DashSpecAstNode (interop + diagnostics).
type DashSpecAstNodeKind =
    | CompilationUnit = 0
    | ModuleDeclaration = 1
    | BlockDeclaration = 2
    | CardReference = 3
    | EndBlock = 4
    | Line = 5
    | BlankLine = 6
    | ImportDeclaration = 7
    | TypeFieldDeclaration = 8
    | PropertyAssignment = 9
    | PortDeclaration = 10
    | FlowLinkDeclaration = 11
    | ClauseDeclaration = 12
    | GridRowDeclaration = 13
    | TableRowDeclaration = 14

namespace DashSpec.Modeling.Parse.Syntax

open System
open DashSpec.Modeling.Core

/// <summary>Port selector inside brackets `[port]` or `[innerNode.port]` on a flow arrow endpoint.</summary>
[<RequireQualifiedAccess>]
type PortSelectorSyntax =
    | Port of name: string
    | QualifiedPort of innerNode: string * portName: string

    member this.RawText =
        match this with
        | PortSelectorSyntax.Port name -> name
        | PortSelectorSyntax.QualifiedPort(n, p) -> $"{n}.{p}"

module PortSelectorSyntax =

    let parse (raw: string) : PortSelectorSyntax =
        match DotSyntax.parse raw with
        | DotSyntax.Member(DotSyntax.Ident node, port) -> PortSelectorSyntax.QualifiedPort(node, port)
        | d -> PortSelectorSyntax.Port d.Text

/// <summary>First-class semantic target of a flow arrow endpoint (`producer -> consumer`),
/// parsed directly from its <see cref="DotSyntax"/> structure.</summary>
[<RequireQualifiedAccess>]
type FlowEndpointTarget =
    | ImplicitDiagram
    | ReportAnchor
    | PageAnchor of pageId: string
    | CardAnchor of cardId: string
    | CardSlot of cardId: string * slot: string
    | DashboardChrome
    | SectionChrome of sectionId: string
    | CardChrome of cardId: string
    | HostTarget of path: DotSyntax
    | PhaseTarget of phaseId: string
    | FilterNode of filterId: string
    | Node of path: DotSyntax

module FlowEndpointTarget =

    let ofDotSyntax (path: DotSyntax) : FlowEndpointTarget =
        let rawSegs = path.Segments |> Array.map (fun s -> s.Trim())
        let lowerSegs = rawSegs |> Array.map (fun s -> s.ToLowerInvariant())
        match lowerSegs, rawSegs with
        | [| "__diagram__" |], _ -> FlowEndpointTarget.ImplicitDiagram
        | [| "report" |], _ -> FlowEndpointTarget.ReportAnchor
        | [| "page" |], _ -> FlowEndpointTarget.Node path
        | [| "page"; _ |], [| _; pageId |] -> FlowEndpointTarget.PageAnchor pageId
        | [| "card"; _ |], [| _; cardId |] -> FlowEndpointTarget.CardAnchor cardId
        | [| "card"; _; _ |], [| _; cardId; slot |] -> FlowEndpointTarget.CardSlot(cardId, slot)
        | [| "chrome"; "dashboard" |], _ -> FlowEndpointTarget.DashboardChrome
        | [| "chrome"; ("section" | "tab"); _ |], [| _; _; secId |] -> FlowEndpointTarget.SectionChrome secId
        | [| "chrome"; "card"; _ |], [| _; _; cardId |] -> FlowEndpointTarget.CardChrome cardId
        | _, segs when segs.Length >= 2 && lowerSegs.[0] = "host" ->
            FlowEndpointTarget.HostTarget(DotSyntax.ofSegments segs.[1..])
        | [| "phase"; _ |], [| _; phaseId |] -> FlowEndpointTarget.PhaseTarget phaseId
        | [| "filter"; _ |], [| _; filterId |] -> FlowEndpointTarget.FilterNode filterId
        | _ -> FlowEndpointTarget.Node path

/// <summary>Typed endpoint of a flow arrow (`Source -> Target`), combining <see cref="FlowEndpointTarget"/>,
/// <see cref="DotSyntax"/> path, and optional <see cref="PortSelectorSyntax"/>.</summary>
type FlowEndpointSyntax =
    { Target: FlowEndpointTarget
      Path: DotSyntax
      Port: PortSelectorSyntax option }

module FlowEndpointSyntax =

    let create (rawNode: string) (rawPort: string option) : FlowEndpointSyntax =
        let path = DotSyntax.parse rawNode
        { Target = FlowEndpointTarget.ofDotSyntax path
          Path = path
          Port = rawPort |> Option.map PortSelectorSyntax.parse }

/// <summary>First-class typed right-hand-side expression of a `key = value` property assignment (language/syntax/unified-graph-pipeline-and-typed-ast),
/// backed by validated domain value types (<see cref="HexColorValue"/>, <see cref="TimeShiftValue"/>,
/// <see cref="IanaZoneValue"/>, <see cref="RelativeDayValue"/>, <see cref="DateBoundValue"/>, <see cref="DateRangeValue"/>).</summary>
[<RequireQualifiedAccess>]
type PropertyValueSyntax =
    | Member of path: DotSyntax
    | StringLiteral of value: string
    | Boolean of value: bool
    | Integer of value: int64
    | Decimal of value: decimal
    | HexColor of color: HexColorValue
    | TimeShift of shift: TimeShiftValue
    | IanaZone of zone: IanaZoneValue
    | RelativeDay of day: RelativeDayValue
    | DateBound of bound: DateBoundValue
    | DateRange of dateRange: DateRangeValue
    | Range of fromBound: PropertyValueSyntax * toBound: PropertyValueSyntax
    | Call of target: DotSyntax * args: PropertyValueSyntax[]
    | BracketList of items: PropertyValueSyntax[]
    | CommaList of items: PropertyValueSyntax[]
    | Aliased of value: PropertyValueSyntax * title: string
    | Raw of text: string

    member this.Text =
        match this with
        | PropertyValueSyntax.Member d -> d.Text
        | PropertyValueSyntax.StringLiteral s -> s
        | PropertyValueSyntax.Boolean b -> if b then "true" else "false"
        | PropertyValueSyntax.Integer i -> string i
        | PropertyValueSyntax.Decimal m -> string m
        | PropertyValueSyntax.HexColor c -> c.Normalized
        | PropertyValueSyntax.TimeShift s -> s.ToString()
        | PropertyValueSyntax.IanaZone z -> z.Id
        | PropertyValueSyntax.RelativeDay d -> d.ToString()
        | PropertyValueSyntax.DateBound b ->
            match b with
            | DateBoundValue.Today -> "today"
            | DateBoundValue.Relative r -> r.ToString()
            | DateBoundValue.Calendar dt -> dt.ToString("yyyy-MM-dd")
        | PropertyValueSyntax.DateRange r -> $"{r.From}..{r.To}"
        | PropertyValueSyntax.Range(a, b) -> $"{a.Text}..{b.Text}"
        | PropertyValueSyntax.Call(t, args) ->
            let argStr = args |> Array.map (fun x -> x.Text) |> String.concat ", "
            $"{t.Text}({argStr})"
        | PropertyValueSyntax.BracketList items ->
            let inner = items |> Array.map (fun x -> x.Text) |> String.concat ", "
            $"[{inner}]"
        | PropertyValueSyntax.CommaList items ->
            items |> Array.map (fun x -> x.Text) |> String.concat ", "
        | PropertyValueSyntax.Aliased(v, title) -> $"{v.Text} as \"{title}\""
        | PropertyValueSyntax.Raw t -> t

[<RequireQualifiedAccess>]
type SourceLeafKindSyntax =
    | View
    | SqlQuery
    | SqlFile
    | Xlsx
    | Sink

[<RequireQualifiedAccess>]
type CompositeOriginKindSyntax =
    | InnerJoin
    | LeftJoin
    | RightJoin
    | FullJoin
    | UnionAll

/// <summary>Typed source origin (data/transform/db-transforms-full-coverage, language/syntax/unified-graph-pipeline-and-typed-ast): shared between header `= Origin(…)`
/// and body `from view|sql|xlsx …` so both forms project the same structured AST.</summary>
[<RequireQualifiedAccess>]
type SourceOriginSyntax =
    | Leaf of kind: SourceLeafKindSyntax * target: string * sheet: string option
    | Composite of kind: CompositeOriginKindSyntax * left: string * right: string

[<RequireQualifiedAccess>]
type PortShapeSyntax =
    | Stream
    | Scalar

[<RequireQualifiedAccess>]
type PortDirection =
    | Input
    | Output

[<RequireQualifiedAccess>]
type LayoutScopeSyntax =
    | Toolbar
    | Section
    | Page
    | Card
    | Host
    | Row
    | Slot

[<RequireQualifiedAccess>]
type ProviderBindingSyntax =
    | Infer
    | Named of id: string

/// <summary>Positional clause family (language/syntax/unified-graph-pipeline-and-typed-ast): each directive line carries its exact
/// parsed positional structure rather than an untyped string bag.</summary>
[<RequireQualifiedAccess>]
type ClauseKind =
    | NamespaceClause of name: string
    | ScopeClause of scope: LayoutScopeSyntax
    | UseProviderClause of provider: ProviderBindingSyntax
    | UsePresetClause of target: string
    | UseClause of kind: string * target: string
    | FromClause of origin: SourceOriginSyntax
    | DefaultPortClause of direction: PortDirection * portName: string
    | DirectiveClause of keyword: string * args: string[]

[<RequireQualifiedAccess>]
type DashSpecModuleDirective =
    | Dashboard of identifier: string
    | Tab of identifier: string
    | Module of kind: DashSpecModuleKind * identifier: string

type DashSpecBlockOpener =
    | Named of keyword: DashSpecBlockKeyword * identifier: string
    | Anonymous of keyword: DashSpecBlockKeyword

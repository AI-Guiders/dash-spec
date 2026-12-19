namespace DashSpec.Modeling.Parse.Syntax

open System

/// <summary>First-class compilation-unit kinds (language/syntax/single-unit-file-type, language/syntax/unified-graph-pipeline-and-typed-ast): all module
/// kinds of the language are explicit DU cases.</summary>
[<RequireQualifiedAccess>]
type DashSpecModuleKind =
    | Project
    | Registry
    | Defaults
    | Texts
    | Runtime
    | Dashboard
    | Section
    | Diagram
    | Layout
    | Types
    | Flow of emitViews: bool
    | Presentation
    | Tooltip
    | Palette
    | Catalog
    | Host
    | Transform
    | Template
    | Documentation
    | Hotkeys
    | Custom of keyword: string

module DashSpecModuleKind =

    let ofKeyword (keyword: string) (emitViews: bool) =
        match keyword.Trim().ToLowerInvariant() with
        | "project" -> DashSpecModuleKind.Project
        | "registry" -> DashSpecModuleKind.Registry
        | "defaults" -> DashSpecModuleKind.Defaults
        | "texts" -> DashSpecModuleKind.Texts
        | "runtime" -> DashSpecModuleKind.Runtime
        | "dashboard" -> DashSpecModuleKind.Dashboard
        | "section" -> DashSpecModuleKind.Section
        | "diagram" -> DashSpecModuleKind.Diagram
        | "layout" -> DashSpecModuleKind.Layout
        | "types" -> DashSpecModuleKind.Types
        | "flow" -> DashSpecModuleKind.Flow emitViews
        | "presentation" -> DashSpecModuleKind.Presentation
        | "tooltip" -> DashSpecModuleKind.Tooltip
        | "palette" -> DashSpecModuleKind.Palette
        | "catalog" -> DashSpecModuleKind.Catalog
        | "host" -> DashSpecModuleKind.Host
        | "transform" -> DashSpecModuleKind.Transform
        | "template" -> DashSpecModuleKind.Template
        | "documentation" -> DashSpecModuleKind.Documentation
        | "hotkeys" -> DashSpecModuleKind.Hotkeys
        | other -> DashSpecModuleKind.Custom other

    let toKeyword (kind: DashSpecModuleKind) =
        match kind with
        | DashSpecModuleKind.Project -> "project"
        | DashSpecModuleKind.Registry -> "registry"
        | DashSpecModuleKind.Defaults -> "defaults"
        | DashSpecModuleKind.Texts -> "texts"
        | DashSpecModuleKind.Runtime -> "runtime"
        | DashSpecModuleKind.Dashboard -> "dashboard"
        | DashSpecModuleKind.Section -> "section"
        | DashSpecModuleKind.Diagram -> "diagram"
        | DashSpecModuleKind.Layout -> "layout"
        | DashSpecModuleKind.Types -> "types"
        | DashSpecModuleKind.Flow _ -> "flow"
        | DashSpecModuleKind.Presentation -> "presentation"
        | DashSpecModuleKind.Tooltip -> "tooltip"
        | DashSpecModuleKind.Palette -> "palette"
        | DashSpecModuleKind.Catalog -> "catalog"
        | DashSpecModuleKind.Host -> "host"
        | DashSpecModuleKind.Transform -> "transform"
        | DashSpecModuleKind.Template -> "template"
        | DashSpecModuleKind.Documentation -> "documentation"
        | DashSpecModuleKind.Hotkeys -> "hotkeys"
        | DashSpecModuleKind.Custom kw -> kw

/// <summary>First-class kind of a language object addressed in `texts`, `defaults`, `ResolvedDocumentation`, or dotted construct expressions (language/syntax/unified-graph-pipeline-and-typed-ast, ADR-0142).</summary>
[<RequireQualifiedAccess>]
type LanguageObjectKind =
    | Report
    | Section
    | Page
    | Card
    | Filter
    | Diagram
    | Field
    | View
    | Rule
    | Module of kind: DashSpecModuleKind
    | Block of keyword: DashSpecBlockKeyword
    | Type
    | Port
    | Property
    | Clause
    | Operator
    | Subgrammar
    | Unit
    | Hotkey
    | Row

module LanguageObjectKind =

    let toKeyword (kind: LanguageObjectKind) : string =
        match kind with
        | LanguageObjectKind.Report -> "report"
        | LanguageObjectKind.Section -> "section"
        | LanguageObjectKind.Page -> "page"
        | LanguageObjectKind.Card -> "card"
        | LanguageObjectKind.Filter -> "filter"
        | LanguageObjectKind.Diagram -> "diagram"
        | LanguageObjectKind.Field -> "field"
        | LanguageObjectKind.View -> "view"
        | LanguageObjectKind.Rule -> "rule"
        | LanguageObjectKind.Module m -> $"module {DashSpecModuleKind.toKeyword m}"
        | LanguageObjectKind.Block b -> DashSpecBlockKeyword.toEndName b
        | LanguageObjectKind.Type -> "type"
        | LanguageObjectKind.Port -> "port"
        | LanguageObjectKind.Property -> "property"
        | LanguageObjectKind.Clause -> "clause"
        | LanguageObjectKind.Operator -> "operator"
        | LanguageObjectKind.Subgrammar -> "subgrammar"
        | LanguageObjectKind.Unit -> "unit"
        | LanguageObjectKind.Hotkey -> "hotkey"
        | LanguageObjectKind.Row -> "row"

    let toShortKeyword (kind: LanguageObjectKind) : string =
        match kind with
        | LanguageObjectKind.Module m -> DashSpecModuleKind.toKeyword m
        | _ -> toKeyword kind

    let isNavigableSymbol (kind: LanguageObjectKind) : bool =
        match kind with
        | LanguageObjectKind.Clause
        | LanguageObjectKind.Property
        | LanguageObjectKind.Field
        | LanguageObjectKind.Port
        | LanguageObjectKind.Row -> false
        | _ -> true

    let tryParse (raw: string) : LanguageObjectKind option =
        let tokens =
            DashSpec.Modeling.Parse.Lexing.DashSpecLexer.tokenize raw
            |> Seq.filter (fun t ->
                t.Kind <> DashSpec.Modeling.Parse.Lexing.TokenKind.Newline
                && t.Kind <> DashSpec.Modeling.Parse.Lexing.TokenKind.Eof)
            |> Seq.map (fun t -> t.Value.ToLowerInvariant())
            |> Seq.toList
        match tokens with
        | [ "module"; kw ] ->
            Some(LanguageObjectKind.Module(DashSpecModuleKind.ofKeyword kw false))
        | [ trimmed ] ->
            match trimmed with
            | "report" | "dashboard" -> Some LanguageObjectKind.Report
            | "section" | "tab" -> Some LanguageObjectKind.Section
            | "page" -> Some LanguageObjectKind.Page
            | "card" -> Some LanguageObjectKind.Card
            | "filter" -> Some LanguageObjectKind.Filter
            | "diagram" -> Some LanguageObjectKind.Diagram
            | "field" | "column" -> Some LanguageObjectKind.Field
            | "view" -> Some LanguageObjectKind.View
            | "rule" | "checker" -> Some LanguageObjectKind.Rule
            | "type" -> Some LanguageObjectKind.Type
            | "port" -> Some LanguageObjectKind.Port
            | "property" | "param" -> Some LanguageObjectKind.Property
            | "clause" -> Some LanguageObjectKind.Clause
            | "operator" -> Some LanguageObjectKind.Operator
            | "subgrammar" -> Some LanguageObjectKind.Subgrammar
            | "unit" -> Some LanguageObjectKind.Unit
            | "hotkey" -> Some LanguageObjectKind.Hotkey
            | "row" -> Some LanguageObjectKind.Row
            | _ -> None
        | _ -> None

    let ofRawKind (raw: string) : LanguageObjectKind =
        match tryParse raw with
        | Some k -> k
        | None ->
            match DashSpecBlockKeyword.tryOfName (raw.Trim()) with
            | Some bkw -> LanguageObjectKind.Block bkw
            | None -> LanguageObjectKind.Module(DashSpecModuleKind.ofKeyword (raw.Trim()) false)

/// <summary>Typed reference to a language object (`<kind>.<path>` or `<path>`), built directly from <see cref="DotSyntax"/>
/// with built-in case-insensitive equality and comparison across F# and C# (ADR-0142).</summary>
[<CustomEquality; CustomComparison>]
type LanguageObjectRef =
    { Kind: LanguageObjectKind option
      Path: DotSyntax }

    member this.LeafName = this.Path.MemberName

    member this.CanonicalKey : string =
        let p = this.Path.Text.ToLowerInvariant()
        match this.Kind with
        | Some k -> $"{(LanguageObjectKind.toShortKeyword k).ToLowerInvariant()}.{p}"
        | None -> p

    override this.ToString() =
        match this.Kind with
        | Some k -> $"{LanguageObjectKind.toShortKeyword k}.{this.Path.Text}"
        | None -> this.Path.Text

    override this.GetHashCode() =
        StringComparer.OrdinalIgnoreCase.GetHashCode(this.CanonicalKey)

    override this.Equals(obj: obj) =
        match obj with
        | :? LanguageObjectRef as other ->
            StringComparer.OrdinalIgnoreCase.Equals(this.CanonicalKey, other.CanonicalKey)
        | _ -> false

    interface IEquatable<LanguageObjectRef> with
        member this.Equals(other: LanguageObjectRef) =
            StringComparer.OrdinalIgnoreCase.Equals(this.CanonicalKey, other.CanonicalKey)

    interface IComparable<LanguageObjectRef> with
        member this.CompareTo(other: LanguageObjectRef) =
            StringComparer.OrdinalIgnoreCase.Compare(this.CanonicalKey, other.CanonicalKey)

    interface IComparable with
        member this.CompareTo(obj: obj) =
            match obj with
            | :? LanguageObjectRef as other ->
                StringComparer.OrdinalIgnoreCase.Compare(this.CanonicalKey, other.CanonicalKey)
            | _ -> 1

module LanguageObjectRef =

    let create (kind: LanguageObjectKind option) (path: DotSyntax) : LanguageObjectRef =
        { Kind = kind; Path = path }

    let ofKindAndId (kind: LanguageObjectKind) (id: string) : LanguageObjectRef =
        { Kind = Some kind; Path = DotSyntax.parse id }

    let ofId (id: string) : LanguageObjectRef =
        { Kind = None; Path = DotSyntax.parse id }

    let ofDotSyntax (dot: DotSyntax) : LanguageObjectRef =
        match dot.Segments with
        | [||] -> { Kind = None; Path = DotSyntax.Ident "" }
        | [| single |] -> { Kind = None; Path = DotSyntax.Ident single }
        | segs ->
            match LanguageObjectKind.tryParse segs.[0] with
            | Some kind -> { Kind = Some kind; Path = DotSyntax.ofSegments segs.[1..] }
            | None -> { Kind = None; Path = dot }

    let parse (raw: string) : LanguageObjectRef =
        ofDotSyntax (DotSyntax.parse raw)

type LanguageObjectRef with
    static member op_Implicit(raw: string) : LanguageObjectRef =
        LanguageObjectRef.parse raw

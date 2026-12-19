namespace DashSpec.Modeling.Parse.Syntax

open System.Collections.Generic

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
/// One chapter/page or sub-section in a <c>module documentation &lt;id&gt;</c> book (language/syntax/doc-comments-and-self-documenting-language).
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
/// First-class <c>module documentation &lt;id&gt;</c> compilation unit (language/syntax/doc-comments-and-self-documenting-language).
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

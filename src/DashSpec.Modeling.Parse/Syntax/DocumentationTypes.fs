namespace DashSpec.Modeling.Parse.Syntax

open System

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
/// during compilation (language/syntax/doc-comments-and-self-documenting-language, DASHSPEC-ADR-0142, DASHSPEC-ADR-0143).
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

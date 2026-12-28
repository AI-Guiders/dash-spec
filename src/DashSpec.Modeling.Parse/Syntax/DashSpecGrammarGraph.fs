namespace DashSpec.Modeling.Parse.Syntax

open DashSpec.Modeling.Parse.Lexing

/// <summary>
/// Declarative syntax grammar graph (language/syntax/declarative-syntax-grammar-graph):
/// defines container nesting rules and token-by-token line transitions over the typed <see cref="ParseTree"/>.
/// </summary>
module DashSpecGrammarGraph =

    let containerStarters scope = GrammarGraphContainerRules.containerStarters scope

    let propertyValueDomain propertyKey = GrammarGraphTransitions.propertyValueDomain propertyKey

    let lineTransitions scope lineTokens = GrammarGraphTransitions.lineTransitions scope lineTokens

    let describeExpectation exp = GrammarGraphTransitions.describeExpectation exp

    let diagnoseStatementTokens scope node = GrammarGraphTransitions.diagnoseStatementTokens scope node

    let private resolveScopeAndEnclosingBlock (tree: ParseTree) (caretOffset: int) : GrammarScope * BlockDeclarationSyntax option =
        let probe = max 0 (caretOffset - 1)
        let mutable scope = GrammarScope.Root
        let mutable enclosingBlock: BlockDeclarationSyntax option = None

        let rec walk (node: DashSpecAstNode) =
            let span = DashSpecAst.span node
            if (span.Start <= caretOffset && caretOffset <= span.End)
               || (span.Start <= probe && probe <= span.End) then
                match node with
                | DashSpecAstNode.ModuleDeclaration m when caretOffset > m.HeaderSpan.End ->
                    let kind =
                        match m.Directive with
                        | DashSpecModuleDirective.Dashboard _ -> DashSpecModuleKind.Dashboard
                        | DashSpecModuleDirective.Section _ -> DashSpecModuleKind.Section
                        | DashSpecModuleDirective.Module(k, _) -> k
                    scope <- GrammarScope.Module kind
                | DashSpecAstNode.BlockDeclaration b when caretOffset > b.HeaderSpan.End ->
                    let kw, blkId =
                        match b.Opener with
                        | DashSpecBlockOpener.Named(k, id) -> k, Some id
                        | DashSpecBlockOpener.Anonymous k -> k, None
                    scope <- GrammarScope.Block(kw, blkId, scope)
                    enclosingBlock <- Some b
                | _ -> ()

                for child in DashSpecAst.members node do
                    walk child

        walk tree.Root
        scope, enclosingBlock

    let private extractLineTokensAndPrefix (tree: ParseTree) (caretOffset: int) : SyntaxToken list * string =
        let text = tree.Text
        let clamped = max 0 (min caretOffset text.Length)
        let mutable lineStart = clamped
        while lineStart > 0 && text.[lineStart - 1] <> '\n' do
            lineStart <- lineStart - 1

        let lineTokens =
            tree.Tokens
            |> Array.filter (fun t ->
                t.Span.Start >= lineStart
                && t.Span.Start < clamped
                && t.LexKind <> TokenKind.LineComment
                && t.LexKind <> TokenKind.DocComment
                && t.LexKind <> TokenKind.BlockComment)
            |> Array.toList

        match List.rev lineTokens with
        | [] -> [], ""
        | last :: revRest ->
            if (last.LexKind = TokenKind.Ident || last.LexKind = TokenKind.Raw)
               && last.Span.Start < clamped
               && clamped <= last.Span.End then
                let len = max 0 (min (clamped - last.Span.Start) last.Text.Length)
                let prefix = if len <= 0 then "" else last.Text.[0 .. len - 1]
                List.rev revRest, prefix
            else
                lineTokens, ""

    /// Compute the active <see cref="GrammarScope"/>, current token prefix, and expected next tokens at <paramref name="caretOffset"/>.
    let expectedAt (tree: ParseTree) (caretOffset: int) : GrammarQueryResult =
        let scope, enclosingBlock = resolveScopeAndEnclosingBlock tree caretOffset
        let completedLineTokens, prefix = extractLineTokensAndPrefix tree caretOffset
        let expectations = lineTransitions scope completedLineTokens
        { Scope = scope
          EnclosingBlock = enclosingBlock
          Prefix = prefix
          Expectations = expectations }

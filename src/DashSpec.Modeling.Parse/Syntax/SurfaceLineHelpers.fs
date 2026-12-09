namespace DashSpec.Modeling.Parse.Syntax

open System
open DashSpec.Modeling.Parse.Lexing

module internal SurfaceLineHelpers =

    let significantTokens (tokens: Token list) =
        tokens
        |> List.filter (fun t ->
            t.Kind <> TokenKind.Newline
            && t.Kind <> TokenKind.Eof
            && t.Kind <> TokenKind.LineComment
            && t.Kind <> TokenKind.DocComment
            && t.Kind <> TokenKind.BlockComment)

    let tokenIndex (allTokens: Token[]) (token: Token) =
        allTokens |> Array.findIndex (fun t -> t.Start = token.Start && t.Kind = token.Kind)

    let lineSyntaxTokens (source: string) (allTokens: Token[]) (line: TokenReaderPhysicalLines.PhysicalLine) =
        line.Tokens
        |> List.map (fun token ->
            SyntaxTokenClassifier.toSyntaxToken source allTokens (tokenIndex allTokens token) token)
        |> Array.ofList

    let tryParseDotSyntax (tokens: Token list) : DotSyntax option =
        let filtered = significantTokens tokens

        if filtered.IsEmpty then
            None
        elif filtered |> List.forall (fun t -> t.Kind = TokenKind.Ident || t.Kind = TokenKind.Dot) then
            let joined = filtered |> List.map (fun t -> t.Value) |> String.concat ""
            if String.IsNullOrWhiteSpace joined || joined.StartsWith('.') || joined.EndsWith('.') then
                None
            else
                Some(DotSyntax.parse joined)
        else
            None

    let tryParseDottedName (tokens: Token list) =
        tryParseDotSyntax tokens |> Option.map (fun d -> d.Text)

    /// Strip trailing `}` on a single-line brace-closed property line (e.g. `transform use to_zone { zone = UTC+3 }`).
    let stripTrailingBraces (syntaxTokens: SyntaxToken[]) =
        let mutable endIdx = syntaxTokens.Length - 1
        while endIdx >= 0 && syntaxTokens.[endIdx].LexKind = TokenKind.RBrace do
            endIdx <- endIdx - 1
        if endIdx < 0 then [||]
        else syntaxTokens.[0 .. endIdx]

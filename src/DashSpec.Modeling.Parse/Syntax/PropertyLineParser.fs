namespace DashSpec.Modeling.Parse.Syntax

open System
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse.Lexing

module internal PropertyLineParser =

    let rec parseValue (toks: SyntaxToken[]) (fallbackText: string) : PropertyValueSyntax =
        if toks.Length = 0 then
            PropertyValueSyntax.Raw fallbackText
        elif toks.Length >= 3
             && toks.[toks.Length - 1].LexKind = TokenKind.String
             && toks.[toks.Length - 2].Keyword = Some DashSpecKeyword.As then
            let innerToks = toks.[0 .. toks.Length - 3]
            let innerText = innerToks |> Array.map (fun t -> t.Text) |> String.concat " "
            let title = toks.[toks.Length - 1].Value
            PropertyValueSyntax.Aliased(parseValue innerToks innerText, title)
        elif toks.Length >= 2
             && toks.[0].LexKind = TokenKind.LBracket
             && toks.[toks.Length - 1].LexKind = TokenKind.RBracket then
            let inner = toks.[1 .. toks.Length - 2]
            let items = ResizeArray<PropertyValueSyntax>()
            let cur = ResizeArray<SyntaxToken>()
            let mutable depth = 0
            for t in inner do
                if t.LexKind = TokenKind.LParen || t.LexKind = TokenKind.LBracket then
                    depth <- depth + 1
                    cur.Add t
                elif t.LexKind = TokenKind.RParen || t.LexKind = TokenKind.RBracket then
                    depth <- depth - 1
                    cur.Add t
                elif t.LexKind = TokenKind.Comma && depth = 0 then
                    if cur.Count > 0 then
                        let arr = cur.ToArray()
                        items.Add(parseValue arr (arr |> Array.map (fun x -> x.Text) |> String.concat ""))
                        cur.Clear()
                else
                    cur.Add t
            if cur.Count > 0 then
                let arr = cur.ToArray()
                items.Add(parseValue arr (arr |> Array.map (fun x -> x.Text) |> String.concat ""))
            PropertyValueSyntax.BracketList(items.ToArray())
        elif toks |> Array.exists (fun t -> t.LexKind = TokenKind.DotDot) then
            let idx = toks |> Array.findIndex (fun t -> t.LexKind = TokenKind.DotDot)
            let left = toks.[0 .. idx - 1]
            let right = toks.[idx + 1 ..]
            let leftText = left |> Array.map (fun x -> x.Text) |> String.concat ""
            let rightText = right |> Array.map (fun x -> x.Text) |> String.concat ""
            match DateRangeValue.tryParseBounds leftText rightText with
            | Result.Ok dr -> PropertyValueSyntax.DateRange dr
            | Result.Error _ ->
                PropertyValueSyntax.Range(
                    parseValue left leftText,
                    parseValue right rightText)
        elif toks |> Array.exists (fun t -> t.LexKind = TokenKind.Comma)
             && not (toks |> Array.exists (fun t -> t.LexKind = TokenKind.LParen)) then
            let items = ResizeArray<PropertyValueSyntax>()
            let cur = ResizeArray<SyntaxToken>()
            for t in toks do
                if t.LexKind = TokenKind.Comma then
                    if cur.Count > 0 then
                        let arr = cur.ToArray()
                        items.Add(parseValue arr (arr |> Array.map (fun x -> x.Text) |> String.concat " "))
                        cur.Clear()
                else
                    cur.Add t
            if cur.Count > 0 then
                let arr = cur.ToArray()
                items.Add(parseValue arr (arr |> Array.map (fun x -> x.Text) |> String.concat " "))
            PropertyValueSyntax.CommaList(items.ToArray())
        elif toks.Length >= 3
             && toks.[toks.Length - 1].LexKind = TokenKind.RParen
             && toks |> Array.exists (fun t -> t.LexKind = TokenKind.LParen) then
            let lpIdx = toks |> Array.findIndex (fun t -> t.LexKind = TokenKind.LParen)
            let fnToks = toks.[0 .. lpIdx - 1]
            let argToks = toks.[lpIdx + 1 .. toks.Length - 2]
            if fnToks.Length > 0 && fnToks |> Array.forall (fun t -> t.LexKind = TokenKind.Ident || t.LexKind = TokenKind.Dot) then
                let fnPath = DotSyntax.parse (fnToks |> Array.map (fun t -> t.Text) |> String.concat "")
                let args =
                    if argToks.Length = 0 then [||]
                    else [| parseValue argToks (argToks |> Array.map (fun t -> t.Text) |> String.concat "") |]
                PropertyValueSyntax.Call(fnPath, args)
            else
                PropertyValueSyntax.Raw fallbackText
        elif toks.Length = 1 then
            let t = toks.[0]
            match t.LexKind with
            | TokenKind.String ->
                PropertyValueSyntax.StringLiteral t.Value
            | TokenKind.HexColor ->
                match HexColorValue.tryParse t.Text with
                | Result.Ok c -> PropertyValueSyntax.HexColor c
                | Result.Error _ -> PropertyValueSyntax.Raw fallbackText
            | TokenKind.TimeShift ->
                match TimeShiftValue.tryParse t.Text with
                | Result.Ok s -> PropertyValueSyntax.TimeShift s
                | Result.Error _ -> PropertyValueSyntax.Raw fallbackText
            | TokenKind.IanaZone ->
                match IanaZoneValue.tryParse t.Text with
                | Result.Ok z -> PropertyValueSyntax.IanaZone z
                | Result.Error _ -> PropertyValueSyntax.Raw fallbackText
            | TokenKind.RelativeDay ->
                match RelativeDayValue.tryParse t.Text with
                | Result.Ok r -> PropertyValueSyntax.RelativeDay r
                | Result.Error _ -> PropertyValueSyntax.Raw fallbackText
            | TokenKind.Ident ->
                let txt = t.Text
                match txt.ToLowerInvariant() with
                | "true" -> PropertyValueSyntax.Boolean true
                | "false" -> PropertyValueSyntax.Boolean false
                | "today" -> PropertyValueSyntax.DateBound DateBoundValue.Today
                | _ ->
                    match Int64.TryParse(txt, Globalization.NumberStyles.Integer, Globalization.CultureInfo.InvariantCulture) with
                    | true, i -> PropertyValueSyntax.Integer i
                    | false, _ ->
                        match Decimal.TryParse(txt, Globalization.NumberStyles.Number, Globalization.CultureInfo.InvariantCulture) with
                        | true, d -> PropertyValueSyntax.Decimal d
                        | false, _ ->
                            match DateBoundValue.tryParse txt with
                            | Result.Ok b -> PropertyValueSyntax.DateBound b
                            | Result.Error _ -> PropertyValueSyntax.Member(DotSyntax.Ident txt)
            | _ -> PropertyValueSyntax.Raw fallbackText
        elif toks |> Array.forall (fun t -> t.LexKind = TokenKind.Ident || t.LexKind = TokenKind.Dot) then
            PropertyValueSyntax.Member(DotSyntax.parse (toks |> Array.map (fun t -> t.Text) |> String.concat ""))
        else
            PropertyValueSyntax.Raw fallbackText

    let tryParsePropertyLine (syntaxTokens: SyntaxToken[]) =
        let nonTrivia =
            syntaxTokens
            |> Array.filter (fun t ->
                t.LexKind <> TokenKind.LineComment
                && t.LexKind <> TokenKind.DocComment
                && t.LexKind <> TokenKind.BlockComment)
            |> SurfaceLineHelpers.stripTrailingBraces

        match nonTrivia |> Array.tryFindIndex (fun t -> t.LexKind = TokenKind.Eq) with
        | Some eqIdx when eqIdx > 0 && eqIdx < nonTrivia.Length - 1 ->
            let keyTokens = nonTrivia.[0 .. eqIdx - 1]
            let eqToken = nonTrivia.[eqIdx]
            let valueTokens = nonTrivia.[eqIdx + 1 ..]

            let validKey =
                (keyTokens |> Array.forall (fun t -> t.LexKind = TokenKind.Ident || t.LexKind = TokenKind.Dot))
                || (keyTokens.Length = 1 && keyTokens.[0].LexKind = TokenKind.String)

            if validKey then
                // language/syntax/unified-graph-pipeline-and-typed-ast: one property per line — a second `=` on the line is
                // a multi-assignment, which stays an untyped Line for diagnostics.
                let valueHasAssignment =
                    valueTokens
                    |> Array.exists (fun t -> t.LexKind = TokenKind.Eq)

                if valueHasAssignment then
                    None
                else
                    let key = keyTokens |> Array.map (fun t -> t.Text) |> String.concat ""
                    let sb = System.Text.StringBuilder()
                    for idx in 0 .. valueTokens.Length - 1 do
                        let cur = valueTokens.[idx].Text
                        if idx > 0 then
                            let prev = valueTokens.[idx - 1].Text
                            if cur <> "," && cur <> "/" && prev <> "/" then
                                sb.Append(' ') |> ignore
                        sb.Append(cur) |> ignore
                    let valueText = sb.ToString()
                    Some(key, valueText, keyTokens, eqToken, valueTokens)
            else
                None
        | _ -> None

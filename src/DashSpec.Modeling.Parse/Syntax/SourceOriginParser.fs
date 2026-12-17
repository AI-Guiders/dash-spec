namespace DashSpec.Modeling.Parse.Syntax

open System
open DashSpec.Modeling.Parse.Lexing

module internal SourceOriginParser =

    /// <summary>Parse a `from view|sql|xlsx …` body clause into <see cref="SourceOriginSyntax"/>.</summary>
    let tryParseFromOrigin (afterFrom: Token list) : SourceOriginSyntax option =
        match afterFrom with
        | { Kind = TokenKind.Ident; Value = kind } :: rest ->
            match kind.ToLowerInvariant(), rest with
            | "view", _ ->
                SurfaceLineHelpers.tryParseDottedName rest
                |> Option.map (fun viewName -> SourceOriginSyntax.Leaf(SourceLeafKindSyntax.View, viewName, None))
            | "sql", { Kind = TokenKind.Ident; Value = mode } :: sqlRest ->
                match mode.ToLowerInvariant(), sqlRest with
                | "query", [ { Kind = TokenKind.String | TokenKind.Raw; Value = body } ] ->
                    Some(SourceOriginSyntax.Leaf(SourceLeafKindSyntax.SqlQuery, body, None))
                | "file", [ { Kind = TokenKind.String; Value = path } ] ->
                    Some(SourceOriginSyntax.Leaf(SourceLeafKindSyntax.SqlFile, path, None))
                | _ -> None
            | "xlsx", { Kind = TokenKind.Ident; Value = fileKw } :: { Kind = TokenKind.String; Value = path } :: xlsxRest
                when String.Equals(fileKw, "file", StringComparison.OrdinalIgnoreCase) ->
                match xlsxRest with
                | [] -> Some(SourceOriginSyntax.Leaf(SourceLeafKindSyntax.Xlsx, path, None))
                | [ { Kind = TokenKind.Ident; Value = sheetKw }; { Kind = TokenKind.String; Value = sheet } ]
                    when String.Equals(sheetKw, "sheet", StringComparison.OrdinalIgnoreCase) ->
                    Some(SourceOriginSyntax.Leaf(SourceLeafKindSyntax.Xlsx, path, Some sheet))
                | _ -> None
            | _ -> None
        | _ -> None

    /// <summary>Parse a header `= Origin(…)` expression on a `source` block opener into <see cref="SourceOriginSyntax"/>.</summary>
    let tryParseHeaderOriginExpr (tokensAfterEq: Token list) : SourceOriginSyntax option =
        let exprTokens =
            tokensAfterEq
            |> List.takeWhile (fun t -> t.Kind <> TokenKind.LBrace)

        match exprTokens with
        | { Kind = TokenKind.Ident; Value = ctor } :: { Kind = TokenKind.LParen } :: innerWithClose ->
            match List.rev innerWithClose with
            | { Kind = TokenKind.RParen } :: revArgs ->
                let argsTokens = List.rev revArgs
                match ctor.ToLowerInvariant(), argsTokens with
                | "view", _ ->
                    SurfaceLineHelpers.tryParseDottedName argsTokens
                    |> Option.map (fun viewName -> SourceOriginSyntax.Leaf(SourceLeafKindSyntax.View, viewName, None))
                | "sqlquery", [ { Kind = TokenKind.String | TokenKind.Raw; Value = body } ] ->
                    Some(SourceOriginSyntax.Leaf(SourceLeafKindSyntax.SqlQuery, body, None))
                | "sqlfile", [ { Kind = TokenKind.Ident | TokenKind.String; Value = path } ] ->
                    Some(SourceOriginSyntax.Leaf(SourceLeafKindSyntax.SqlFile, path, None))
                | "xlsx", [ { Kind = TokenKind.Ident | TokenKind.String; Value = path } ] ->
                    Some(SourceOriginSyntax.Leaf(SourceLeafKindSyntax.Xlsx, path, None))
                | "sink", [ { Kind = TokenKind.Ident | TokenKind.String; Value = sinkId } ] ->
                    Some(SourceOriginSyntax.Leaf(SourceLeafKindSyntax.Sink, sinkId, None))
                | ("innerjoin" | "leftjoin" | "rightjoin" | "fulljoin" | "unionall" as op),
                  [ { Kind = TokenKind.Ident; Value = left }; { Kind = TokenKind.Comma }; { Kind = TokenKind.Ident; Value = right } ] ->
                    let compositeKind =
                        match op with
                        | "innerjoin" -> CompositeOriginKindSyntax.InnerJoin
                        | "leftjoin" -> CompositeOriginKindSyntax.LeftJoin
                        | "rightjoin" -> CompositeOriginKindSyntax.RightJoin
                        | "fulljoin" -> CompositeOriginKindSyntax.FullJoin
                        | _ -> CompositeOriginKindSyntax.UnionAll
                    Some(SourceOriginSyntax.Composite(compositeKind, left, right))
                | _ -> None
            | _ -> None
        | _ -> None

    /// <summary>Extract optional `: RowType` and `= Origin(…)` from a `source <id>` opener line.</summary>
    let parseSourceHeaderMetadata (tokens: Token list) : string option * SourceOriginSyntax option * bool =
        let sigTokens =
            SurfaceLineHelpers.significantTokens tokens
            |> List.takeWhile (fun t -> t.Kind <> TokenKind.LBrace)

        match sigTokens with
        | { Kind = TokenKind.Ident; Value = kw } :: { Kind = TokenKind.Ident; Value = _sourceId } :: afterId
            when String.Equals(kw, "source", StringComparison.OrdinalIgnoreCase) ->
            let typeAnnotation, afterAnnotation, annotationOk =
                match afterId with
                | { Kind = TokenKind.Colon } :: { Kind = TokenKind.Ident; Value = rowType } :: rest ->
                    Some rowType, rest, true
                | { Kind = TokenKind.Colon } :: _ ->
                    None, [], false
                | _ ->
                    None, afterId, true

            if not annotationOk then
                None, None, false
            else
                match afterAnnotation with
                | [] -> typeAnnotation, None, true
                | { Kind = TokenKind.Eq } :: originTokens ->
                    match tryParseHeaderOriginExpr originTokens with
                    | Some origin -> typeAnnotation, Some origin, true
                    | None -> typeAnnotation, None, false
                | _ -> typeAnnotation, None, false
        | _ -> None, None, true

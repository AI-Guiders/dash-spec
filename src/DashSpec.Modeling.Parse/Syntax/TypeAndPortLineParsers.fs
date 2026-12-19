namespace DashSpec.Modeling.Parse.Syntax

open System
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse.Lexing

module internal TypeAndPortLineParsers =

    let private (|Kw|_|) (t: Token) =
        if t.Kind = TokenKind.Ident then DashSpecKeyword.tryParse t.Value else None

    let private splitTypeFieldTrailing (tokens: Token list) : Token list * bool =
        let nameTokens =
            tokens
            |> List.takeWhile (fun t ->
                match t with
                | Kw DashSpecKeyword.As -> false
                | { Kind = TokenKind.Ident; Value = kw } when String.Equals(kw, "format", StringComparison.OrdinalIgnoreCase) -> false
                | { Kind = TokenKind.Ident }
                | { Kind = TokenKind.Dot } -> true
                | _ -> false)
        let trailing = tokens |> List.skip nameTokens.Length
        let rec checkTrailing (rest: Token list) =
            match rest with
            | [] -> true
            | Kw DashSpecKeyword.As :: { Kind = TokenKind.String } :: tail ->
                checkTrailing tail
            | { Kind = TokenKind.Ident; Value = kw } :: { Kind = TokenKind.Eq } :: { Kind = TokenKind.String | TokenKind.Ident } :: tail
                when (match kw.ToLowerInvariant() with "format" | "label" -> true | _ -> false) ->
                checkTrailing tail
            | _ -> false
        nameTokens, checkTrailing trailing

    let tryParseTypeFieldLine (tokens: Token list) : (bool * DashType * string) option =
        let sigTokens = SurfaceLineHelpers.significantTokens tokens

        let optional, afterOpt =
            match sigTokens with
            | Kw DashSpecKeyword.Optional :: rest -> true, rest
            | _ -> false, sigTokens

        match afterOpt with
        | Kw DashSpecKeyword.Array :: { Kind = TokenKind.Ident; Value = elemName } :: { Kind = TokenKind.Ident; Value = lenText } :: restTokens ->
            let nameTokens, trailingOk = splitTypeFieldTrailing restTokens
            match DashPrimitive.tryParseFieldKeyword elemName, Int32.TryParse lenText, SurfaceLineHelpers.tryParseDottedName nameTokens with
            | Some elem, (true, len), Some fieldName when len > 0 && trailingOk ->
                Some(optional, DashType.FixedArray(elem, len), fieldName)
            | _ -> None
        | { Kind = TokenKind.Ident; Value = typeName } :: restTokens when not restTokens.IsEmpty ->
            let nameTokens, trailingOk = splitTypeFieldTrailing restTokens
            match SurfaceLineHelpers.tryParseDottedName nameTokens with
            | Some fieldName when trailingOk ->
                let dashType =
                    match DashPrimitive.tryParseFieldKeyword typeName with
                    | Some prim -> DashType.Primitive prim
                    | None -> DashType.Named typeName
                Some(optional, dashType, fieldName)
            | _ -> None
        | _ -> None

    /// <summary>Ports-block member line (language/syntax/unified-graph-pipeline-and-typed-ast): `input|output [stream|scalar] name: type`,
    /// `param name: type [= default] [bind column]`.</summary>
    let tryParsePortLine (tokens: Token list) : (PortDeclRole * PortShapeSyntax option * string * string option * string option * string option) option =
        let sigTokens = SurfaceLineHelpers.significantTokens tokens

        let isDotted (segment: Token list) =
            not segment.IsEmpty
            && segment |> List.forall (fun t -> t.Kind = TokenKind.Ident || t.Kind = TokenKind.Dot)

        let (|Kw|_|) (t: Token) =
            if t.Kind = TokenKind.Ident then DashSpecKeyword.tryParse t.Value else None

        match sigTokens with
        | (Kw DashSpecKeyword.Input | Kw DashSpecKeyword.Output | Kw DashSpecKeyword.Param) as roleTok :: rest ->
            let roleEnum, isParam =
                match roleTok with
                | Kw DashSpecKeyword.Param -> PortDeclRole.PortParam, true
                | Kw DashSpecKeyword.Output -> PortDeclRole.PortOutput, false
                | _ -> PortDeclRole.PortInput, false

            let shape, afterShape =
                match rest with
                | Kw DashSpecKeyword.Stream :: tail -> Some PortShapeSyntax.Stream, tail
                | Kw DashSpecKeyword.Scalar :: tail -> Some PortShapeSyntax.Scalar, tail
                | _ -> None, rest

            match afterShape with
            | { Kind = TokenKind.Ident; Value = portName } :: { Kind = TokenKind.Colon } :: valueRest
                when not (String.IsNullOrWhiteSpace portName) ->
                let valueRestAfterRows =
                    match valueRest with
                    | { Kind = TokenKind.Ident; Value = r } :: tail when String.Equals(r, "rows", StringComparison.OrdinalIgnoreCase) -> tail
                    | _ -> valueRest

                let valueTypeTokens = valueRestAfterRows |> List.takeWhile (fun t -> t.Kind = TokenKind.Ident || t.Kind = TokenKind.Dot)
                let trailing = valueRestAfterRows |> List.skip valueTypeTokens.Length

                if not (isDotted valueTypeTokens) then
                    None
                else
                    let valueType = valueTypeTokens |> List.map (fun t -> t.Value) |> String.concat ""
                    let mutable defaultValue = None
                    let mutable columnBinding = None
                    let mutable validTrailing = true

                    if isParam then
                        let readDottedFrom (rest: Token list) =
                            let columnTokens = rest |> List.takeWhile (fun t -> t.Kind = TokenKind.Ident || t.Kind = TokenKind.Dot)
                            let afterCol = rest |> List.skip columnTokens.Length
                            let column = columnTokens |> List.map (fun t -> t.Value) |> String.concat ""

                            if isDotted columnTokens && afterCol.IsEmpty then Some column else None

                        match trailing with
                        | [] -> ()
                        | { Kind = TokenKind.Eq } :: afterEq ->
                            match afterEq with
                            | { Kind = TokenKind.String; Value = s } :: bindRest ->
                                defaultValue <- Some s
                                match bindRest with
                                | [] -> ()
                                | { Kind = TokenKind.Ident; Value = b } :: columnRest
                                    when String.Equals(b, "bind", StringComparison.OrdinalIgnoreCase) ->
                                    match readDottedFrom columnRest with
                                    | Some col -> columnBinding <- Some col
                                    | None -> validTrailing <- false
                                | _ -> validTrailing <- false
                            | { Kind = TokenKind.Ident; Value = w } :: bindRest ->
                                defaultValue <- Some w
                                match bindRest with
                                | [] -> ()
                                | { Kind = TokenKind.Ident; Value = b } :: columnRest
                                    when String.Equals(b, "bind", StringComparison.OrdinalIgnoreCase) ->
                                    match readDottedFrom columnRest with
                                    | Some col -> columnBinding <- Some col
                                    | None -> validTrailing <- false
                                | _ -> validTrailing <- false
                            | _ -> validTrailing <- false
                        | { Kind = TokenKind.Ident; Value = b } :: columnRest
                            when String.Equals(b, "bind", StringComparison.OrdinalIgnoreCase) ->
                            match readDottedFrom columnRest with
                            | Some col -> columnBinding <- Some col
                            | None -> validTrailing <- false
                        | _ -> validTrailing <- false
                    elif not trailing.IsEmpty then
                        validTrailing <- false

                    if validTrailing then
                        Some(roleEnum, shape, portName, Some valueType, defaultValue, columnBinding)
                    else
                        None
            | _ -> None
        | _ -> None

namespace DashSpec.Modeling.Parse.Syntax

open System
open DashSpec.Modeling.Parse.Lexing

module internal ClauseAndFlowLineParsers =

    let private tryParseScopeSyntax (raw: string) : LayoutScopeSyntax option =
        match raw.Trim().ToLowerInvariant() with
        | "toolbar" -> Some LayoutScopeSyntax.Toolbar
        | "section" -> Some LayoutScopeSyntax.Section
        | "page" -> Some LayoutScopeSyntax.Page
        | "card" -> Some LayoutScopeSyntax.Card
        | "host" -> Some LayoutScopeSyntax.Host
        | "row" -> Some LayoutScopeSyntax.Row
        | "slot" -> Some LayoutScopeSyntax.Slot
        | _ -> None

    /// <summary>Positional clause line (language/syntax/unified-graph-pipeline-and-typed-ast): dispatches `namespace`, `scope`, `use`,
    /// `from`, `default input|output`, and positional directives (`rows`, `catalog`, `entry`, `layout`)
    /// into structured <see cref="ClauseKind"/> variants.</summary>
    let private positionalDirectives =
        set [ "rows"; "catalog"; "entry"; "layout" ]

    let tryParseClauseLine (tokens: Token list) : ClauseKind option =
        let sigTokens = SurfaceLineHelpers.significantTokens tokens

        if sigTokens |> List.exists (fun t -> t.Kind = TokenKind.Eq) then
            None
        else
            let (|Kw|_|) (t: Token) =
                if t.Kind = TokenKind.Ident then DashSpecKeyword.tryParse t.Value else None

            match sigTokens with
            | Kw DashSpecKeyword.Namespace :: rest ->
                SurfaceLineHelpers.tryParseDottedName rest |> Option.map ClauseKind.NamespaceClause
            | [ Kw DashSpecKeyword.Scope; { Kind = TokenKind.Ident; Value = scopeKind } ] ->
                tryParseScopeSyntax scopeKind |> Option.map ClauseKind.ScopeClause
            | [ Kw DashSpecKeyword.Use; { Kind = TokenKind.Ident; Value = target } ] ->
                Some(ClauseKind.UsePresetClause target)
            | [ Kw DashSpecKeyword.Use; { Kind = TokenKind.Ident; Value = useKind }; { Kind = TokenKind.Ident; Value = target } ] ->
                if String.Equals(useKind, "provider", StringComparison.OrdinalIgnoreCase) then
                    let binding =
                        if String.Equals(target, "infer", StringComparison.OrdinalIgnoreCase) then
                            ProviderBindingSyntax.Infer
                        else
                            ProviderBindingSyntax.Named target
                    Some(ClauseKind.UseProviderClause binding)
                else
                    Some(ClauseKind.UseClause(useKind.ToLowerInvariant(), target))
            | Kw DashSpecKeyword.From :: rest ->
                SourceOriginParser.tryParseFromOrigin rest |> Option.map ClauseKind.FromClause
            | [ Kw DashSpecKeyword.Default; Kw DashSpecKeyword.Input; { Kind = TokenKind.Ident; Value = portName } ] ->
                Some(ClauseKind.DefaultPortClause(PortDirection.Input, portName))
            | [ Kw DashSpecKeyword.Default; Kw DashSpecKeyword.Output; { Kind = TokenKind.Ident; Value = portName } ] ->
                Some(ClauseKind.DefaultPortClause(PortDirection.Output, portName))
            | { Kind = TokenKind.Ident; Value = kw } :: rest
                when positionalDirectives.Contains(kw.ToLowerInvariant()) && not rest.IsEmpty ->
                let args = rest |> List.map (fun t -> t.Value) |> Array.ofList
                Some(ClauseKind.DirectiveClause(kw.ToLowerInvariant(), args))
            | _ -> None

    /// <summary>Flow-link line (language/syntax/unified-graph-pipeline-and-typed-ast): `producer [outPort] -> [inPort] consumer` —
    /// the left side is endpoint-then-port, the right side is port-then-endpoint.</summary>
    let tryParseFlowLinkLine (tokens: Token list) : (string * string option * string * string option) option =
        match tokens |> List.tryFindIndex (fun t -> t.Kind = TokenKind.FlowArrow) with
        | None -> None
        | Some _ ->
            let readDotted (segment: Token list) =
                let identTokens = segment |> List.takeWhile (fun t -> t.Kind = TokenKind.Ident || t.Kind = TokenKind.Dot)

                if identTokens.IsEmpty then
                    None
                elif (List.last identTokens).Kind = TokenKind.Dot then
                    None
                else
                    Some(identTokens |> List.map (fun t -> t.Value) |> String.concat "", segment |> List.skip identTokens.Length)

            let readBracketPort (segment: Token list) =
                match segment with
                | { Kind = TokenKind.LBracket } :: rest ->
                    match readDotted rest with
                    | Some(portName, { Kind = TokenKind.RBracket } :: afterBracket) ->
                        Some(portName, afterBracket)
                    | _ -> None
                | _ -> None

            let readLeft (segment: Token list) =
                match readDotted segment with
                | None -> None
                | Some(nodeName, []) -> Some(nodeName, None)
                | Some(nodeName, afterIdents) ->
                    match readBracketPort afterIdents with
                    | Some(port, []) -> Some(nodeName, Some port)
                    | _ -> None

            let readRight (segment: Token list) =
                match segment with
                | { Kind = TokenKind.LBracket } :: _ ->
                    match readBracketPort segment with
                    | Some(port, rest) ->
                        match readDotted rest with
                        | Some(nodeName, []) -> Some(nodeName, Some port)
                        | _ -> None
                    | None -> None
                | _ ->
                    match readDotted segment with
                    | Some(nodeName, []) -> Some(nodeName, None)
                    | _ -> None

            let sigTokens = SurfaceLineHelpers.significantTokens tokens
            match sigTokens |> List.tryFindIndex (fun t -> t.Kind = TokenKind.FlowArrow) with
            | None -> None
            | Some sigArrowIdx ->
                let leftSide, rightWithArrow = sigTokens |> List.splitAt sigArrowIdx
                let rightSide = rightWithArrow |> List.skip 1

                match readLeft leftSide, readRight rightSide with
                | Some(fromNode, fromPort), Some(toNode, toPort) -> Some(fromNode, fromPort, toNode, toPort)
                | _ -> None

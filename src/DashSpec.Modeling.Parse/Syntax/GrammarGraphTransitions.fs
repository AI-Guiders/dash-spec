namespace DashSpec.Modeling.Parse.Syntax

open System
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse.Diagram
open DashSpec.Modeling.Parse.Lexing

module internal GrammarGraphTransitions =

    let private kw word detail = GrammarExpectation.Keyword(word, detail)

    let propertyValueDomain (propertyKey: string) : GrammarExpectation list =
        match propertyKey.Trim().ToLowerInvariant() with
        | "flows" | "flow" ->
            [ GrammarExpectation.SymbolRef(GrammarSymbolKind.UnitOfKind "flow") ]
        | "palette" ->
            [ GrammarExpectation.SymbolRef(GrammarSymbolKind.UnitOfKind "palette") ]
        | "bind" ->
            [ GrammarExpectation.SymbolRef GrammarSymbolKind.DeclaredFilter ]
        | "widget" ->
            [ GrammarExpectation.ValueDomain("widget", [ "combobox"; "chips"; "select"; "day"; "range" ]) ]
        | "density" ->
            [ GrammarExpectation.ValueDomain("density", [ "compact"; "comfortable"; "inline"; "collapsed" ]) ]
        | "size" | "width" ->
            [ GrammarExpectation.ValueDomain(propertyKey, [ "content"; "fill" ]) ]
        | "column_size" ->
            [ GrammarExpectation.ValueDomain("column_size", [ "content"; "header"; "cells"; "fill" ]) ]
        | "align" ->
            [ GrammarExpectation.ValueDomain("align", [ "left"; "center"; "right" ]) ]
        | "grid_lines" ->
            [ GrammarExpectation.ValueDomain("grid_lines", [ "both"; "x"; "y"; "none" ]) ]
        | "markers" ->
            [ GrammarExpectation.ValueDomain("markers", [ "true"; "false" ]) ]
        | "legend" ->
            [ GrammarExpectation.ValueDomain("legend", [ "bottom"; "top"; "left"; "right"; "none" ]) ]
        | "orientation" ->
            [ GrammarExpectation.ValueDomain("orientation", [ "horizontal"; "vertical" ]) ]
        | "color_scheme" ->
            [ GrammarExpectation.ValueDomain("color_scheme", [ "dark"; "light"; "contrast" ]) ]
        | "render" ->
            [ GrammarExpectation.ValueDomain("render", [ "radzen"; "echarts" ]) ]
        | "sqldialect" | "sql_dialect" ->
            [ GrammarExpectation.ValueDomain("sqldialect", [ "tsql"; "postgres"; "sqlite" ]) ]
        | "time_zone" | "timezone" | "time_basis" ->
            [ GrammarExpectation.ValueDomain(propertyKey, [ "utc"; "local" ]) ]
        | "provider" | "provider_default" | "default_provider" ->
            [ GrammarExpectation.ValueDomain(propertyKey, [ "infer"; "sqlserver"; "postgres" ]) ]
        | "type_effect" ->
            [ GrammarExpectation.ValueDomain("type_effect", [ "identity"; "projection"; "extend"; "compose"; "require_equal"; "opaque" ]) ]
        | "locality" ->
            [ GrammarExpectation.ValueDomain("locality", [ "database"; "runtime" ]) ]
        | "symbols" | "category" ->
            [ GrammarExpectation.ValueDomain("symbols", [ "units"; "transforms"; "presentations"; "templates"; "types"; "hotkeys"; "monitoring"; "rules"; "workspace"; "all" ]) ]
        | "notation" ->
            [ GrammarExpectation.ValueDomain("notation", [ "auto"; "key-gesture"; "vim"; "neovim-kbd"; "emacs-kbd" ]) ]
        | "kind" ->
            [ GrammarExpectation.ValueDomain("kind", [ "report"; "doc" ]) ]
        | "scroll" | "scroll_mode" ->
            [ GrammarExpectation.ValueDomain("scroll", [ "independent"; "page" ]) ]
        | "article_style" | "sections" ->
            [ GrammarExpectation.ValueDomain("article_style", [ "prose"; "cards" ]) ]
        | "role" ->
            [ GrammarExpectation.ValueDomain("role", [ "declaration"; "consumer"; "root" ]) ]
        | "severity" ->
            [ GrammarExpectation.ValueDomain("severity", [ "error"; "warning"; "info" ]) ]
        | "group_by" | "groupby" ->
            [ GrammarExpectation.ValueDomain("group_by", [ "role"; "locality"; "severity"; "kind"; "namespace"; "none" ]) ]
        | "single" | "stacked" | "fill" | "sticky" | "fold" | "collapse_duplicate" | "topbar" | "settings" | "requires_block" ->
            [ GrammarExpectation.ValueDomain(propertyKey, [ "true"; "false" ]) ]
        | "apply" | "mode" ->
            [ GrammarExpectation.ValueDomain(propertyKey, [ "auto"; "manual" ]) ]
        | _ -> []

    let lineTransitions (scope: GrammarScope) (lineTokens: SyntaxToken list) : GrammarExpectation list =
        match lineTokens with
        | [] -> GrammarGraphContainerRules.containerStarters scope
        | tokens ->
            let lastTok = List.last tokens
            let secondLastTok = if tokens.Length >= 2 then Some tokens.[tokens.Length - 2] else None
            let eqIdx = tokens |> List.tryFindIndex (fun t -> t.LexKind = TokenKind.Eq)

            match eqIdx with
            | Some idx when idx > 0 ->
                match tokens.[0].Keyword with
                | Some(DashSpecKeyword.Block DashSpecBlockKeyword.Source) ->
                    [ kw "View" "View(\"schema.view\")"
                      kw "SqlFile" "SqlFile(\"path.sql\")"
                      kw "SqlQuery" "SqlQuery(\"SELECT ...\")"
                      kw "Xlsx" "Xlsx(\"file.xlsx\")"
                      kw "Sink" "Sink(sink_id)"
                      kw "InnerJoin" "InnerJoin(left, right)"
                      kw "LeftJoin" "LeftJoin(left, right)"
                      kw "RightJoin" "RightJoin(left, right)"
                      kw "FullJoin" "FullJoin(left, right)"
                      kw "UnionAll" "UnionAll(left, right)" ]
                | _ ->
                    let keyName = tokens |> List.take idx |> List.map (fun t -> t.Text) |> String.concat ""
                    propertyValueDomain keyName
            | _ ->
                if lastTok.LexKind = TokenKind.Colon
                   || (secondLastTok.IsSome && secondLastTok.Value.LexKind = TokenKind.Colon) then
                    [ GrammarExpectation.SymbolRef GrammarSymbolKind.RowType ]
                elif tokens |> List.exists (fun t -> t.LexKind = TokenKind.FlowArrow) then
                    if GrammarGraphContainerRules.isFlowModuleScope scope then
                        [ GrammarExpectation.SymbolRef GrammarSymbolKind.DeclaredFlowNode ]
                    else
                        [ kw "__diagram__" "Card implicit diagram slot"
                          GrammarExpectation.SymbolRef GrammarSymbolKind.DeclaredCard ]
                else
                    let kwPattern =
                        tokens
                        |> List.map (fun t ->
                            match t.Keyword with
                            | Some k -> Choice1Of2 k
                            | None -> Choice2Of2(t.Text.ToLowerInvariant()))

                    match scope, kwPattern with
                    | _, [ Choice1Of2 DashSpecKeyword.Module ] ->
                        [ GrammarExpectation.UnitKindKeyword ]
                    | GrammarScope.Block(blkKw, _, _), [ Choice1Of2 DashSpecKeyword.End ] ->
                        [ GrammarExpectation.ClosingKeyword(DashSpecBlockKeyword.toEndName blkKw) ]
                    | GrammarScope.Module modKind, [ Choice1Of2 DashSpecKeyword.End ] ->
                        [ GrammarExpectation.ClosingKeyword(DashSpecModuleKind.toKeyword modKind) ]
                    | _, [ Choice1Of2 DashSpecKeyword.Import ] ->
                        [ GrammarExpectation.ImportKindKeyword ]
                    | _, [ Choice1Of2 DashSpecKeyword.Import; _ ] ->
                        [ kw "from" "from <Namespace>" ]
                    | _, Choice1Of2 DashSpecKeyword.Import :: _ :: Choice1Of2 DashSpecKeyword.From :: _ ->
                        [ GrammarExpectation.SymbolRef GrammarSymbolKind.Namespace ]
                    | GrammarScope.Block(DashSpecBlockKeyword.Source, _, _), [ Choice1Of2 DashSpecKeyword.From ] ->
                        [ kw "view" "from view <schema.view>"
                          kw "sql" "from sql file | query"
                          kw "xlsx" "from xlsx file" ]
                    | GrammarScope.Block(DashSpecBlockKeyword.Source, _, _), [ Choice1Of2 DashSpecKeyword.From; Choice2Of2 "sql" ] ->
                        [ kw "file" "from sql file \"path.sql\""
                          kw "query" "from sql query \"SELECT ...\"" ]
                    | _, [ Choice1Of2 DashSpecKeyword.From ] ->
                        [ GrammarExpectation.SymbolRef GrammarSymbolKind.Namespace ]
                    | _, [ Choice1Of2 DashSpecKeyword.From; _ ] ->
                        [ kw "import" "import <kind>" ]
                    | _, [ Choice1Of2 DashSpecKeyword.From; _; Choice1Of2 DashSpecKeyword.Import ] ->
                        [ GrammarExpectation.ImportKindKeyword ]
                    | GrammarScope.Block(DashSpecBlockKeyword.Ports, _, _), [ Choice1Of2 DashSpecKeyword.Default ] ->
                        [ kw "input" "Default input port"
                          kw "output" "Default output port" ]
                    | GrammarScope.Block(DashSpecBlockKeyword.Ports, _, _), [ Choice1Of2 DashSpecKeyword.Default; Choice1Of2 DashSpecKeyword.Input ] ->
                        [ GrammarExpectation.SymbolRef(GrammarSymbolKind.DeclaredPort PortDeclRole.PortInput) ]
                    | GrammarScope.Block(DashSpecBlockKeyword.Ports, _, _), [ Choice1Of2 DashSpecKeyword.Default; Choice1Of2 DashSpecKeyword.Output ] ->
                        [ GrammarExpectation.SymbolRef(GrammarSymbolKind.DeclaredPort PortDeclRole.PortOutput) ]
                    | GrammarScope.Block(DashSpecBlockKeyword.Ports, _, _), [ Choice1Of2 DashSpecKeyword.Input ] ->
                        [ kw "stream" "Stream input port"
                          kw "scalar" "Scalar input port" ]
                    | GrammarScope.Block(DashSpecBlockKeyword.Ports, _, _), [ Choice1Of2 DashSpecKeyword.Output ] ->
                        [ kw "stream" "Stream output port" ]
                    | GrammarScope.Block(DashSpecBlockKeyword.Transformer, _, _), [ Choice1Of2(DashSpecKeyword.Block DashSpecBlockKeyword.Transform) ] ->
                        [ kw "use" "transform use <plugin>" ]
                    | _, [ Choice1Of2(DashSpecKeyword.Block DashSpecBlockKeyword.Transform); Choice1Of2 DashSpecKeyword.Use ] ->
                        [ GrammarExpectation.TransformPluginId ]
                    | GrammarScope.Block(DashSpecBlockKeyword.Source, _, _), [ Choice1Of2 DashSpecKeyword.Use ]
                    | GrammarScope.Block(DashSpecBlockKeyword.Defaults, _, _), [ Choice1Of2 DashSpecKeyword.Use ]
                    | GrammarScope.Module(DashSpecModuleKind.Flow _), [ Choice1Of2 DashSpecKeyword.Use ] ->
                        [ kw "provider" "use provider <id|infer>" ]
                    | GrammarScope.Block(DashSpecBlockKeyword.Connect, _, _), [ Choice1Of2 DashSpecKeyword.Use ] ->
                        [ kw "palette" "use palette <PaletteId>"
                          kw "flow" "use flow <FlowId>" ]
                    | GrammarScope.Block(DashSpecBlockKeyword.Chrome, _, _), [ Choice1Of2 DashSpecKeyword.Use ]
                    | GrammarScope.Block(DashSpecBlockKeyword.Presentation, _, _), [ Choice1Of2 DashSpecKeyword.Use ]
                    | GrammarScope.Module DashSpecModuleKind.Presentation, [ Choice1Of2 DashSpecKeyword.Use ] ->
                        [ GrammarExpectation.SymbolRef(GrammarSymbolKind.UnitOfKind "presentation") ]
                    | _, [ Choice1Of2 DashSpecKeyword.Use ] ->
                        [ kw "flow" "use flow <FlowId>"
                          kw "palette" "use palette <PaletteId>"
                          kw "provider" "use provider <id|infer>"
                          GrammarExpectation.SymbolRef(GrammarSymbolKind.UnitOfKind "presentation") ]
                    | _, [ Choice1Of2 DashSpecKeyword.Use; Choice1Of2(DashSpecKeyword.Block DashSpecBlockKeyword.Flow) ] ->
                        [ GrammarExpectation.SymbolRef(GrammarSymbolKind.UnitOfKind "flow") ]
                    | _, [ Choice1Of2 DashSpecKeyword.Use; Choice1Of2(DashSpecKeyword.Block DashSpecBlockKeyword.Palette) ] ->
                        [ GrammarExpectation.SymbolRef(GrammarSymbolKind.UnitOfKind "palette") ]
                    | _, [ Choice1Of2 DashSpecKeyword.Use; Choice1Of2(DashSpecKeyword.Block DashSpecBlockKeyword.Provider) ] ->
                        [ GrammarExpectation.ValueDomain("provider", [ "infer"; "sqlserver"; "postgres" ]) ]
                    | _, [ Choice1Of2(DashSpecKeyword.Block DashSpecBlockKeyword.Diagram) ] ->
                        [ kw "ref" "diagram ref <slot> <diagram_id>"
                          GrammarExpectation.SymbolRef(GrammarSymbolKind.UnitOfKind "diagram") ]
                    | _, [ Choice1Of2(DashSpecKeyword.Block DashSpecBlockKeyword.Diagram); Choice2Of2 "ref"; _ ] ->
                        [ GrammarExpectation.SymbolRef(GrammarSymbolKind.UnitOfKind "diagram") ]
                    | GrammarScope.Block(DashSpecBlockKeyword.Filter, _, _), [ Choice1Of2(DashSpecKeyword.Block DashSpecBlockKeyword.Bind) ] ->
                        [ kw "field" "Field filter binding"
                          kw "date" "Date range filter binding"
                          kw "top" "Top-N limit filter binding" ]
                    | GrammarScope.Block(DashSpecBlockKeyword.Page, _, _), [ Choice1Of2(DashSpecKeyword.Block DashSpecBlockKeyword.Bind) ] ->
                        [ kw "display" "bind display block" ]
                    | _, [ Choice1Of2(DashSpecKeyword.Block DashSpecBlockKeyword.Bind) ] ->
                        [ GrammarExpectation.SymbolRef GrammarSymbolKind.DeclaredFilter ]
                    | GrammarScope.Block(DashSpecBlockKeyword.Connect, _, _), [ Choice1Of2(DashSpecKeyword.Block DashSpecBlockKeyword.Layout) ] ->
                        [ kw "grid" "layout grid"
                          kw "board" "layout board" ]
                    | _, [ Choice1Of2(DashSpecKeyword.Block DashSpecBlockKeyword.Layout) ] ->
                        [ GrammarExpectation.SymbolRef(GrammarSymbolKind.UnitOfKind "layout") ]
                    | _, [ Choice1Of2(DashSpecKeyword.Block DashSpecBlockKeyword.Palette) ] ->
                        [ GrammarExpectation.SymbolRef(GrammarSymbolKind.UnitOfKind "palette") ]
                    | _, [ Choice1Of2 DashSpecKeyword.Scope ] ->
                        [ kw "host" "Host shell layout scope"
                          kw "toolbar" "Toolbar layout scope"
                          kw "section" "Section layout scope"
                          kw "page" "Page layout scope"
                          kw "card" "Card interior layout scope" ]
                    | _, [ Choice1Of2 DashSpecKeyword.On ] ->
                        [ kw "click" "on click block" ]
                    | _, [ Choice1Of2(DashSpecKeyword.Block DashSpecBlockKeyword.Cards) ]
                    | _, [ Choice1Of2(DashSpecKeyword.Block DashSpecBlockKeyword.Toolbar) ] ->
                        [ kw "chrome" "chrome block" ]
                    | _, [ Choice1Of2(DashSpecKeyword.Block DashSpecBlockKeyword.Filters) ] ->
                        [ kw "chrome" "filters chrome block"
                          kw "dashboard" "filters dashboard block" ]
                    | _, [ Choice1Of2(DashSpecKeyword.Block DashSpecBlockKeyword.Data) ]
                    | _, [ Choice1Of2(DashSpecKeyword.Block DashSpecBlockKeyword.Show) ]
                    | _, [ Choice2Of2 "placement" ]
                    | _, [ Choice2Of2 "wire" ]
                    | _, [ Choice2Of2 "action" ] ->
                        [ kw "flow" "Qualified flow block" ]
                    | _ -> []

    let describeExpectation (exp: GrammarExpectation) : string =
        match exp with
        | GrammarExpectation.Keyword(word, _) -> $"'{word}'"
        | GrammarExpectation.ClosingKeyword word -> $"'{word}'"
        | GrammarExpectation.PropertyKey(spec, _) -> $"'{spec.Name}'"
        | GrammarExpectation.ValueDomain(_, values) ->
            values |> List.map (fun v -> $"'{v}'") |> String.concat " | "
        | GrammarExpectation.UnitKindKeyword -> "<unit_kind>"
        | GrammarExpectation.ImportKindKeyword -> "<import_kind>"
        | GrammarExpectation.DiagramKindId -> "<diagram_kind>"
        | GrammarExpectation.TransformPluginId -> "<transform_plugin>"
        | GrammarExpectation.SymbolRef sym ->
            match sym with
            | GrammarSymbolKind.Namespace -> "<Namespace>"
            | GrammarSymbolKind.UnitOfKind kind -> $"<{kind}_id>"
            | GrammarSymbolKind.RowType -> "<RowType>"
            | GrammarSymbolKind.DeclaredFilter -> "<filter_id>"
            | GrammarSymbolKind.DeclaredCard -> "<card_id>"
            | GrammarSymbolKind.DeclaredFlowNode -> "<node_id>"
            | GrammarSymbolKind.DeclaredPort role ->
                match role with
                | PortDeclRole.PortInput -> "<input_port>"
                | PortDeclRole.PortOutput -> "<output_port>"
                | PortDeclRole.PortParam -> "<param_port>"

    let diagnoseStatementTokens (scope: GrammarScope) (node: DashSpecAstNode) : TextSpan * string =
        let tokens =
            DashSpecAst.tokens node
            |> Array.filter (fun t ->
                t.LexKind <> TokenKind.LineComment
                && t.LexKind <> TokenKind.DocComment
                && t.LexKind <> TokenKind.BlockComment
                && t.LexKind <> TokenKind.Newline
                && t.LexKind <> TokenKind.Eof)

        if tokens.Length = 0 then
            DashSpecAst.span node, "Unexpected empty statement."
        else
            let matchesExpectation (tok: SyntaxToken) (exp: GrammarExpectation) =
                match exp with
                | GrammarExpectation.Keyword(word, _)
                | GrammarExpectation.ClosingKeyword word ->
                    String.Equals(tok.Text, word, StringComparison.OrdinalIgnoreCase)
                | GrammarExpectation.PropertyKey(spec, _) ->
                    String.Equals(tok.Text, spec.Name, StringComparison.OrdinalIgnoreCase)
                | GrammarExpectation.ValueDomain(_, values) ->
                    values |> List.exists (fun v -> String.Equals(tok.Text, v, StringComparison.OrdinalIgnoreCase))
                | GrammarExpectation.UnitKindKeyword ->
                    tok.LexKind = TokenKind.Ident
                | GrammarExpectation.ImportKindKeyword ->
                    ImportKindRegistry.allDefinitions ()
                    |> Array.exists (fun d -> String.Equals(tok.Text, d.Keyword, StringComparison.OrdinalIgnoreCase))
                | GrammarExpectation.DiagramKindId ->
                    fst (DiagramKindRegistry.tryResolve tok.Text)
                | GrammarExpectation.TransformPluginId ->
                    TransformDeclarations.isKnown tok.Text
                | GrammarExpectation.SymbolRef _ ->
                    tok.LexKind = TokenKind.Ident

            let rec walkPrefix (prefix: SyntaxToken list) (idx: int) =
                let expected = lineTransitions scope prefix
                if idx >= tokens.Length then
                    let lastTok = tokens.[tokens.Length - 1]
                    if expected.IsEmpty then
                        let lineText = tokens |> Array.map (fun t -> t.Text) |> String.concat " "
                        DashSpecAst.span node, $"Incomplete or unexpected statement '{lineText}'."
                    else
                        let expStr = expected |> List.map describeExpectation |> List.distinct |> String.concat " or "
                        lastTok.Span, $"Incomplete statement after '{lastTok.Text}' (expected {expStr})."
                else
                    let current = tokens.[idx]
                    if expected |> List.exists (matchesExpectation current) then
                        walkPrefix (prefix @ [ current ]) (idx + 1)
                    elif not expected.IsEmpty then
                        let expStr = expected |> List.map describeExpectation |> List.distinct |> String.concat " or "
                        let afterCtx =
                            if prefix.IsEmpty then ""
                            else
                                let prevText = prefix |> List.map (fun t -> t.Text) |> String.concat " "
                                $" after '{prevText}'"
                        current.Span, $"Unexpected '{current.Text}'{afterCtx} (expected {expStr})."
                    else
                        let lineText = tokens |> Array.map (fun t -> t.Text) |> String.concat " "
                        current.Span, $"Unexpected token '{current.Text}' in '{lineText}'."

            walkPrefix [] 0

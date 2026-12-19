namespace DashSpec.Modeling.Parse.Syntax

open System
open DashSpec.Modeling.Parse.Lexing

module internal GridAndTableLineParsers =

    /// <summary>Grid drawing row (presentation/layout/assembled-slot-plane, slot-plane.cell-model-star-sizing; language/syntax/unified-graph-pipeline-and-typed-ast; language/construct/pluggable-compiler-microkernel-and-value-types): `[ ref:weight ] [ ]` —
    /// first-class `GridRowKind` (`RulerRow` vs `BoardRow`) and `GridCellTarget` (`EmptySlot` vs `Slot`).</summary>
    let tryParseGridRowLine (tokens: Token list) : (GridRowKind * GridCellSyntax[] * string[]) option =
        let sigTokens = SurfaceLineHelpers.significantTokens tokens

        match sigTokens with
        | { Kind = TokenKind.EmptyCell } :: _ ->
            if sigTokens |> List.forall (fun t -> t.Kind = TokenKind.EmptyCell) then
                let typed =
                    sigTokens
                    |> List.map (fun _ -> { Target = GridCellTarget.EmptySlot; Weight = None })
                    |> Array.ofList
                let raw = sigTokens |> List.map (fun t -> t.Value) |> Array.ofList
                Some(GridRowKind.RulerRow typed.Length, typed, raw)
            else
                None
        | { Kind = TokenKind.LBracket } :: _ ->
            let typedCells = ResizeArray<GridCellSyntax>()
            let rawCells = ResizeArray<string>()
            let mutable ok = true
            let mutable index = 0

            while ok && index < sigTokens.Length do
                match sigTokens.[index] with
                | { Kind = TokenKind.LBracket } ->
                    index <- index + 1

                    while ok && index < sigTokens.Length && sigTokens.[index].Kind <> TokenKind.RBracket do
                        let readWeightAndAppend (cellTarget: GridCellTarget) (targetText: string) =
                            let mutable rawCell = targetText
                            let mutable weightOpt: int option = None

                            if index + 1 < sigTokens.Length
                               && sigTokens.[index].Kind = TokenKind.Colon
                               && sigTokens.[index + 1].Kind = TokenKind.Ident then
                                let weightText = sigTokens.[index + 1].Value
                                rawCell <- targetText + ":" + weightText
                                match Int32.TryParse weightText with
                                | true, w -> weightOpt <- Some w
                                | _ -> ()
                                index <- index + 2

                            typedCells.Add { Target = cellTarget; Weight = weightOpt }
                            rawCells.Add rawCell

                        match sigTokens.[index] with
                        | { Kind = TokenKind.EmptyCell; Value = empty } ->
                            index <- index + 1
                            readWeightAndAppend GridCellTarget.EmptySlot empty
                        | { Kind = TokenKind.At } when index + 1 < sigTokens.Length && sigTokens.[index + 1].Kind = TokenKind.Ident ->
                            let name = "@" + sigTokens.[index + 1].Value
                            index <- index + 2
                            readWeightAndAppend (GridCellTarget.Slot(DotSyntax.parse name)) name
                        | { Kind = TokenKind.Ident; Value = name } ->
                            index <- index + 1
                            readWeightAndAppend (GridCellTarget.Slot(DotSyntax.parse name)) name
                        | _ -> ok <- false

                    if not ok || index >= sigTokens.Length || sigTokens.[index].Kind <> TokenKind.RBracket then
                        ok <- false
                    else
                        index <- index + 1
                | _ -> ok <- false

            if ok && typedCells.Count > 0 then
                let cellsArr = typedCells.ToArray()
                Some(GridRowKind.BoardRow cellsArr, cellsArr, rawCells.ToArray())
            else
                None
        | _ -> None

    /// <summary>Table row (language/syntax/unified-graph-pipeline-and-typed-ast): `| a | b |` — one TableRow token, cells extracted by lexer helper.</summary>
    let tryParseTableRowLine (tokens: Token list) : string[] option =
        match tokens |> List.tryFind (fun t -> t.Kind = TokenKind.TableRow) with
        | None -> None
        | Some row ->
            let cells = DashSpecLexer.splitTableRowCells row.Value
            if cells.Length = 0 then None else Some cells

    let private isTableSeparatorRow (cells: string[]) =
        cells.Length > 0
        && cells |> Array.forall (fun c -> c.Length > 0 && c |> Seq.forall (fun ch -> ch = '-' || ch = ':'))

    let classifyTableRow (containerOpener: DashSpecBlockOpener option) (existingHeader: string[] option) (cells: string[]) : TableRowKind =
        match existingHeader with
        | None ->
            TableRowKind.Header(cells |> Array.map (fun c -> c.Trim()))
        | Some _ when isTableSeparatorRow cells ->
            TableRowKind.Separator
        | Some headerCols ->
            let attrs =
                [ for i in 0 .. (min (cells.Length - 1) (headerCols.Length - 1)) do
                    let key = headerCols.[i].Trim().ToLowerInvariant()
                    let v = cells.[i].Trim()
                    if key.Length > 0 && v.Length > 0 && v <> "-" then
                        yield key, v ]
                |> Map.ofList

            let tryAttr name = Map.tryFind name attrs

            let blockKeyword =
                match containerOpener with
                | Some(DashSpecBlockOpener.Anonymous kw)
                | Some(DashSpecBlockOpener.Named(kw, _)) -> Some kw
                | None -> None

            match blockKeyword with
            | Some DashSpecBlockKeyword.Filters ->
                TableRowKind.Filter
                    { Id = tryAttr "id" |> Option.defaultValue ""
                      Bind = tryAttr "bind" |> Option.defaultValue ""
                      Column = tryAttr "column"
                      Label = tryAttr "label"
                      Widget = tryAttr "widget"
                      Attributes = attrs }
            | Some DashSpecBlockKeyword.Links ->
                let id = tryAttr "id" |> Option.defaultValue ""
                TableRowKind.Link
                    { Id = id
                      Label = tryAttr "label" |> Option.defaultValue id
                      Url = tryAttr "url" |> Option.defaultValue ""
                      Target = tryAttr "target"
                      Topbar = tryAttr "topbar"
                      Settings = tryAttr "settings" }
            | Some DashSpecBlockKeyword.OnClick
            | Some DashSpecBlockKeyword.Click ->
                let rawDrill = tryAttr "drill"
                TableRowKind.Click
                    { Source = tryAttr "source" |> Option.defaultValue ""
                      DrillPath = rawDrill |> Option.map DotSyntax.parse
                      Drill = rawDrill
                      Set = tryAttr "set" }
            | Some DashSpecBlockKeyword.When ->
                TableRowKind.When
                    { State = tryAttr "state" |> Option.defaultValue ""
                      Message = tryAttr "message" |> Option.defaultValue "" }
            | Some DashSpecBlockKeyword.Table
            | Some DashSpecBlockKeyword.Columns ->
                let rawAlign = tryAttr "align" |> Option.orElseWith (fun () -> tryAttr "alignment")
                let rawHeaderAlign = tryAttr "header_align" |> Option.orElseWith (fun () -> tryAttr "header_alignment")
                let rawSize = tryAttr "size"
                let rawSorting = tryAttr "sorting"
                TableRowKind.Column
                    { Id = tryAttr "id" |> Option.defaultValue ""
                      Format = tryAttr "format"
                      Label = tryAttr "label"
                      Size = rawSize |> Option.bind TableColumnSize.tryParse
                      Align = rawAlign |> Option.bind TableColumnAlign.tryParse
                      HeaderAlign = rawHeaderAlign |> Option.bind TableColumnAlign.tryParse
                      Sorting = rawSorting |> Option.bind TableSortDirection.tryParse
                      Alignment = rawAlign
                      HeaderAlignment = rawHeaderAlign }
            | _ when Map.containsKey "dashboard" attrs || Map.containsKey "dashspec" attrs ->
                let id = tryAttr "id" |> Option.defaultValue ""
                TableRowKind.CatalogEntry
                    { Id = id
                      Title = tryAttr "title" |> Option.orElse (tryAttr "label") |> Option.defaultValue id
                      DashspecPath = tryAttr "dashboard" |> Option.orElse (tryAttr "dashspec") |> Option.defaultValue ""
                      Section = tryAttr "section"
                      Page = tryAttr "page" }
            | _ ->
                TableRowKind.Generic attrs

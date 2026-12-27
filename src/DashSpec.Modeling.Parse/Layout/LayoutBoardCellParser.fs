namespace DashSpec.Modeling.Parse.Layout

open System
open DashSpec.Modeling.Core

/// <summary>Board cell token with optional <c>:weight</c> suffix (presentation/layout/board-weights-and-filter-place).</summary>
module LayoutBoardCellParser =

    /// <summary>Writes the single cell notation <c>ref:weight</c> for a board row cell.</summary>
    let formatCell (refToken: string) (weight: int) =
        if String.IsNullOrWhiteSpace refToken then
            raise (DashSpecParseException("Layout board cell reference is empty."))
        if weight <= 0 then
            raise (DashSpecParseException($"Layout board cell '{refToken}' requires a positive integer weight."))
        $"{refToken}:{weight}"

    let refToken (cell: string) =
        if String.IsNullOrWhiteSpace cell then
            raise (DashSpecParseException("Layout board cell is empty."))

        let separator = cell.IndexOf(':')
        if separator < 0 then cell
        elif separator = 0 || separator = cell.Length - 1 then
            raise (DashSpecParseException($"Layout board cell '{cell}' must use form ref:weight."))
        else
            cell.Substring(0, separator)

    /// <summary>
    /// Parse <c>ref</c>, <c>ref:weight</c>, <c>[]</c> or <c>[]:weight</c> (presentation/layout/board-weights-and-filter-place; presentation/layout/assembled-slot-plane, slot-plane.cell-model-star-sizing, slot-plane.grid-drawn-with-empty-cells) —
    /// the single cell parser: one notation, the consumer reads the default
    /// (card rows share free space by weight, chrome rows fit content, <c>[]</c> is the empty cell).
    /// </summary>
    let parseCell (token: string) (context: string) (gridRow: int) =
        if String.IsNullOrWhiteSpace token then
            raise (DashSpecParseException($"{context}: row {gridRow} has an empty cell."))

        let separator = token.IndexOf(':')
        if separator < 0 then
            token, 1
        elif separator = 0 || separator = token.Length - 1 then
            raise (DashSpecParseException($"{context}: row {gridRow} cell '{token}' must use form ref:weight."))
        else
            let refToken = token.Substring(0, separator)
            let weightText = token.Substring(separator + 1)

            match Int32.TryParse weightText with
            | true, weight when weight > 0 -> refToken, weight
            | _ ->
                raise (DashSpecParseException($"{context}: row {gridRow} cell '{token}' requires a positive integer weight."))

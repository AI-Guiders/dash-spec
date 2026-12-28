namespace DashSpec.Modeling.Parse.Layout

open System
open DashSpec.Modeling.Core

module LayoutModuleScopeValidator =

    let private formatScope scope =
        match scope with
        | LayoutScope.Toolbar -> "toolbar"
        | LayoutScope.Section -> "section"
        | LayoutScope.Page -> "page"
        | LayoutScope.Card -> "card"
        | LayoutScope.Host -> "host"
        | LayoutScope.Row -> "row"
        | LayoutScope.Slot -> "slot"

    let ensureMatchesImportSite (board: LayoutBoardDefinition) (expected: LayoutScope) (context: string) =
        if String.IsNullOrWhiteSpace context then
            invalidArg "context" "Context is required."

        match board.ModuleScope with
        | None -> ()
        | Some scope when scope <> expected ->
            raise (DashSpecScopeMismatchException($"{context}: layout module declares scope {formatScope scope} but was included for {formatScope expected}."))
        | Some _ -> ()

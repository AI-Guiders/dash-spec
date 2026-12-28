namespace DashSpec.Modeling.Parse.Layout

open System.Collections.Generic

/// <summary>Declared scope of a <c>.dashlayout</c> module (presentation/layout/module-scope).</summary>
type LayoutScope =
    | Toolbar
    | Section
    | Page
    | Card
    | Host
    | Row
    | Slot

/// <summary>Grid placement for a card or filter (row/col/span).</summary>
[<CLIMutable>]
type PlacementDefinition =
    { Row: int
      Col: int
      Span: int }

[<CLIMutable>]
type LayoutDefinition =
    { Columns: int }

/// <summary>GroupBox-style card group inside a section/page layout board (presentation/layout/card-groups).</summary>
[<CLIMutable>]
type LayoutBoardGroupDefinition =
    { Id: string
      Title: string option
      Rows: IReadOnlyList<IReadOnlyList<string>> }

/// <summary>Named inner board referenced from a bracket cell (presentation/layout/board-nest).</summary>
[<CLIMutable>]
type LayoutBoardNestDefinition =
    { Id: string
      Rows: IReadOnlyList<IReadOnlyList<string>> }

/// <summary>Top-level layout board entry.</summary>
type LayoutBoardEntry =
    | CardRow of IReadOnlyList<string>
    | GroupRow of LayoutBoardGroupDefinition
    | NestRow of LayoutBoardNestDefinition

/// <summary>Bracket layout board; optional <see cref="ModuleScope"/> when loaded from <c>.dashlayout</c>.</summary>
[<CLIMutable>]
type LayoutBoardDefinition =
    { Entries: IReadOnlyList<LayoutBoardEntry>
      ModuleScope: LayoutScope option
      /// <summary>Grid drawing columns (presentation/layout/assembled-slot-plane, slot-plane.grid-drawn-with-empty-cells): the <c>grid [] [] …</c> block of a layout module — 0 = not drawn.</summary>
      GridColumns: int
      /// <summary>Explicit mid-viewport board (`mid … end mid`); None = auto-planned from Wide.</summary>
      MidEntries: IReadOnlyList<LayoutBoardEntry> option
      /// <summary>Explicit narrow-viewport board (`narrow … end narrow`); None = auto-planned from Wide.</summary>
      NarrowEntries: IReadOnlyList<LayoutBoardEntry> option }

    /// <summary>Top-level card rows only (toolbar/host compat).</summary>
    member this.Rows =
        this.Entries
        |> Seq.choose (function CardRow cells -> Some cells | _ -> None)
        |> Seq.toList

    member this.RowCount =
        this.Entries
        |> Seq.filter (function NestRow _ -> false | _ -> true)
        |> Seq.length

    member this.ColumnCount =
        let counts =
            this.Entries
            |> Seq.collect (fun entry ->
                match entry with
                | CardRow cells -> seq { cells.Count }
                | GroupRow group -> group.Rows |> Seq.map (fun row -> row.Count)
                | NestRow nest -> nest.Rows |> Seq.map (fun row -> row.Count))
        if Seq.isEmpty counts then 0 else Seq.max counts

    static member FromCardRows(rows: IReadOnlyList<IReadOnlyList<string>>) =
        { Entries = rows |> Seq.map CardRow |> Seq.toList
          ModuleScope = None
          GridColumns = 0
          MidEntries = None
          NarrowEntries = None }

    static member FromCardRows(rows: IReadOnlyList<IReadOnlyList<string>>, moduleScope: LayoutScope) =
        { Entries = rows |> Seq.map CardRow |> Seq.toList
          ModuleScope = Some moduleScope
          GridColumns = 0
          MidEntries = None
          NarrowEntries = None }

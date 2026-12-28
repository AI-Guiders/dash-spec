namespace DashSpec.Modeling.Parse.Layout

open System.Collections.Generic
open DashSpec.Modeling.Core

/// <summary>
/// Where a placement grid lives (presentation/layout/unified-slot-plane); pure enum, relocated from C# <c>Execution.Runtime</c>
/// to the model layer beside its siblings (presentation/layout/assembled-slot-plane) — the C# engine keeps producing it.
/// </summary>
type LayoutSlotScope =
    | HostSectionBoard = 0
    | HostPageToolbar = 1
    | CardInterior = 2
    | CardFilterChrome = 3

/// <summary>
/// Slot provenance (presentation/filter/click-wiring-ssot spirit / presentation/layout/assembled-slot-plane): the assembly records substituted defaults
/// instead of applying them silently.
/// </summary>
type PlacementProvenance =
    | Declared = 0
    | RecordedDefault = 1

/// <summary>
/// Route of a board slice (presentation/layout/assembled-slot-plane): pages own boards and filter cards
/// (<c>SectionLayoutCompactor.ResolveContext</c>), so the effective board is precomputed per route —
/// all sections × their pages, plus the pageless/sectionless document board.
/// </summary>
[<CLIMutable>]
type BoardRoute =
    { SectionId: string option
      PageId: string option }

/// <summary>
/// Viewport class (presentation/layout/assembled-slot-plane, slot-plane.viewport-class-variants): the plane is assembled as variants per class —
/// the same planner math run once per class; the browser switches variants by media
/// query (pure CSS, zero runtime computation). The set is the starter trio.
/// </summary>
type ViewportClass =
    | Wide = 0
    | Mid = 1
    | Narrow = 2

/// <summary>
/// Placement of a slot per viewport class (presentation/layout/assembled-slot-plane, slot-plane.viewport-class-variants): the author's grid is the
/// wide class; mid/narrow are planned at assembly under the class's available space.
/// </summary>
[<CLIMutable>]
type PlacementVariants =
    { Wide: PlacementDefinition
      Mid: PlacementDefinition
      Narrow: PlacementDefinition }

/// <summary>
/// One assembled slot (presentation/layout/assembled-slot-plane): the occupant is literally a node of the document wiring graph
/// ((data/dataflow/unified-graph-flow-and-routing)) — placed as is, nothing resolved, no copies; when the slot is itself a composite
/// container (Card, Group, Nest), <c>Inner</c> carries its recursive <see cref="SlotContainer"/> matrix.
/// </summary>
[<CLIMutable>]
type Slot =
    { Node: WiringNode
      Placement: PlacementVariants
      Scope: LayoutSlotScope
      Provenance: PlacementProvenance
      Inner: SlotContainer option }

/// <summary>
/// Recursive layout matrix (R × C): any scope (HostSectionBoard, HostPageToolbar, CardInterior,
/// CardFilterChrome, Group, Nest) is expressed by the same matrix record.
/// 1 × C is a horizontal row ([] [] []); R × 1 is a vertical column ([] / [] / []).
/// </summary>
and [<CLIMutable>] SlotContainer =
    { Scope: LayoutSlotScope
      Rows: int
      Columns: int
      Title: string option
      Slots: IReadOnlyList<Slot> }

/// <summary>Recorded initial route (presentation/layout/assembled-slot-plane): a default, recorded at assembly (presentation/filter/click-wiring-ssot).</summary>
[<CLIMutable>]
type VisualRoute =
    { EntryId: string
      SectionId: string
      PageId: string }

/// <summary>
/// The assembled slot plane (presentation/layout/assembled-slot-plane): every visual slice precomputed once per document revision —
/// the render reads it and places. Route-independent; switching a section picks a slice, never rebuilds.
/// </summary>
[<CLIMutable>]
type SlotPlane =
    { Boards: IReadOnlyDictionary<BoardRoute, IReadOnlyList<Slot>>
      Toolbars: IReadOnlyDictionary<BoardRoute, IReadOnlyList<Slot>>
      CardInteriors: IReadOnlyDictionary<string, IReadOnlyList<Slot>>
      CardFilterChrome: IReadOnlyDictionary<string, IReadOnlyList<Slot>>
      InitialRoute: VisualRoute }

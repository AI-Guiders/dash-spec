namespace DashSpec.Modeling.Core

open System
open AIGuiders.Platform.Modeling.Core.Identity

// presentation/card-click: a click is an event edge of the wiring graph going out of a slot node
// (data/dataflow/report-scope-routing-and-events). These types say where a click came from — typed,
// the way the graph ids are — instead of a source word carried as a string.

/// <summary>Marker of a diagram element a renderer exposes to clicks (a cell, a row, a point, an axis label).</summary>
type ClickElementEntity = struct end

/// <summary>Name of a diagram element a renderer exposes to clicks. The words belong to the renderers; the platform
/// does not know what they mean.</summary>
type ClickElementId = Identity<ClickElementEntity, SymbolName>

/// <summary>Functions on <see cref="ClickElementId"/>.</summary>
[<RequireQualifiedAccess>]
module ClickElementId =
    let create (value: string) : ClickElementId =
        Identity.mint (SymbolName.create value)

    let value (element: ClickElementId) : string =
        (Identity.carrier element).Value

/// <summary>What was clicked in a slot: the diagram as a whole, or one of its elements.</summary>
[<RequireQualifiedAccess>]
type ClickSurface =
    /// <summary>The diagram of the slot as a whole. It has no coordinates: a drill from such a click is bounded by
    /// what was clicked — which slot, that table — not by values read from the click.</summary>
    | Diagram
    /// <summary>An element of the diagram (a renderer's word). It carries coordinates and a value.</summary>
    | Element of element: ClickElementId

/// <summary>Functions on <see cref="ClickSurface"/>.</summary>
[<RequireQualifiedAccess>]
module ClickSurface =
    /// <summary>The source word in the spec for the diagram as a whole (<c>on diagram click</c>); every other word
    /// names an element and is declared by a renderer.</summary>
    let diagramWord = "diagram"

    let element (name: string) : ClickSurface =
        ClickSurface.Element(ClickElementId.create name)

    /// <summary>A click on an element carries coordinates, so a drill from it is narrowed by them — that is the
    /// <c>set</c>. A click on the diagram as a whole has none to read.</summary>
    let needsSet (surface: ClickSurface) =
        match surface with
        | ClickSurface.Diagram -> false
        | ClickSurface.Element _ -> true

    /// <summary>The source word in the spec (<c>on &lt;word&gt; click</c>) of the surface.</summary>
    let word (surface: ClickSurface) =
        match surface with
        | ClickSurface.Diagram -> diagramWord
        | ClickSurface.Element element -> ClickElementId.value element

/// <summary>The port of a click edge of the wiring graph: what the edge reads from the click — <c>click</c>,
/// <c>click.diagram</c>, <c>click.&lt;element&gt;</c>, with an optional field (<c>x</c>, <c>y</c>, <c>value</c>) as the last
/// part. One language for the edges the clicks lower into and for the clicks written as links (<c>action flow</c>).</summary>
[<RequireQualifiedAccess>]
module ClickPort =
    let private fields = Set.ofList [ "x"; "y"; "value" ]

    /// <summary><paramref name="surface"/> None — a click of any surface (the generic <c>on click</c>).</summary>
    let write (surface: ClickSurface option) (field: string option) : string =
        let parts =
            [ "click"
              match surface with
              | Some ClickSurface.Diagram -> ClickSurface.diagramWord
              // A port is a dotted identifier: an element word with a space is written with an underscore.
              | Some(ClickSurface.Element element) -> (ClickElementId.value element).Replace(' ', '_')
              | None -> ()
              match field with
              | Some value -> value
              | None -> () ]
        String.Join(".", parts)

    /// <summary>The surface and the field of a click port; None when the text is not a click port.</summary>
    let parse (text: string) : (ClickSurface * string option) option =
        let parts = text.Split('.')
        if not (String.Equals(parts.[0], "click", StringComparison.OrdinalIgnoreCase)) then
            None
        else
            let element (name: string) = ClickSurface.element name
            let field (name: string) = if fields.Contains name then Some name else None
            match parts.[1..] with
            | [||] -> Some(ClickSurface.Diagram, None)
            | [| part |] when String.Equals(part, ClickSurface.diagramWord, StringComparison.OrdinalIgnoreCase) ->
                Some(ClickSurface.Diagram, None)
            | [| part |] ->
                match field part with
                | Some f -> Some(ClickSurface.Diagram, Some f)
                | None -> Some(element part, None)
            | [| part; last |] ->
                match field last with
                | Some f -> Some(element part, Some f)
                | None -> None
            | _ -> None

/// <summary>Where a click came from: the slot of a card and what was clicked in it.</summary>
type ClickOrigin =
    { Card: WiringNodeId
      Slot: WiringNodeId
      Surface: ClickSurface }

/// <summary>Functions on <see cref="ClickOrigin"/>.</summary>
[<RequireQualifiedAccess>]
module ClickOrigin =
    let create (cardId: string) (slotRef: string) (surface: ClickSurface) : ClickOrigin =
        { Card = WiringNodeId.create cardId
          Slot = WiringNodeId.create slotRef
          Surface = surface }

    /// <summary>The slot node of the wiring graph — <c>{card}.{slot}</c>, the name DocumentWiringGraphBuilder gives a
    /// card's slot; one composition for the click edges and for the click origin.</summary>
    let slotNodeId (card: WiringNodeId) (slot: WiringNodeId) : WiringNodeId =
        WiringNodeId.create($"{WiringNodeId.value card}.{WiringNodeId.value slot}")

    /// <summary>The same place — the same slot — with another clicked surface.</summary>
    let withSurface (origin: ClickOrigin) (surface: ClickSurface) : ClickOrigin =
        { origin with Surface = surface }

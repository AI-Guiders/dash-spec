namespace DashSpec.Modeling.Parse.Card

open System
open System.Collections.Generic
open DashSpec.Modeling.Core

/// <summary>
/// presentation/card-click: which reaction answers a click. A click comes from a slot of a card (<see cref="ClickOrigin"/>);
/// its reaction is looked up from the slot outward — the reaction written on that slot for that surface
/// (<c>action flow</c>: <c>t1 [click] -&gt; …</c>), then the reaction written on the card for that surface
/// (<c>on &lt;source&gt; click</c>), then the generic <c>on click</c>. One function for every renderer and for the
/// executor: nothing in it knows a slot or a surface in particular.
/// </summary>
[<RequireQualifiedAccess>]
module CardClickResolution =
    let private answers (origin: ClickOrigin) (handler: CardClickHandler) =
        handler.Surface = origin.Surface
        && handler.Slot |> Option.forall (fun slot -> slot = origin.Slot)

    /// <summary>The reaction written on the clicked slot for the clicked surface; None when the slot has none of its own.</summary>
    let tryFindOnSlot (handlers: IReadOnlyList<CardClickHandler>) (origin: ClickOrigin) =
        handlers |> Seq.tryFind (fun handler -> handler.Slot.IsSome && answers origin handler)

    /// <summary>The reaction written on the card — answering any diagram of it — for the clicked surface.</summary>
    let tryFindOnCard (handlers: IReadOnlyList<CardClickHandler>) (origin: ClickOrigin) =
        handlers |> Seq.tryFind (fun handler -> handler.Slot.IsNone && answers origin handler)

    /// <summary>Effects of the reaction answering the click, from the slot outward; None when nothing answers it.</summary>
    let resolve
        (handlers: IReadOnlyList<CardClickHandler>)
        (generic: CardClickBehaviour option)
        (origin: ClickOrigin)
        : CardClickEffect list option =
        match tryFindOnSlot handlers origin |> Option.orElseWith (fun () -> tryFindOnCard handlers origin) with
        | Some handler -> Some(List.ofSeq handler.Effects)
        | None -> generic |> Option.map (fun behaviour -> List.ofSeq behaviour.Effects)

namespace DashSpec.Modeling.Core

open System
open AIGuiders.Platform.Modeling.Core.Identity

/// <summary>Case-insensitive symbol name carrier preserving original casing for display.</summary>
[<Struct; CustomEquality; CustomComparison>]
type SymbolName =
    private
    | SymbolName of value: string

    member this.Value =
        let (SymbolName v) = this
        v

    override this.ToString() = this.Value

    override this.Equals(other: obj) =
        match other with
        | :? SymbolName as rhs ->
            String.Equals(this.Value, rhs.Value, StringComparison.OrdinalIgnoreCase)
        | _ -> false

    override this.GetHashCode() =
        if isNull this.Value then 0
        else StringComparer.OrdinalIgnoreCase.GetHashCode(this.Value)

    interface IEquatable<SymbolName> with
        member this.Equals(other: SymbolName) =
            String.Equals(this.Value, other.Value, StringComparison.OrdinalIgnoreCase)

    interface IComparable<SymbolName> with
        member this.CompareTo(other: SymbolName) =
            String.Compare(this.Value, other.Value, StringComparison.OrdinalIgnoreCase)

    interface IComparable with
        member this.CompareTo(other: obj) =
            match other with
            | :? SymbolName as rhs ->
                String.Compare(this.Value, rhs.Value, StringComparison.OrdinalIgnoreCase)
            | _ -> invalidArg "other" "Expected SymbolName."

[<RequireQualifiedAccess>]
module SymbolName =

    let create (value: string) : SymbolName =
        if String.IsNullOrWhiteSpace value then
            invalidArg "value" "Symbol name is required."
        SymbolName value

    let value (symbol: SymbolName) : string = symbol.Value

type FlowNodeEntity = struct end
type FlowPortEntity = struct end
type WiringNodeEntity = struct end

type FlowNodeId = Identity<FlowNodeEntity, SymbolName>
type PortName = Identity<FlowPortEntity, SymbolName>
type WiringNodeId = Identity<WiringNodeEntity, SymbolName>

[<RequireQualifiedAccess>]
module FlowNodeId =

    let create (value: string) : FlowNodeId =
        Identity.mint (SymbolName.create value)

    let value (id: FlowNodeId) : string =
        (Identity.carrier id).Value

[<RequireQualifiedAccess>]
module PortName =

    let create (value: string) : PortName =
        Identity.mint (SymbolName.create value)

    let value (name: PortName) : string =
        (Identity.carrier name).Value

[<RequireQualifiedAccess>]
module WiringNodeId =

    let create (value: string) : WiringNodeId =
        Identity.mint (SymbolName.create value)

    let value (id: WiringNodeId) : string =
        (Identity.carrier id).Value

namespace DashSpec.Modeling.Core

/// <summary>Canonical DashSpec primitives (data/types/dashflow-type-system, Canonical DashSpec types).</summary>
type DashPrimitive =
    | Bool
    | Int
    | Decimal
    | String
    | Duration
    | Date
    | Time
    | DateTime

/// <summary>Value types on fields and ports — no references, no unbounded arrays (data/types/dashflow-type-system).</summary>
[<RequireQualifiedAccess>]
type DashType =
    | Primitive of DashPrimitive
    | Named of typeName: string
    | FixedArray of element: DashPrimitive * length: int

/// <summary>Data-flow port types — <c>stream</c> / <c>scalar</c> surface (data/dataflow/data-plane).</summary>
[<RequireQualifiedAccess>]
type DashPortType =
    | Stream of rowTypeName: string
    | Scalar of valueTypeName: string

    /// <summary>Legacy IR alias.</summary>
    static member Rows name = DashPortType.Stream name

[<CLIMutable>]
type RowFieldDef =
    { Name: string
      Type: DashType
      Optional: bool
      Format: string option
      Label: string option }

module RowFieldDef =
    let create (name: string) (dashType: DashType) (optional: bool) : RowFieldDef =
        { Name = name
          Type = dashType
          Optional = optional
          Format = None
          Label = None }

    let withMetadata (format: string option) (label: string option) (field: RowFieldDef) : RowFieldDef =
        { field with
            Format = format |> Option.orElse field.Format
            Label = label |> Option.orElse field.Label }

/// <summary>Graph coordinate of a <see cref="RowTypeDef"/> (data/row-types/modular-typed-rows-in-wiring-graph):
/// records the owning <c>module types &lt;id&gt;</c> (or <c>module flow &lt;id&gt;</c>), its namespace,
/// and the modular CLR assembly name <c>DashSpec.TypedRows.&lt;UnitId&gt;</c>.</summary>
[<CLIMutable>]
type RowTypeOrigin =
    { UnitId: string
      Namespace: string option
      AssemblyName: string }

module RowTypeOrigin =

    let defaultOrigin =
        { UnitId = "default"
          Namespace = None
          AssemblyName = "DashSpec.TypedRows.default" }

    let create (unitId: string) (ns: string option) : RowTypeOrigin =
        let cleanId =
            if System.String.IsNullOrWhiteSpace unitId then
                "default"
            else
                unitId.Trim()
        { UnitId = cleanId
          Namespace = ns |> Option.filter (fun s -> not (System.String.IsNullOrWhiteSpace s))
          AssemblyName = $"DashSpec.TypedRows.{cleanId}" }

/// <summary>UDT / aggregate <c>type … end type</c> (data/types/dashflow-type-system / data/row-types/modular-typed-rows-in-wiring-graph).</summary>
[<CLIMutable>]
type RowTypeDef =
    { Name: string
      Fields: RowFieldDef[] }

module RowTypeDef =

    let private originsByRef = System.Runtime.CompilerServices.ConditionalWeakTable<RowTypeDef, RowTypeOrigin>()
    let private originsByName = System.Collections.Concurrent.ConcurrentDictionary<string, RowTypeOrigin>(System.StringComparer.OrdinalIgnoreCase)

    let withOrigin (unitId: string) (ns: string option) (def: RowTypeDef) : RowTypeDef =
        let origin = RowTypeOrigin.create unitId ns
        originsByRef.Remove(def) |> ignore
        originsByRef.Add(def, origin)
        if not (System.String.IsNullOrWhiteSpace def.Name) then
            originsByName.[def.Name] <- origin
        def

    let originOf (def: RowTypeDef) : RowTypeOrigin =
        match originsByRef.TryGetValue(def) with
        | true, o -> o
        | false, _ ->
            match originsByName.TryGetValue(def.Name) with
            | true, o -> o
            | false, _ -> RowTypeOrigin.defaultOrigin

type RowTypeDef with
    member this.Origin : RowTypeOrigin = RowTypeDef.originOf this

module DashPrimitive =
    /// <summary>Case-sensitive primitive keywords on field lines (data/types/dashflow-type-system).</summary>
    let tryParseFieldKeyword (name: string) =
        match name with
        | "bool" -> Some DashPrimitive.Bool
        | "int" -> Some DashPrimitive.Int
        | "decimal" -> Some DashPrimitive.Decimal
        | "string" -> Some DashPrimitive.String
        | "duration" -> Some DashPrimitive.Duration
        | "date" -> Some DashPrimitive.Date
        | "time" -> Some DashPrimitive.Time
        | "datetime" -> Some DashPrimitive.DateTime
        | _ -> None

    let tryParse (name: string) =
        tryParseFieldKeyword (name.ToLowerInvariant())

    let toString (primitive: DashPrimitive) =
        match primitive with
        | DashPrimitive.Bool -> "bool"
        | DashPrimitive.Int -> "int"
        | DashPrimitive.Decimal -> "decimal"
        | DashPrimitive.String -> "string"
        | DashPrimitive.Duration -> "duration"
        | DashPrimitive.Date -> "date"
        | DashPrimitive.Time -> "time"
        | DashPrimitive.DateTime -> "datetime"

module DashType =
    let primitive kind = DashType.Primitive kind

    let isRows (_: DashType) = false

    let describe (dashType: DashType) =
        match dashType with
        | DashType.Primitive p -> DashPrimitive.toString p
        | DashType.Named name -> name
        | DashType.FixedArray(element, length) -> $"array {DashPrimitive.toString element} {length}"

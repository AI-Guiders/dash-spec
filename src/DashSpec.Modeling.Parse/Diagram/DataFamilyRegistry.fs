namespace DashSpec.Modeling.Parse.Diagram

open System
open System.Collections.Concurrent
open DashSpec.Modeling.Parse

/// <summary>Ids of the families the language ships (dash/language/data-families-by-plugins).</summary>
module DataFamilyIds =
    [<Literal>]
    let Chart = "chart"

    [<Literal>]
    let Table = "table"

    [<Literal>]
    let Scalar = "scalar"

    [<Literal>]
    let Matrix = "matrix"

    [<Literal>]
    let Gantt = "gantt"

/// <summary>A data family as the language sees it: its id, the properties its diagrams accept and whether a
/// card of the family takes the full width by default. The payload builder lives in the execution layer.</summary>
type DataFamilyDescriptor =
    { Id: string
      Properties: PropertySchemas.PropertySpec list
      FullWidth: bool }

module DataFamilyRegistry =

    let private families = ConcurrentDictionary<string, DataFamilyDescriptor>(StringComparer.OrdinalIgnoreCase)

    let private normalize (id: string) = id.Trim().ToLowerInvariant()

    /// <summary>Declares a family. Declaring the same id again replaces the descriptor.</summary>
    let declare (descriptor: DataFamilyDescriptor) =
        if String.IsNullOrWhiteSpace descriptor.Id then
            invalidArg "descriptor" "Data family id is required."

        families.[normalize descriptor.Id] <- { descriptor with Id = normalize descriptor.Id }

    do
        declare { Id = DataFamilyIds.Chart; Properties = PropertySchemas.chartDiagram; FullWidth = false }
        declare { Id = DataFamilyIds.Table; Properties = PropertySchemas.tableDiagram; FullWidth = true }
        declare { Id = DataFamilyIds.Scalar; Properties = PropertySchemas.numberDiagram; FullWidth = false }
        declare { Id = DataFamilyIds.Matrix; Properties = PropertySchemas.heatmapDiagram; FullWidth = true }
        declare { Id = DataFamilyIds.Gantt; Properties = PropertySchemas.ganttDiagram; FullWidth = true }

    let known () = families.Keys |> Seq.sort |> Seq.toList

    let isDeclared (id: string) =
        not (String.IsNullOrWhiteSpace id) && families.ContainsKey(normalize id)

    let tryFind (id: string) =
        if String.IsNullOrWhiteSpace id then None
        else
            match families.TryGetValue(normalize id) with
            | true, d -> Some d
            | false, _ -> None

    /// <summary>Resolves a family or fails with the list of declared families.</summary>
    let resolve (id: string) =
        match tryFind id with
        | Some d -> d
        | None ->
            let declared = String.Join(", ", known ())
            raise (InvalidOperationException($"Unknown data family '{id}'. Declared families: {declared}."))

    let isFullWidth (id: string) =
        match tryFind id with
        | Some d -> d.FullWidth
        | None -> false

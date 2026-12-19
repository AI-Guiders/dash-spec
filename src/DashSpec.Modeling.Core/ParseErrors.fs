namespace DashSpec.Modeling.Core

open System

/// <summary>A dashflow contract violation surfaced past the syntax layer —
/// composite source composition, row-type resolution, or card materialization
/// (data/transform/db-transforms-full-coverage, «Origin как размеченное объединение»). Distinct from DashSpecParseException: the flow text parsed,
/// the model itself does not compose.</summary>
type DashSpecFlowException(message: string) =
    inherit Exception(message)

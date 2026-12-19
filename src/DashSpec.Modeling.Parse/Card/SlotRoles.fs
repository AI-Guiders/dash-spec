namespace DashSpec.Modeling.Parse.Card

open System
open System.Collections.Generic
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse
open DashSpec.Modeling.Parse.Import

/// <summary>
/// <c>module roles</c>: the work a card's slot does, by slot name (presentation/layout/slot-position-by-viewer).
/// A table <c>| slot | role |</c>; the viewer positions slots by role, never by the author's slot name.
/// </summary>
module SlotRoles =

    /// <summary>The roles the language knows.</summary>
    let roleWords = [ "drill"; "detail" ]

    let private declaration (add: string * string -> unit) : Construct.Declaration<string * string> =
        { Name = "roles"
          Vocabulary = [ "slot"; "role" ]
          CellsToRow = fun m ->
              let slot =
                  Construct.tryCell m "slot"
                  |> Option.map Construct.unquote
                  |> Option.defaultWith (fun () ->
                      raise (DashSpecMissingMemberException("slot", "roles table row requires a 'slot' cell.")))
              let role =
                  Construct.tryCell m "role"
                  |> Option.map (fun r -> (Construct.unquote r).Trim().ToLowerInvariant())
                  |> Option.defaultWith (fun () ->
                      raise (DashSpecMissingMemberException("role", $"roles row '{slot}' requires a 'role' cell.")))
              if not (List.contains role roleWords) then
                  let known = String.Join(", ", roleWords)
                  raise (DashSpecParseException($"roles row '{slot}': role '{role}' is not known; use {known}."))
              slot.Trim(), role
          ConstructRow = add }

    let parseEnvelope (env: UnitGrammar.UnitEnvelope) : IReadOnlyDictionary<string, string> =
        let result = Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        Construct.projectAst (declaration (fun (slot, role) -> result.[slot] <- role)) None "slot" env.Body
        result :> IReadOnlyDictionary<_, _>

    let unitKind : UnitKind<IReadOnlyDictionary<string, string>> =
        { KindKeyword = "roles"
          ImportKeyword = Some "roles"
          Role = UnitCompileRole.Declaration
          Shape = UnitShape.Declarations
          TrustedOnly = false
          Project = parseEnvelope
          Vocabulary = [ "slot", "Name of a slot in a card"; "role", "Work the slot does: drill, detail" ] }

    /// <summary>Declares the kind (idempotent) and returns the typed key to read its units.</summary>
    let unitKey () : UnitKey<IReadOnlyDictionary<string, string>> = UnitProjector.declare unitKind

    /// <summary>Slot name → role over every imported roles module.</summary>
    let rolesOf (includes: ModuleImportState option) : IReadOnlyDictionary<string, string> =
        let merged = Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        match includes with
        | Some state ->
            for unit in (state.TryGetUnits(unitKey ())).Values do
                for kv in unit do
                    merged.[kv.Key] <- kv.Value
        | None -> ()
        merged :> IReadOnlyDictionary<_, _>

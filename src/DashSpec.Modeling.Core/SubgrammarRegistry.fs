namespace DashSpec.Modeling.Core

open System
open System.IO
open System.Reflection

[<RequireQualifiedAccess>]
type OperatorManifestKind =
    | Atom
    | Composite
    | Circumfix

module OperatorManifestKind =
    let parse (raw: string) =
        match raw.Trim().ToLowerInvariant() with
        | "composite" -> OperatorManifestKind.Composite
        | "circumfix" -> OperatorManifestKind.Circumfix
        | _ -> OperatorManifestKind.Atom

    let toKeyword (k: OperatorManifestKind) =
        match k with
        | OperatorManifestKind.Atom -> "atom"
        | OperatorManifestKind.Composite -> "composite"
        | OperatorManifestKind.Circumfix -> "circumfix"

type OperatorManifestEntry =
    { Id: string
      Syntax: string
      Composition: string
      Kind: OperatorManifestKind
      Scopes: string[] }

[<RequireQualifiedAccess>]
type SubgrammarManifestKind =
    | Graph
    | Matrix
    | Signature
    | Schema
    | Value
    | Construct

module SubgrammarManifestKind =
    let parse (raw: string) =
        match raw.Trim().ToLowerInvariant() with
        | "graph" -> SubgrammarManifestKind.Graph
        | "matrix" -> SubgrammarManifestKind.Matrix
        | "signature" -> SubgrammarManifestKind.Signature
        | "schema" -> SubgrammarManifestKind.Schema
        | "value" -> SubgrammarManifestKind.Value
        | _ -> SubgrammarManifestKind.Construct

    let toKeyword (k: SubgrammarManifestKind) =
        match k with
        | SubgrammarManifestKind.Graph -> "graph"
        | SubgrammarManifestKind.Matrix -> "matrix"
        | SubgrammarManifestKind.Signature -> "signature"
        | SubgrammarManifestKind.Schema -> "schema"
        | SubgrammarManifestKind.Value -> "value"
        | SubgrammarManifestKind.Construct -> "construct"

type SubgrammarManifestEntry =
    { Id: string
      Kind: SubgrammarManifestKind
      Operators: string[]
      Scopes: string[]
      AstNodeName: string }

/// <summary>Declarative registry of language operators (<c>stdlib/subgrammars/operators.ds</c>)
/// and block-interior subgrammars (<c>stdlib/subgrammars/subgrammars.ds</c>) (language/syntax/inductive-operator-composition).</summary>
module SubgrammarRegistry =

    let private readPipeRows (resourceName: string) : string[][] =
        let assembly = Assembly.GetExecutingAssembly()
        use stream = assembly.GetManifestResourceStream(resourceName)
        if isNull stream then
            [||]
        else
            use reader = new StreamReader(stream)
            let lines =
                reader.ReadToEnd().Split([| '\r'; '\n' |], StringSplitOptions.RemoveEmptyEntries)
                |> Array.map (fun l -> l.Trim())
                |> Array.filter (fun l -> l.StartsWith('|'))
            if lines.Length <= 1 then
                [||]
            else
                lines.[1..]
                |> Array.choose (fun line ->
                    let cells =
                        line.Replace("\\|", "\u001F")
                            .Split('|', StringSplitOptions.RemoveEmptyEntries ||| StringSplitOptions.TrimEntries)
                        |> Array.map (fun c -> c.Replace("\u001F", "|"))
                    if cells.Length > 0 && not (cells.[0] |> Seq.forall (fun ch -> ch = '-' || ch = ':')) then
                        Some cells
                    else
                        None)

    let private splitCsv (raw: string) : string[] =
        if String.IsNullOrWhiteSpace raw then [||]
        else
            raw.Split(',', StringSplitOptions.RemoveEmptyEntries ||| StringSplitOptions.TrimEntries)

    let operators : OperatorManifestEntry[] =
        readPipeRows "stdlib/subgrammars/operators.ds"
        |> Array.choose (fun cells ->
            if cells.Length >= 5 then
                Some
                    { Id = cells.[0]
                      Syntax = cells.[1]
                      Composition = cells.[2]
                      Kind = OperatorManifestKind.parse cells.[3]
                      Scopes = splitCsv cells.[4] }
            else
                None)

    let subgrammars : SubgrammarManifestEntry[] =
        readPipeRows "stdlib/subgrammars/subgrammars.ds"
        |> Array.choose (fun cells ->
            if cells.Length >= 5 then
                Some
                    { Id = cells.[0]
                      Kind = SubgrammarManifestKind.parse cells.[1]
                      Operators = splitCsv cells.[2]
                      Scopes = splitCsv cells.[3]
                      AstNodeName = cells.[4] }
            else
                None)

    let tryFindOperator (id: string) : OperatorManifestEntry option =
        operators
        |> Array.tryFind (fun o -> String.Equals(o.Id, id, StringComparison.OrdinalIgnoreCase))

    let tryFindSubgrammar (id: string) : SubgrammarManifestEntry option =
        subgrammars
        |> Array.tryFind (fun s -> String.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase))

    let isScopeForSubgrammar (subgrammarId: string) (scopeKeyword: string) : bool =
        if String.IsNullOrWhiteSpace scopeKeyword then
            false
        else
            match tryFindSubgrammar subgrammarId with
            | None -> false
            | Some entry ->
                entry.Scopes
                |> Array.exists (fun s ->
                    s = "*" || String.Equals(s, scopeKeyword.Trim(), StringComparison.OrdinalIgnoreCase))

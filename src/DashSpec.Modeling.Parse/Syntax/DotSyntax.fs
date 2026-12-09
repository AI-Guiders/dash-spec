namespace DashSpec.Modeling.Parse.Syntax

open System

/// <summary>First-class member-access / qualified identifier tree (`Ident` or `target . member`) in DashSpec surface syntax.</summary>
[<RequireQualifiedAccess>]
type DotSyntax =
    | Ident of name: string
    | Member of target: DotSyntax * memberName: string

    member this.Segments : string[] =
        let rec loop acc node =
            match node with
            | DotSyntax.Ident name -> (name :: acc) |> List.toArray
            | DotSyntax.Member(target, memberName) -> loop (memberName :: acc) target
        loop [] this

    member this.Text = String.Join(".", this.Segments)
    member this.IsQualified =
        match this with
        | DotSyntax.Member _ -> true
        | DotSyntax.Ident _ -> false
    member this.Root =
        match this with
        | DotSyntax.Ident name -> name
        | DotSyntax.Member(target, _) -> target.Root
    member this.MemberName =
        match this with
        | DotSyntax.Ident name -> name
        | DotSyntax.Member(_, memberName) -> memberName
    override this.ToString() = this.Text

module DotSyntax =

    let ofSegments (segments: string seq) : DotSyntax =
        let clean =
            segments
            |> Seq.map (fun s -> s.Trim())
            |> Seq.filter (fun s -> s.Length > 0)
            |> Seq.toList

        match clean with
        | [] -> DotSyntax.Ident ""
        | head :: tail ->
            tail |> List.fold (fun acc seg -> DotSyntax.Member(acc, seg)) (DotSyntax.Ident head)

    let parse (raw: string) : DotSyntax =
        if String.IsNullOrWhiteSpace raw then
            DotSyntax.Ident ""
        else
            ofSegments (DashSpec.Modeling.Parse.Lexing.DashSpecLexer.splitDotSegments raw)

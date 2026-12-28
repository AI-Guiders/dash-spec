namespace DashSpec.Modeling.Parse.Document

open System
open System.Collections.Generic
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse
open DashSpec.Modeling.Parse.Card
open DashSpec.Modeling.Parse.Filter
open DashSpec.Modeling.Parse.Layout
open DashSpec.Modeling.Parse.Lexing

module SectionParser =

    /// Section/section with a cards body is inline; without one it references the section module
    /// imported under its id (`import sections`). `moduleWord` — the opening keyword
    /// (`section` canonical or `section` alias, language/report/author-navigation-surface); the block ends with the same word.
    let parse (reader: TokenReader) (moduleWord: string) =
        let id = reader.ReadIdent()
        let mutable label: string option = None
        if reader.TryKeywordSameLine "as" then
            label <- Some(reader.ReadString())

        if not (reader.IsOnNewline()) then
            raise (DashSpecParseException($"Section '{id}' header must end its line."))

        reader.SkipNewlines()

        match reader.TryPeekIdent() with
        | Some("cards" | "layout" | "title") ->
            BlockSyntax.beginBlock reader
            reader.SkipNewlines()
            let mutable cardIds: IReadOnlyList<string> = [||]
            let mutable layoutBoard: LayoutBoardDefinition option = None

            while not (BlockSyntax.isBlockEnd reader moduleWord (Some id)) && not reader.IsEof do
                reader.SkipNewlines()
                if BlockSyntax.isBlockEnd reader moduleWord (Some id) then ()
                elif reader.TryKeyword "title" then
                    reader.Expect TokenKind.Eq
                    label <- Some(reader.ReadString())
                    reader.SkipNewlines()
                elif reader.TryKeyword "cards" then
                    cardIds <- PropertyBlockParser.parseIdentListBlock reader "cards" $"section {id} cards"
                    reader.SkipNewlines()
                elif reader.TryKeyword "layout" then
                    layoutBoard <- Some(LayoutProjector.parseBoard reader)
                    reader.SkipNewlines()
                else
                    let key = reader.ReadIdent()
                    raise (DashSpecParseException($"Unknown property '{key}' in section {id} block."))

            BlockSyntax.expectBlockEnd reader moduleWord (Some id)

            if cardIds.Count = 0 then
                raise (DashSpecParseException($"Section '{id}' requires a cards block."))

            { Id = id; Label = label; CardIds = cardIds; ModulePath = None; LayoutBoard = layoutBoard }
        | _ ->
            { Id = id; Label = label; CardIds = [||]; ModulePath = None; LayoutBoard = None }

    let parseModuleLocalBlock (reader: TokenReader) (expectedSectionId: string) (moduleWord: string) (allowFilters: bool) =
        let id = reader.ReadIdent()
        if not (String.Equals(id, expectedSectionId, StringComparison.OrdinalIgnoreCase)) then
            raise (DashSpecParseException($"Section module declares @section '{expectedSectionId}' but section block uses '{id}'."))

        let mutable label: string option = None
        if reader.TryKeywordSameLine "as" then
            label <- Some(reader.ReadString())

        let filters = ResizeArray<FilterDefinition>()
        let mutable layoutBoard: LayoutBoardDefinition option = None

        if reader.IsOnNewline() then
            reader.SkipNewlines()

        if reader.IsEof || BlockSyntax.isBlockEnd reader moduleWord (Some expectedSectionId) then
            label, filters :> IReadOnlyList<_>, layoutBoard
        else
            BlockSyntax.beginBlock reader
            reader.SkipNewlines()

            while not (BlockSyntax.isBlockEnd reader moduleWord (Some expectedSectionId)) && not reader.IsEof do
                reader.SkipNewlines()
                if BlockSyntax.isBlockEnd reader moduleWord (Some expectedSectionId) then ()
                elif reader.TryKeyword "layout" then
                    layoutBoard <- Some(LayoutProjector.parseBoard reader)
                    reader.SkipNewlines()
                elif allowFilters && reader.TryKeyword "defaults" then
                    raise (DashSpecParseException($"Section block does not support defaults; declare defaults in report or section module."))
                elif allowFilters && reader.TryKeyword "filter" then
                    filters.Add(FilterParser.parse reader (fun _ _ -> None))
                    reader.SkipNewlines()
                else
                    let key = reader.ReadIdent()
                    raise (DashSpecParseException($"Section module '{expectedSectionId}' allows only layout and filter declarations in section block, not '{key}'."))

            BlockSyntax.expectBlockEnd reader moduleWord (Some expectedSectionId)
            label, filters :> IReadOnlyList<_>, layoutBoard

    let assignSections (resolveName: string -> string) (cards: IReadOnlyList<CardDefinition>) (sections: IReadOnlyList<SectionDefinition>) =
        if sections.Count = 0 then
            cards |> Seq.toList
        else
            let idToSection = Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            for section in sections do
                for token in section.CardIds do
                    let cardId = CardLayoutRefResolver.resolve (resolveName token) cards $"Section '{section.Id}' cards"
                    idToSection.[cardId] <- section.Id

            cards
            |> Seq.map (fun card ->
                { card with
                    SectionId =
                        match idToSection.TryGetValue card.Id with
                        | true, sectionId -> Some sectionId
                        | false, _ -> None })
            |> Seq.toList

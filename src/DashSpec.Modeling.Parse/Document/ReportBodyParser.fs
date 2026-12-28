namespace DashSpec.Modeling.Parse.Document

open System
open System.Collections.Generic
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse
open DashSpec.Modeling.Parse.Card
open DashSpec.Modeling.Parse.Diagram
open DashSpec.Modeling.Parse.Filter
open DashSpec.Modeling.Parse.Layout
open DashSpec.Modeling.Parse.Lexing
open DashSpec.Modeling.Parse.Toolbar
open DashSpec.Modeling.Parse.Types

module ReportBodyParser =

    let private toolbarContext (ctx: ReportCompileContext) (blockName: string) =
        { AssignToolbarBoard = fun board -> ctx.AssignToolbarBoard(board, blockName)
          AddDashboardFilters = fun names -> ctx.DashboardFilters.AddRange names }

    let private parseFiltersChrome (reader: TokenReader) (ctx: ReportCompileContext) (assign: bool) =
        if reader.TryKeywordSameLine "dashboard" then
            if assign then
                ToolbarPlacementParser.parse reader (toolbarContext ctx "filters dashboard") "filters dashboard"
            else
                ToolbarPlacementParser.discard reader "filters dashboard"
        elif reader.TryKeywordSameLine "chrome" then
            let chrome = FiltersChromeParser.parse reader
            if assign then ctx.FiltersChrome <- chrome
        elif assign then
            ToolbarPlacementParser.parse reader (toolbarContext ctx "toolbar") "toolbar"
        else
            ToolbarPlacementParser.discard reader "toolbar"

    let parseFiltersChromePublic (reader: TokenReader) (ctx: ReportCompileContext) (assign: bool) =
        parseFiltersChrome reader ctx assign

    let private applySectionModuleBlock
        (ctx: ReportCompileContext)
        (moduleLabel: string option)
        (moduleFilters: IReadOnlyList<FilterDefinition>)
        (moduleLayout: LayoutBoardDefinition option)
        =
        ctx.SectionModuleLabel <- ctx.SectionModuleLabel |> Option.orElse moduleLabel

        if moduleLayout.IsSome && ctx.LayoutBoard.IsSome then
            raise (DashSpecParseException($"Section module '{ctx.SectionModuleId}' declares layout twice: include layout and section {{ layout }}."))

        ctx.LayoutBoard <- ctx.LayoutBoard |> Option.orElse moduleLayout

        match ctx.Mode with
        | ReportCompileMode.SectionStandalone ->
            // The `standalone` block is parsed before the module-scope `filters` block, and the two describe the
            // same filter for two modes (standalone vs embedded) — so the standalone declaration wins and the
            // module-scope copy is not added twice.
            for filter in moduleFilters do
                let alreadyDeclared =
                    ctx.Filters
                    |> Seq.exists (fun existing -> String.Equals(existing.Name, filter.Name, StringComparison.OrdinalIgnoreCase))

                if not alreadyDeclared then
                    ctx.Filters.Add filter
        | ReportCompileMode.SectionEmbedded -> ctx.SectionLocalFilters.AddRange moduleFilters
        | _ -> ()

    let private parseSectionStatement (reader: TokenReader) (ctx: ReportCompileContext) (moduleWord: string) =
        match ctx.Mode with
        | ReportCompileMode.Dashboard ->
            let parsed = SectionParser.parse reader moduleWord
            let resolvedLabel =
                match parsed.Label with
                | Some l when not (String.IsNullOrWhiteSpace l) -> Some l
                | _ -> ctx.Includes.TryResolveText(DashSpec.Modeling.Parse.Syntax.LanguageObjectKind.Section, parsed.Id)
            ctx.Sections.Add({ parsed with Label = resolvedLabel })
        | ReportCompileMode.SectionStandalone
        | ReportCompileMode.SectionEmbedded ->
            match ctx.SectionModuleId with
            | None | Some "" -> raise (DashSpecParseException("Section module shell requires @section id before section block."))
            | Some sectionModuleId ->
                let moduleLabel, moduleFilters, moduleLayout =
                    SectionParser.parseModuleLocalBlock reader sectionModuleId moduleWord true
                applySectionModuleBlock ctx moduleLabel moduleFilters moduleLayout

    let rec tryParseStatement (reader: TokenReader) (ctx: ReportCompileContext) =
        if reader.TryKeyword "connector" then
            reader.ReadIdent() |> ignore
            raise (DashSpecParseException("Data provider belongs on dashflow source nodes (use provider <id> inside source { }), not on the report module."))
        elif reader.TryKeyword "layout" then
            let grid = LayoutProjector.parseGrid reader
            if ctx.Mode = ReportCompileMode.Dashboard || ctx.Mode = ReportCompileMode.SectionStandalone then
                ctx.Layout <- grid
            reader.SkipNewlines()
            true
        elif reader.TryKeyword "type" then
            let rowType = TypeProjector.parseTypeBlockAfterKeyword reader
            ctx.Includes.RegisterRowType rowType
            reader.SkipNewlines()
            true
        elif reader.TryKeyword "palette" then
            let palette =
                if reader.RawKind = TokenKind.Eq then
                    reader.Advance()
                reader.ReadScalarValue()
            if ctx.Mode = ReportCompileMode.Dashboard || ctx.Mode = ReportCompileMode.SectionStandalone then
                ctx.ColorPalette <- Some palette
            reader.SkipNewlines()
            true
        elif reader.TryKeyword "filters" || reader.TryKeyword "toolbar" then
            let assign =
                ctx.Mode = ReportCompileMode.Dashboard || ctx.Mode = ReportCompileMode.SectionStandalone
            parseFiltersChrome reader ctx assign
            reader.SkipNewlines()
            true
        elif reader.TryKeyword "commands" then
            for KeyValue(alias, filterId) in CommandAliasesParser.parse reader do
                ctx.CommandAliases.[alias] <- filterId
            reader.SkipNewlines()
            true
        elif reader.TryKeyword "defaults" then
            ctx.FormatDefaults <-
                DefaultsBlockParser.parse reader "defaults" ctx.FormatDefaults ctx.FilterDefaults
            reader.SkipNewlines()
            true
        elif reader.TryKeyword "default" then
            ctx.FormatDefaults <-
                DefaultsBlockParser.parse reader "default" ctx.FormatDefaults ctx.FilterDefaults
            reader.SkipNewlines()
            true
        elif reader.TryKeyword "filter" then
            let filter = FilterParser.parse reader ctx.ResolveFilterProperty
            if ctx.Mode = ReportCompileMode.SectionEmbedded then
                ctx.ReportScopeFilters.Add filter
            else
                ctx.Filters.Add filter
            reader.SkipNewlines()
            true
        elif reader.TryKeyword "section" then
            parseSectionStatement reader ctx "section"
            reader.SkipNewlines()
            true
        elif reader.TryKeyword "phase" then
            let phaseId = reader.ReadIdent()
            if String.IsNullOrWhiteSpace phaseId then
                raise (DashSpecParseException("phase requires id."))
            BlockSyntax.beginBlock reader
            reader.SkipNewlines()
            let previousPhase = ctx.CurrentPhaseId
            ctx.CurrentPhaseId <- Some phaseId
            while not (BlockSyntax.isBlockEnd reader "phase" (Some phaseId)) && not reader.IsEof do
                reader.SkipNewlines()
                if BlockSyntax.isBlockEnd reader "phase" (Some phaseId) then ()
                elif not (tryParseStatement reader ctx) then
                    raise (reader.Unexpected())
            BlockSyntax.expectBlockEnd reader "phase" (Some phaseId)
            ctx.CurrentPhaseId <- previousPhase
            reader.SkipNewlines()
            true
        elif reader.TryKeyword "card" then
            ctx.Cards.Add(
                CardParser.parse
                    reader
                    ctx.CardBindValidationFilters
                    ctx.SpecDirectory
                    (Some ctx.Includes)
                    (Some ctx.ParseOptions)
                    ctx.CurrentPhaseId
                    ctx.CurrentPageId)
            reader.SkipNewlines()
            true
        else
            false

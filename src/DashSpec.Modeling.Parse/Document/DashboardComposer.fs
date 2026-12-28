namespace DashSpec.Modeling.Parse.Document

open System
open System.Collections.Generic
open System.IO
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse
open DashSpec.Modeling.Parse.Card
open DashSpec.Modeling.Parse.Diagram
open DashSpec.Modeling.Parse.Filter
open DashSpec.Modeling.Parse.Layout
open DashSpec.Modeling.Parse.Lexing
open DashSpec.Modeling.Parse.Presentation
open DashSpec.Modeling.Parse.Tooltip

module rec DashboardComposer =

    /// SSOT (presentation/filter/click-wiring-ssot): sections may declare the same filter (same kind + same bound
    /// column) — one filter, not a conflict. Display chrome (widget/ref) stays the
    /// first declaration's; conflicting binds (different kind or column) still raise.
    let private filterDeclarationEquivalent (left: FilterDefinition) (right: FilterDefinition) =
        let resolvedColumn (filter: FilterDefinition) =
            match filter.ColumnReference with
            | Some column when not (String.IsNullOrWhiteSpace column) ->
                let raw = column.Trim()
                let idx = raw.LastIndexOf('.')
                if idx >= 0 && idx < raw.Length - 1 then raw.Substring(idx + 1) else raw
            | _ -> filter.Name

        left.Kind = right.Kind
        && String.Equals(resolvedColumn left, resolvedColumn right, StringComparison.OrdinalIgnoreCase)

    let private isSectionBlockRoot (text: string) =
        let reader = ParserUtilities.createReader text
        reader.SkipNewlines()

        if not (reader.IsAt TokenKind.At) then false
        else
            reader.Advance()
            reader.TryKeyword "section"

    let private insertSectionModuleDashboardFilter (dashboardFilters: ResizeArray<string>) (filterName: string) =
        if String.Equals(filterName, "period_start", StringComparison.OrdinalIgnoreCase) then
            let grainIndex =
                dashboardFilters.FindIndex(fun name -> String.Equals(name, "period_grain", StringComparison.OrdinalIgnoreCase))

            if grainIndex >= 0 then
                dashboardFilters.Insert(grainIndex + 1, filterName)
            else
                dashboardFilters.Add filterName
        else
            dashboardFilters.Add filterName

    let private tooltipDefinitionsEquivalent (left: TooltipDefinition) (right: TooltipDefinition) =
        String.Equals(left.Id, right.Id, StringComparison.OrdinalIgnoreCase)
        && String.Equals(left.Template, right.Template, StringComparison.Ordinal)
        && left.Variables.Count = right.Variables.Count
        && left.Variables
           |> Seq.forall (fun kv ->
               match right.Variables.TryGetValue kv.Key with
               | true, value -> String.Equals(kv.Value, value, StringComparison.OrdinalIgnoreCase)
               | false, _ -> false)

    let private presentationBlocksEquivalent (left: PresentationBlock) (right: PresentationBlock) =
        left.Properties.Count = right.Properties.Count
        && left.Properties
           |> Seq.forall (fun kv ->
               match right.Properties.TryGetValue kv.Key with
               | true, value -> String.Equals(kv.Value, value, StringComparison.Ordinal)
               | false, _ -> false)

    let private layoutBoardsEquivalent (left: LayoutBoardDefinition) (right: LayoutBoardDefinition) =
        let rowsOf (entries: IReadOnlyList<LayoutBoardEntry> option) =
            entries
            |> Option.map (fun list ->
                list
                |> Seq.choose (function
                    | CardRow row -> Some(String.Join("|", row))
                    | _ -> None)
                |> List.ofSeq)

        left.ModuleScope = right.ModuleScope
        && left.GridColumns = right.GridColumns
        && rowsOf (Some left.Entries) = rowsOf (Some right.Entries)
        && rowsOf left.MidEntries = rowsOf right.MidEntries
        && rowsOf left.NarrowEntries = rowsOf right.NarrowEntries

    /// <summary>Every diagram kind a card draws: the primary one and each interior slot's.</summary>
    let private diagramKindsOf (card: CardDefinition) : string seq =
        seq {
            yield card.Diagram.Kind
            for slot in card.DiagramSlots.Values do
                yield slot.Diagram.Kind
        }

    let private tryKind (kind: string) =
        let (found, spec) = DiagramKindRegistry.tryResolve kind
        if found then Some spec else None

    /// <summary>plugins/input/input-module: a diagram kind of a family that writes to a data sink lives only in a
    /// built-in module — a trusted-only kind. A report that arrives from outside cannot write to a sink.</summary>
    let private rejectWritingKinds (moduleKind: string) (document: DashboardDocument) =
        if not (UnitProjector.isTrustedOnly moduleKind) then
            let writes (spec: DiagramKindRegistry.DiagramKindSpec) =
                spec.DataFamily
                |> DataFamilyRegistry.tryFind
                |> Option.map (fun family -> family.InputOnly)
                |> Option.defaultValue false

            document.Cards
            |> Seq.collect (fun card -> diagramKindsOf card |> Seq.map (fun kind -> card, kind))
            |> Seq.choose (fun (card, kind) -> tryKind kind |> Option.map (fun spec -> card, spec))
            |> Seq.filter (fun (_, spec) -> writes spec)
            |> Seq.tryHead
            |> Option.iter (fun (card, spec) ->
                raise (
                    DashSpecParseException(
                        $"Card '{card.Id}' draws '{spec.Id}', which writes to a data sink: only a built-in input module may hold it."
                    )
                ))

    let parse (text: string) (specDirectory: string option) (parseOptions: DashSpecParseOptions) =
        if String.IsNullOrWhiteSpace text then
            invalidArg "text" "Text is required."

        if not (DocumentProjector.isBlockModuleFormat text) then
            raise (DashSpecParseException("DashSpec requires block module format: module dashboard id … end dashboard, or module section id … end section. See language/document/authoring-layers, language/block-grammar/labeled-end-closers, language/syntax/single-unit-file-type."))

        let document = DocumentProjector.parseDocument text specDirectory parseOptions

        let merged =
            if parseOptions.MergeReferencedSectionModules && document.Sections |> Seq.exists (fun t -> t.CardIds.Count = 0) then
                match specDirectory with
                | None | Some "" -> raise (DashSpecParseException("Section modules are resolved by import and require specDirectory when parsing."))
                | Some dir -> mergeSectionModules document dir parseOptions
            else
                document

        // The root's kind word: the first module line of the text.
        let (moduleKind, _) = UnitSource.tryKindAndId text
        rejectWritingKinds moduleKind merged

        DocumentCompilePipeline.completeDocument merged

    let parseDefault (text: string) (specDirectory: string option) =
        parse text specDirectory DashSpecParseOptions.defaultOptions

    let isSectionRootDocument (text: string) =
        DocumentProjector.isBlockModuleFormat text && isSectionBlockRoot text

    let mergeSectionModules (document: DashboardDocument) (specDirectory: string) (parseOptions: DashSpecParseOptions) =
        let filters = ResizeArray<FilterDefinition>(document.Filters)
        let dashboardFilters = ResizeArray<string>(document.DashboardFilters)
        let cards = ResizeArray<CardDefinition>(document.Cards)
        let mergedSections = ResizeArray<SectionDefinition>()
        let pages =
            match document.Pages with
            | None -> ResizeArray<ReportPageDefinition>()
            | Some existing -> ResizeArray(existing)

        let moduleDiagrams =
            Dictionary<string, ModuleDiagramDefinition>(document.ResolvedModuleDiagrams, StringComparer.OrdinalIgnoreCase)

        let moduleChartChromePresets =
            Dictionary<string, PresentationBlock>(document.ResolvedChartChromePresets, StringComparer.OrdinalIgnoreCase)

        let moduleRowLayouts =
            Dictionary<string, LayoutBoardDefinition>(document.ResolvedRowLayouts, StringComparer.OrdinalIgnoreCase)

        let moduleTooltips =
            Dictionary<string, TooltipDefinition>(document.ResolvedModuleTooltips, StringComparer.OrdinalIgnoreCase)

        let rowTypes =
            Dictionary<string, DashSpec.Modeling.Core.RowTypeDef>(document.ResolvedRowTypes, StringComparer.OrdinalIgnoreCase)

        let documentation =
            Dictionary<DashSpec.Modeling.Parse.Syntax.LanguageObjectRef, DashSpec.Modeling.Parse.Syntax.DashSpecSymbolDoc>(document.ResolvedDocumentation)

        let mutable formatDefaults = document.FormatDefaults
        let mutable timePolicy = document.TimePolicy
        let mutable dashflow = document.DataFlow
        let mutable dataFlowPath = document.DataFlowPath

        for section in document.Sections do
            if section.CardIds.Count > 0 then
                mergedSections.Add section
            else
                let modulePath =
                    match section.ModulePath with
                    | Some path -> path
                    | None -> raise (DashSpecParseException($"Section '{section.Id}' has no cards and no imported section module; declare cards or import sections from a namespace."))

                let moduleText = File.ReadAllText modulePath

                if not (DocumentProjector.isBlockModuleFormat moduleText) then
                    raise (DashSpecParseException($"Section module '{modulePath}' must use block format (module section <id> with end section)."))

                let sectionModule =
                    DocumentProjector.parseSectionEmbedded moduleText section.Id (Some specDirectory) (Some(filters :> IReadOnlyList<_>)) parseOptions

                formatDefaults <- ReportFormatDefaults.merge formatDefaults sectionModule.FormatDefaults
                timePolicy <- ReportTimePolicyParser.mergePolicyOptions timePolicy sectionModule.TimePolicy

                for filter in sectionModule.Filters do
                    match filters |> Seq.tryFind (fun f -> String.Equals(f.Name, filter.Name, StringComparison.OrdinalIgnoreCase)) with
                    | Some existing when filterDeclarationEquivalent existing filter -> ()
                    | Some existing ->
                        raise (DashSpecParseException($"Section module '{section.Id}' redeclares filter '{filter.Name}' already on parent dashboard."))
                    | None -> filters.Add filter

                for card in sectionModule.Cards do
                    if cards |> Seq.exists (fun c -> String.Equals(c.Id, card.Id, StringComparison.OrdinalIgnoreCase)) then
                        raise (DashSpecParseException($"Section module '{section.Id}' redeclares card '{card.Id}' already on parent dashboard."))

                    cards.Add card

                for page in Option.defaultValue (ResizeArray<ReportPageDefinition>() :> IReadOnlyList<_>) sectionModule.Pages do
                    let pageWithSection =
                        if String.IsNullOrWhiteSpace(Option.defaultValue "" page.SectionId) then
                            { page with SectionId = Some section.Id }
                        else
                            page

                    if
                        pages
                        |> Seq.exists (fun p ->
                            String.Equals(p.Id, pageWithSection.Id, StringComparison.OrdinalIgnoreCase)
                            && String.Equals(Option.defaultValue "" p.SectionId, Option.defaultValue "" pageWithSection.SectionId, StringComparison.OrdinalIgnoreCase))
                    then
                        raise (DashSpecParseException($"Section module '{section.Id}' redeclares page '{pageWithSection.Id}' already on parent dashboard."))

                    pages.Add pageWithSection

                for pair in Option.defaultValue DashboardDocument.emptyModuleDiagrams sectionModule.ModuleDiagrams do
                    if moduleDiagrams.ContainsKey pair.Key then
                        raise (DashSpecParseException($"Section module '{section.Id}' redeclares module diagram preset '{pair.Key}'."))

                    moduleDiagrams.[pair.Key] <- pair.Value

                for pair in Option.defaultValue DashboardDocument.emptyModuleChartChromePresets sectionModule.ModuleChartChromePresets do
                    // Same rule as tooltips below: a section re-exporting the same preset
                    // (e.g. both parent and section import DashSpec.Std) is an idempotent
                    // merge — only a *different* definition under the same name conflicts.
                    match moduleChartChromePresets.TryGetValue pair.Key with
                    | true, existing when not (presentationBlocksEquivalent existing pair.Value) ->
                        raise (DashSpecParseException($"Section module '{section.Id}' redeclares chart chrome preset '{pair.Key}' with a different definition."))
                    | true, _ -> ()
                    | false, _ -> moduleChartChromePresets.[pair.Key] <- pair.Value

                for pair in Option.defaultValue DashboardDocument.emptyModuleRowLayouts sectionModule.ModuleRowLayouts do
                    match moduleRowLayouts.TryGetValue pair.Key with
                    | true, existing when not (layoutBoardsEquivalent existing pair.Value) ->
                        raise (DashSpecParseException($"Section module '{section.Id}' redeclares row layout '{pair.Key}' with a different definition."))
                    | true, _ -> ()
                    | false, _ -> moduleRowLayouts.[pair.Key] <- pair.Value

                for pair in Option.defaultValue DashboardDocument.emptyModuleTooltips sectionModule.ModuleTooltips do
                    match moduleTooltips.TryGetValue pair.Key with
                    | true, existing when not (tooltipDefinitionsEquivalent existing pair.Value) ->
                        raise (DashSpecParseException($"Section module '{section.Id}' redeclares module tooltip '{pair.Key}' with a different definition."))
                    | true, _ -> ()
                    | false, _ -> moduleTooltips.[pair.Key] <- pair.Value

                for pair in Option.defaultValue DashboardDocument.emptyRowTypes sectionModule.RowTypes do
                    if rowTypes.ContainsKey pair.Key then
                        raise (DashSpecParseException($"Section module '{section.Id}' redeclares row type '{pair.Key}'."))
                    rowTypes.[pair.Key] <- pair.Value

                for pair in Option.defaultValue DashboardDocument.emptyDocumentation sectionModule.Documentation do
                    if not (documentation.ContainsKey pair.Key) || not (String.IsNullOrWhiteSpace pair.Value.Markdown) then
                        documentation.[pair.Key] <- pair.Value

                match sectionModule.DataFlow with
                | None -> ()
                | Some moduleFlow ->
                    // data/transform/port-type-inference: synthesized row types ride the flow module into the
                    // document's catalog — same merge as the dashboard-level connect
                    // path (DataFlowDocumentResolver.mergeInferredRowTypes).
                    let merged =
                        DataFlowDocumentResolver.mergeInferredRowTypes
                            $"Section module '{section.Id}'"
                            (rowTypes :> System.Collections.Generic.IReadOnlyDictionary<_, _>)
                            (Some moduleFlow)
                    rowTypes.Clear()
                    for pair in merged do
                        rowTypes.[pair.Key] <- pair.Value

                    match dashflow with
                    | None ->
                        dashflow <- Some moduleFlow
                        dataFlowPath <- sectionModule.DataFlowPath
                    | Some _ ->
                        raise (DashSpecParseException($"Section module '{section.Id}' declares dashflow but parent dashboard already has a module flow graph."))

                let label = section.Label |> Option.orElse sectionModule.Label

                mergedSections.Add
                    { section with
                        Label = label
                        CardIds = sectionModule.Cards |> Seq.map (fun c -> c.Id) |> Seq.toList :> IReadOnlyList<_>
                        LayoutBoard = sectionModule.LayoutBoard }

        let assignedCards =
            SectionParser.assignSections
                id
                (cards :> IReadOnlyList<_>)
                (mergedSections :> IReadOnlyList<_>)

        let merged =
            { document with
                Filters = filters :> IReadOnlyList<_>
                DashboardFilters = dashboardFilters :> IReadOnlyList<_>
                Cards = assignedCards :> IReadOnlyList<_>
                Sections = mergedSections :> IReadOnlyList<_>
                ModuleDiagrams = Some(moduleDiagrams :> IReadOnlyDictionary<_, _>)
                ModuleChartChromePresets = Some(moduleChartChromePresets :> IReadOnlyDictionary<_, _>)
                ModuleRowLayouts = Some(moduleRowLayouts :> IReadOnlyDictionary<_, _>)
                ModuleTooltips = Some(moduleTooltips :> IReadOnlyDictionary<_, _>)
                Pages = Some(pages :> IReadOnlyList<_>)
                FormatDefaults = formatDefaults
                TimePolicy = timePolicy
                RowTypes = Some(rowTypes :> IReadOnlyDictionary<_, _>)
                DataFlow = dashflow
                DataFlowPath = dataFlowPath
                Documentation = Some(documentation :> IReadOnlyDictionary<_, _>) }

        merged

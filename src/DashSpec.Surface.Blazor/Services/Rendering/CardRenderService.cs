using System.Globalization;
using DashSpec.Abstractions.Connectors;
using DashSpec.Execution.Compilation;
using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Parse.Card;
using DashSpec.Composition.Plugins;
using DashSpec.Abstractions.Hosting;
using DashSpec.Viz;
using DashSpec.Viz.Platform;
using DashSpec.Surface.Blazor.Services.Presentation;

namespace DashSpec.Surface.Blazor.Services.Rendering;

public sealed class CardRenderService(
    VizPluginRegistry vizPlugins,
    CardRowReader rowReader,
    ICardCellDrillState cellDrill,
    IViewerRuntimeContext viewerContext) : ICardRenderer
{
    public async Task<CardRenderResult> RenderAsync(
        CardDefinition card,
        DashboardDocument document,
        FilterState filters,
        IReadOnlyDictionary<string, FilterDefinition> filterIndex,
        SpecLibrary? library,
        IDataSourceConnector connector,
        string? specDirectory = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(filters);
        ArgumentNullException.ThrowIfNull(filterIndex);
        ArgumentNullException.ThrowIfNull(connector);

        LabelFormat.SetReportDefaults(document.ResolvedFormatDefaults);
        try
        {
            return await RenderCoreAsync(
                card,
                document,
                filters,
                filterIndex,
                library,
                connector,
                specDirectory,
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            LabelFormat.ClearReportDefaults();
        }
    }

    public async Task<IReadOnlyDictionary<string, CardSlotRenderResult>> RenderInteriorSlotsAsync(
        CardDefinition card,
        DashboardDocument document,
        FilterState filters,
        IReadOnlyDictionary<string, FilterDefinition> filterIndex,
        SpecLibrary? library,
        IDataSourceConnector connector,
        string? specDirectory = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(filters);
        ArgumentNullException.ThrowIfNull(filterIndex);
        ArgumentNullException.ThrowIfNull(connector);

        LabelFormat.SetReportDefaults(document.ResolvedFormatDefaults);
        try
        {
            var resolved = CardResolver.Resolve(card, library, document.DashboardFilters);
            var effective = resolved.Card;
            var primarySlotRef = CardDiagramSlotCatalog.ResolvePrimarySlotRef(effective);
            var flowPath = ResolveFlowPath(document, effective);
            return await RenderSecondarySlotsAsync(
                effective,
                document,
                filters,
                filterIndex,
                library,
                connector,
                specDirectory,
                primarySlotRef,
                flowPath,
                cancellationToken,
                includePrimarySwitch: true).ConfigureAwait(false);
        }
        finally
        {
            LabelFormat.ClearReportDefaults();
        }
    }

    /// <summary>Граф (G) получения данных карточки, если у неё есть flow-вход; иначе null.</summary>

    /// <summary>data/row-types/compiled-by-dsc: the wire row type name — present only when the slot's data source
    /// is a flow (RowsType rides the source).</summary>
    private static string? RowsTypeNameOf(CardDefinition card) =>
        string.IsNullOrWhiteSpace(card.DataSource.RowsType)
            ? null
            : card.DataSource.RowsType;

    private static DataFlowExecutionPath? ResolveFlowPath(DashboardDocument document, CardDefinition effective)
    {
        if (document.DataFlow is null || effective.FlowInput?.Value is null)
        {
            return null;
        }

        try
        {
            return FlowCardExecution.ResolvePath(document, effective.FlowInput.Value);
        }
        catch (DashSpecParseException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private async Task<CardRenderResult> RenderCoreAsync(
        CardDefinition card,
        DashboardDocument document,
        FilterState filters,
        IReadOnlyDictionary<string, FilterDefinition> filterIndex,
        SpecLibrary? library,
        IDataSourceConnector connector,
        string? specDirectory,
        CancellationToken cancellationToken)
    {
        var resolved = CardResolver.Resolve(card, library, document.DashboardFilters);
        var effective = DocumentFlowBinder.MaterializeCard(resolved.Card, document);
        var reportTime = ResolveReportTime(document);
        var flowPath = ResolveFlowPath(document, effective);
        var primarySlotRef = CardDiagramSlotCatalog.ResolvePrimarySlotRef(effective);
        var slots = CardDiagramSlotCatalog.ResolveSlots(effective);
        if (slots.TryGetValue(primarySlotRef, out var primarySlot) &&
            primarySlot.Payloads.Count > 0 &&
            CardDrillSlotTargets.Resolve(document, effective).IsTarget(primarySlotRef))
        {
            // A switch card has no rows of its own: with or without a click that filled it, it renders through its
            // slots — the overlay picks the payload there (RenderSecondarySlotsAsync). Reading a card datasource
            // from it fails: such a card declares none.
            var slotRenders = await RenderSecondarySlotsAsync(
                effective,
                document,
                filters,
                filterIndex,
                library,
                connector,
                specDirectory,
                primarySlotRef,
                flowPath,
                cancellationToken,
                includePrimarySwitch: true).ConfigureAwait(false);
            var diagramKind = DiagramKindRegistry.Resolve(primarySlot.Payloads[0].Diagram.Kind);
            return new CardRenderResult(
                card.Id,
                card.Title,
                primarySlot.Payloads[0].Diagram.Kind,
                diagramKind.DataFamily,
                vizPlugins.Resolve(diagramKind.DataFamily),
                BoundFilters: effective.BoundFilters,
                LocalFilters: effective.LocalFilters,
                Placement: card.Placement?.Value,
                FormatDefaults: document.ResolvedFormatDefaults,
                ClickBehaviour: effective.ClickBehaviour?.Value,
                ExtensionBlocks: effective.ExtensionBlocks,
                LocalFiltersManualApply: effective.LocalFiltersManualApply,
                LocalFiltersApplySplitIndex: effective.LocalFiltersApplySplitIndex?.Value,
                MatrixLimits: effective.MatrixLimits?.Value,
                OversizeMessage: effective.OversizeMessage?.Value,
                EmptyMessage: effective.EmptyMessage?.Value,
                InteriorSlotRenders: slotRenders,
                ClickHandlers: effective.ClickHandlers,
                FlowPath: flowPath,
                PrimarySlotRef: primarySlotRef);
        }
        var rows = await rowReader.ReadAsync(
            effective,
            () => QueryCompiler.Compile(
                effective,
                filters,
                filterIndex,
                document,
                document.SqlDialect,
                specDirectory,
                reportTimePolicy: reportTime),
            connector,
            cancellationToken).ConfigureAwait(false);
        rows = DataFlowCardDataPipeline.ApplyTransforms(document, effective, rows, filters);
        var kind = DiagramKindRegistry.Resolve(effective.Diagram.Kind);
        var renderPluginId = vizPlugins.Resolve(kind.DataFamily);

        var (filterLinkHint, filterLinkCssClass) = CardFilterLinkHints.Resolve(card, document);
        var topFilterScopeHint = CardFilterScopeHints.ResolveTopFilterScope(card, document);
        var interiorSlotRenders = await RenderSecondarySlotsAsync(
            effective,
            document,
            filters,
            filterIndex,
            library,
            connector,
            specDirectory,
            primarySlotRef,
            flowPath,
            cancellationToken).ConfigureAwait(false);

        var localFieldOptions = await ResolveCardLocalFieldOptionsAsync(
            effective,
            document,
            filters,
            filterIndex,
            rows,
            connector,
            specDirectory,
            reportTime,
            cancellationToken).ConfigureAwait(false);

        CardRenderResult AttachSlots(CardRenderResult result)
        {
            // Present-layer formatting (data/types/dashflow-type-system, Canonical DashSpec types): the report defaults ride the render
            // result — components format outside the payload-building async flow.
            result = result with
            {
                FormatDefaults = document.ResolvedFormatDefaults,
                FlowPath = flowPath,
                LocalFieldOptions = localFieldOptions,
                PrimarySlotRef = primarySlotRef,
            };

            var allSlotRenders = new Dictionary<string, CardSlotRenderResult>(
                interiorSlotRenders,
                StringComparer.OrdinalIgnoreCase)
            {
                [primarySlotRef] = ToPrimarySlotRenderResult(result, primarySlotRef),
            };

            return result with { InteriorSlotRenders = allSlotRenders };
        }

        if (!DataFamilyBuilders.TryGet(kind.DataFamily, out _))
        {
            throw new InvalidOperationException(
                $"Data family '{kind.DataFamily}' of diagram '{effective.Diagram.Kind}' has no declared builder; declared: {string.Join(", ", DataFamilyBuilders.Ids)}.");
        }

        var payload = await FamilyPayloadAsync(kind.DataFamily, effective, library, rows, filters, filterIndex, card, document, specDirectory, connector, reportTime, cancellationToken).ConfigureAwait(false);
        var legendRender = CardLegendRenderBuilder.Build(document, effective, kind.Id, payload, library);
        return AttachSlots(new CardRenderResult(
            card.Id,
            card.Title,
            effective.Diagram.Kind,
            kind.DataFamily,
            renderPluginId,
            Payload: payload,
            LegendRender: legendRender,
            RowsRead: rows.Count,
            Placement: card.Placement?.Value,
            BoundFilters: card.BoundFilters,
            LocalFilters: card.LocalFilters,
            ClickBehaviour: card.ClickBehaviour?.Value,
            ClickHandlers: card.ClickHandlers,
            ExtensionBlocks: card.ExtensionBlocks,
            LocalFiltersManualApply: card.LocalFiltersManualApply,
            LocalFiltersApplySplitIndex: card.LocalFiltersApplySplitIndex?.Value,
            MatrixLimits: card.MatrixLimits?.Value,
            OversizeMessage: card.OversizeMessage?.Value,
            EmptyMessage: card.EmptyMessage?.Value,
            FilterLinkHint: filterLinkHint,
            FilterLinkCssClass: filterLinkCssClass,
            TopFilterScopeHint: topFilterScopeHint));
    }

    private static CardSlotRenderResult ToPrimarySlotRenderResult(CardRenderResult card, string primarySlotRef) =>
        new(
            primarySlotRef,
            card.DiagramKind,
            card.DataFamily,
            card.RenderPluginId,
            Error: card.Error,
            FormatDefaults: card.FormatDefaults,
            FlowPath: card.FlowPath,
            Payload: card.Payload,
            EmptyMessage: card.EmptyMessage,
            ClickBehaviour: card.ClickBehaviour,
            ClickHandlers: card.ClickHandlers);

    private static async Task<FieldOptionsCatalog> ResolveCardLocalFieldOptionsAsync(
        CardDefinition card,
        DashboardDocument document,
        FilterState filters,
        IReadOnlyDictionary<string, FilterDefinition> filterIndex,
        DashSpec.Abstractions.Data.TypedRowBatch cardRows,
        IDataSourceConnector connector,
        string? specDirectory,
        ReportTimePolicy? reportTimePolicy,
        CancellationToken cancellationToken)
    {
        if (card.LocalFilters is not { Count: > 0 })
        {
            return FieldOptionsCatalog.Empty;
        }

        var localOptions = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var filterName in card.LocalFilters)
        {
            if (!filterIndex.TryGetValue(filterName, out var filterDef) ||
                filterDef.Kind is not FilterKind.Field)
            {
                continue;
            }

            var columnRef = filterDef.ColumnReference?.Value;
            var columnName = string.IsNullOrWhiteSpace(columnRef)
                ? filterDef.Name
                : columnRef.Contains('.')
                    ? columnRef[(columnRef.LastIndexOf('.') + 1)..]
                    : columnRef;

            var hasSelection = filters.GetField(filterName) is { HasSelection: true };

            if (!hasSelection && cardRows.Schema.FieldOrdinals.ContainsKey(columnName))
            {
                var values = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var row in cardRows.Rows)
                {
                    var text = row.GetClr(columnName)?.ToString();
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        values.Add(text.Trim());
                    }
                }

                localOptions[filterName] = values
                    .OrderBy(v => v, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                continue;
            }

            try
            {
                var domainQuery = QueryCompiler.TryCompileCardFieldDomainQuery(
                    card,
                    filterName,
                    filters,
                    filterIndex,
                    document,
                    document.SqlDialect,
                    specDirectory,
                    reportTimePolicy);

                if (domainQuery is not null)
                {
                    var domainRows = await connector.QueryAsync(domainQuery, cancellationToken).ConfigureAwait(false);
                    var values = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var row in domainRows.Rows)
                    {
                        var text = row.GetClr(columnName)?.ToString();
                        if (!string.IsNullOrWhiteSpace(text))
                        {
                            values.Add(text.Trim());
                        }
                    }

                    localOptions[filterName] = values
                        .OrderBy(v => v, StringComparer.OrdinalIgnoreCase)
                        .ToList();
                }
            }
            catch
            {
                // Best-effort: fallback to report-scope dictionary options if domain query fails.
            }
        }

        return localOptions.Count == 0
            ? FieldOptionsCatalog.Empty
            : new FieldOptionsCatalog(localOptions);
    }

    private async Task<IReadOnlyDictionary<string, CardSlotRenderResult>> RenderSecondarySlotsAsync(
        CardDefinition card,
        DashboardDocument document,
        FilterState filters,
        IReadOnlyDictionary<string, FilterDefinition> filterIndex,
        SpecLibrary? library,
        IDataSourceConnector connector,
        string? specDirectory,
        string primarySlotRef,
        DataFlowExecutionPath? flowPath,
        CancellationToken cancellationToken,
        bool includePrimarySwitch = false)
    {
        var slots = CardDiagramSlotCatalog.ResolveSlots(card);
        if (slots.Count <= 1 &&
            (!includePrimarySwitch ||
             !slots.TryGetValue(primarySlotRef, out var primarySwitch) ||
             primarySwitch.Payloads.Count == 0))
        {
            return new Dictionary<string, CardSlotRenderResult>(StringComparer.OrdinalIgnoreCase);
        }

        // The card's own clicks and the clicks of other cards that drill into it (card.<card>.<slot>).
        var drillTargets = CardDrillSlotTargets.Resolve(document, card);
        var renders = new Dictionary<string, CardSlotRenderResult>(StringComparer.OrdinalIgnoreCase);
        foreach (var (slotRef, slot) in slots)
        {
            if (string.Equals(slotRef, primarySlotRef, StringComparison.OrdinalIgnoreCase) &&
                (!includePrimarySwitch || slot.Payloads.Count == 0))
            {
                continue;
            }

            // Switch slot (presentation/card-interior/switch-slot-payloads): the overlay's TargetPayload picks the active payload; before
            // the first click a drill switch slot renders its awaiting hint (no query executes).
            var effectiveSlot = slot;
            var switchSlotAwaiting = false;
            if (slot.Payloads.Count > 0)
            {
                var overlayProbe = cellDrill.Get(card.Id);
                var payloadName = overlayProbe?.TargetPayload;
                var active = string.IsNullOrWhiteSpace(payloadName)
                    ? null
                    : slot.Payloads.FirstOrDefault(p =>
                        string.Equals(p.Name, payloadName, StringComparison.OrdinalIgnoreCase));
                if (active is null)
                {
                    if (drillTargets.IsTarget(slotRef))
                    {
                        switchSlotAwaiting = true;
                        active = slot.Payloads[0];
                    }
                    else
                    {
                        active = slot.Payloads[0];
                    }
                }

                effectiveSlot = new CardDiagramSlot
                {
                    SlotRef = slot.SlotRef,
                    Diagram = active.Diagram,
                    DataSource = slot.DataSource,
                    BoundFilters = slot.BoundFilters,
                    Legend = slot.Legend,
                    Presentation = slot.Presentation,
                    SeriesTransform = slot.SeriesTransform,
                    FlowInput = active.FlowInput ?? slot.FlowInput,
                    Payloads = slot.Payloads,
                };
            }

            var slotCard = card
                .WithDiagram(effectiveSlot.Diagram)
                .WithDataSource(effectiveSlot.DataSource)
                .WithBoundFilters(effectiveSlot.BoundFilters)
                .WithLegend(effectiveSlot.Legend)
                // A slot without its own presentation inherits the card's — the diagram modules'
                // chrome presets (e.g. table_drill_compact: width/density/column_filters) ride it.
                .WithPresentation(effectiveSlot.Presentation ?? card.Presentation)
                .WithSeriesTransform(effectiveSlot.SeriesTransform)
                .WithFlowInput(effectiveSlot.FlowInput ?? card.FlowInput);

            var errorContext = slotCard;
            try
            {
                // presentation/card-click/sourced-clicks: a targeted overlay applies only to its slot; untargeted = legacy all slots.
                var drillOverlay = cellDrill.Get(card.Id);
                var slotOverlay =
                    drillOverlay is not null &&
                    !string.IsNullOrEmpty(drillOverlay.TargetSlot) &&
                    !string.Equals(drillOverlay.TargetSlot, slotRef, StringComparison.OrdinalIgnoreCase)
                        ? null
                        : drillOverlay;

                // Drill UX: a drill-target slot renders empty (with a hint) until its own click
                // fills it; the title template fills only when the overlay carries the values.
                var legacyAwaiting = drillTargets.IsTarget(slotRef) && slotOverlay is null;
                if (switchSlotAwaiting || legacyAwaiting)
                {
                    var awaitingKind = DiagramKindRegistry.Resolve(effectiveSlot.Diagram.Kind);
                    var awaitingSurfaces = drillTargets.SurfacesOf(slotRef);
                    renders[slotRef] = new CardSlotRenderResult(
                        slotRef,
                        effectiveSlot.Diagram.Kind,
                        awaitingKind.DataFamily,
                        string.Empty,
                        SlotTitle: DrillSlotTitleResolver.Resolve(
                            effectiveSlot.Diagram.Properties.GetValueOrDefault("title"),
                            null),
                        AwaitingClick: true,
                        // What to click to fill the slot — one surface or several (a switch slot).
                        AwaitingSurfaces: awaitingSurfaces);
                    continue;
                }

                var resolved = CardResolver.Resolve(slotCard, library, document.DashboardFilters);
                var effective = DocumentFlowBinder.MaterializeCard(resolved.Card, document);
                errorContext = effective;
                var rows = await rowReader.ReadAsync(
                    effective,
                    () => QueryCompiler.Compile(
                        effective,
                        filters,
                        filterIndex,
                        document,
                        document.SqlDialect,
                        specDirectory,
                        slotOverlay,
                        ResolveReportTime(document)),
                    connector,
                    cancellationToken).ConfigureAwait(false);
                rows = DataFlowCardDataPipeline.ApplyTransforms(document, effective.FlowInput?.Value, rows, filters);
                var kind = DiagramKindRegistry.Resolve(effective.Diagram.Kind);
                var renderPluginId = vizPlugins.Resolve(kind.DataFamily);

                var slotResult = DataFamilyBuilders.TryGet(kind.DataFamily, out _)
                    ? new CardSlotRenderResult(
                        slotRef,
                        effective.Diagram.Kind,
                        kind.DataFamily,
                        renderPluginId,
                        Payload: await FamilyPayloadAsync(kind.DataFamily, effective, library, rows, filters, filterIndex, slotCard, document, specDirectory, connector, ResolveReportTime(document), cancellationToken, withPriorPeriod: false).ConfigureAwait(false))
                    : new CardSlotRenderResult(
                        slotRef,
                        effective.Diagram.Kind,
                        kind.DataFamily,
                        renderPluginId,
                        Error: new DashSpec.Compiler.Contract.DashSpecError(
                            Code: "render.unsupported-family",
                            Message: $"Unsupported interior slot family '{kind.DataFamily}'; declared: {string.Join(", ", DataFamilyBuilders.Ids)}.",
                            Subject: $"{effective.Id}/{slotRef}"));
                renders[slotRef] = slotResult with
                {
                    Role = Microsoft.FSharp.Core.OptionModule.ToObj(slot.Role),
                    SlotTitle = DrillSlotTitleResolver.Resolve(
                        effective.Diagram.Properties.GetValueOrDefault("title"),
                        slotOverlay),
                    FormatDefaults = document.ResolvedFormatDefaults,
                    EmptyMessage = effective.EmptyMessage?.Value,
                    ClickBehaviour = effective.ClickBehaviour?.Value,
                    ClickHandlers = effective.ClickHandlers,
                    // Клик-значения слота живут в display-кадре родительской оси (to_zone):
                    // для фильтров по storage-колонкам они конвертируются инверсией графа.
                    FlowPath = flowPath,
                };
            }
            catch (Exception ex)
            {
                DiagramKindRegistry.TryResolve(slot.Diagram.Kind, out var errorKind);
                renders[slotRef] = new CardSlotRenderResult(
                    slotRef,
                    slot.Diagram.Kind,
                    errorKind?.DataFamily ?? string.Empty,
                    errorKind is null ? string.Empty : vizPlugins.Resolve(errorKind.DataFamily),
                    Error: RenderErrorFormatter.Describe(ex, errorContext, slotRef),
                    FormatDefaults: document.ResolvedFormatDefaults);
            }
        }

        return renders;
    }

    private static IEnumerable<string> EnumerateCardFilters(CardDefinition card)
    {
        foreach (var name in card.BoundFilters)
        {
            yield return name;
        }

        foreach (var name in card.LocalFilters)
        {
            yield return name;
        }
    }

    private async Task<object> FamilyPayloadAsync(
        string familyId,
        CardDefinition effective,
        SpecLibrary? library,
        DashSpec.Abstractions.Data.TypedRowBatch rows,
        FilterState filters,
        IReadOnlyDictionary<string, FilterDefinition> filterIndex,
        CardDefinition authored,
        DashboardDocument document,
        string? specDirectory,
        IDataSourceConnector connector,
        ReportTimePolicy reportTime,
        CancellationToken cancellationToken,
        bool withPriorPeriod = true)
    {
        DataFamilyBuilders.TryGet(familyId, out var builder);
        var context = new FamilyBuildContext
        {
            Card = effective,
            Library = library,
            Rows = rows,
            Filters = filters,
            FilterIndex = filterIndex,
            CardFilterNames = [.. EnumerateCardFilters(authored)],
            ColorPalette = document.ColorPalette?.Value,
            QueryWithFilters = withPriorPeriod
                ? async priorFilters =>
                {
                    var priorRows = await rowReader.ReadAsync(
                        effective,
                        () => QueryCompiler.Compile(
                            effective,
                            priorFilters,
                            filterIndex,
                            document,
                            document.SqlDialect,
                            specDirectory,
                            reportTimePolicy: reportTime),
                        connector,
                        cancellationToken).ConfigureAwait(false);
                    return DataFlowCardDataPipeline.ApplyTransforms(document, effective, priorRows, priorFilters);
                }
                : null,
        };
        return await builder.BuildAsync(context).ConfigureAwait(false);
    }
    private ReportTimePolicy ResolveReportTime(DashboardDocument document) =>
        ReportTimePolicyResolver.ResolveEffective(
            document.TimePolicy?.Value,
            viewerContext.ReportTimeSettings,
            LabelFormat.DisplayTimeZone?.Id);
}

using DashSpec.Modeling.Core;
using DashSpec.Modeling.Parse.Layout;
using WiringNodeKey = AIGuiders.Platform.Modeling.Core.Identity.Identity<DashSpec.Modeling.Core.WiringNodeEntity, DashSpec.Modeling.Core.SymbolName>;

namespace DashSpec.Execution.Runtime;

/// <summary>
/// Assembles the <see cref="SlotPlane"/> ([presentation/layout/assembled-slot-plane]): the correspondence — compiled thing ↔
/// its visual entry — the same relation by which things were added to the document at compile,
/// only the visual layer. Every input is an existing planner/compactor function the render path
/// calls today; the invocation moves here — once per document revision, at the report bootstrap.
/// The render then reads the assembled model and places ([presentation/layout/assembled-slot-plane, slot-plane.assembled-once-per-revision]).
/// </summary>
public static class SlotPlaneBuilder
{
    public static SlotPlane Build(
        DashboardDocument document,
        SpecLibrary? library = null,
        string? entryId = null,
        string? initialSectionId = null,
        string? initialPageId = null)
    {
        ArgumentNullException.ThrowIfNull(document);

        var nodes = document.WiringGraph.Nodes;
        var boards = new Dictionary<BoardRoute, IReadOnlyList<Slot>>(BoardRouteComparer.Instance);
        var nestedBoards = new Dictionary<string, IReadOnlyList<Slot>>(StringComparer.OrdinalIgnoreCase);
        var toolbars = new Dictionary<BoardRoute, IReadOnlyList<Slot>>(BoardRouteComparer.Instance);

        var interiors = new Dictionary<string, IReadOnlyList<Slot>>(StringComparer.OrdinalIgnoreCase);
        var chrome = new Dictionary<string, IReadOnlyList<Slot>>(StringComparer.OrdinalIgnoreCase);
        foreach (var card in document.Cards)
        {
            interiors[card.Id] = PlanInterior(document, card, nodes, library);
            chrome[card.Id] = PlanChrome(document, card, nodes);
        }

        if (document.Sections.Count == 0)
        {
            // Sectionless document: one implicit route; the fallback planning over all cards.
            var route = new BoardRoute { SectionId = null, PageId = null };
            boards[route] = PlanSectionlessBoard(document, library, nodes, interiors);
            toolbars[route] = PlanToolbar(document, sectionId: null, pageId: null, nodes);
        }
        else
        {
            foreach (var section in document.Sections)
            {
                var pages = PageSectionScope.FilterForSection(document.Pages?.Value, section.Id);
                if (pages.Count == 0)
                {
                    var route = new BoardRoute { SectionId = Some(section.Id), PageId = null };
                    boards[route] = PlanBoard(document, library, section.Id, pageId: null, nodes, nestedBoards, interiors);
                    toolbars[route] = PlanToolbar(document, section.Id, pageId: null, nodes);
                    continue;
                }

                foreach (var page in pages)
                {
                    var route = new BoardRoute { SectionId = Some(section.Id), PageId = Some(page.Id) };
                    boards[route] = PlanBoard(document, library, section.Id, page.Id, nodes, nestedBoards, interiors);
                    toolbars[route] = PlanToolbar(document, section.Id, page.Id, nodes);
                }
            }
        }

        // 4. Shell ([presentation/layout/assembled-slot-plane, slot-plane.shell-is-a-grid-from-host-module]): the shell grid is NOT part of the dashboard plane —
        // it comes from the host module (scope-host layout board, [host/host-shell/dashhost-module]) and is rendered
        // by the host itself before the dashboard; the dashboard plane starts at its content slot.

        return new SlotPlane
        {
            Boards = boards,
            Toolbars = toolbars,
            CardInteriors = interiors,
            CardFilterChrome = chrome,
            InitialRoute = PlanInitialRoute(document, entryId, initialSectionId, initialPageId),
        };
    }

    /// <summary>
    /// Nested boards ([presentation/layout/assembled-slot-plane]): a nest/group slot's inner grid, assembled from the
    /// declared board rows — the same math the render ran per request (SectionLayoutPlanner's
    /// inner resolution), consumed here at assembly. The inner cards are Card slots of the
    /// same HostSectionBoard scope; the inner placements are the resolved row cells.
    /// </summary>
    static void PlanNestedBoards(
        DashboardDocument document,
        SectionLayoutContext context,
        int columns,
        IReadOnlyDictionary<WiringNodeKey, WiringNode> nodes,
        Dictionary<string, IReadOnlyList<Slot>> nestedBoards,
        IReadOnlyDictionary<string, IReadOnlyList<Slot>> interiors)
    {
        var board = context.Board;
        if (board is null)
        {
            return;
        }

        foreach (var entry in board.Entries)
        {
            switch (entry)
            {
                case LayoutBoardEntry.NestRow nest:
                    nestedBoards[nest.Item.Id] = PlanInnerBoard(
                        document, context, columns, nest.Item.Id, nest.Item.Rows, nodes, interiors);
                    break;
                case LayoutBoardEntry.GroupRow group:
                    nestedBoards[group.Item.Id] = PlanInnerBoard(
                        document, context, columns, group.Item.Id, group.Item.Rows, nodes, interiors);
                    break;
            }
        }
    }

    static IReadOnlyList<Slot> PlanInnerBoard(
        DashboardDocument document,
        SectionLayoutContext context,
        int columns,
        string containerId,
        IReadOnlyList<IReadOnlyList<string>> rows,
        IReadOnlyDictionary<WiringNodeKey, WiringNode> nodes,
        IReadOnlyDictionary<string, IReadOnlyList<Slot>> interiors)
    {
        var slots = new List<Slot>();
        var row = 0;
        foreach (var cells in rows)
        {
            row++;
            // The row's cells share the board width by weight (presentation/layout/assembled-slot-plane, slot-plane.cell-model-star-sizing; the same
            // distribution LayoutBoardRowPlacer.PlaceRow applies to top-level rows) —
            // a bare span per cell squeezed group cards into single tracks.
            var weights = cells
                .Select(cell => LayoutBoardCellParser.parseCell(cell, $"Board '{containerId}' inner", row).Item2)
                .ToList();
            var totalWeight = weights.Sum();
            if (totalWeight <= 0)
            {
                throw new DashSpecParseException(
                    $"Board '{containerId}' inner: row {row} has invalid weights.");
            }

            var col = 1;
            var allocated = 0;
            for (var i = 0; i < cells.Count; i++)
            {
                var (refToken, _) = LayoutBoardCellParser.parseCell(cells[i], $"Board '{containerId}' inner", row);
                var span = i == cells.Count - 1
                    ? columns - allocated
                    : Math.Max(columns * weights[i] / totalWeight, 1);
                var cardId = CardLayoutRefBridge.Resolve(
                    refToken, context.SectionCards, $"Board '{containerId}' inner");
                if (!nodes.TryGetValue(WiringNodeIdModule.create(cardId), out var node))
                {
                    throw new DashSpecParseException(
                        $"Slot plane correspondence failed: no document-graph node for '{cardId}' " +
                        $"(nested board '{containerId}').");
                }

                slots.Add(new Slot
                {
                    Node = node,
                    Placement = PlacementVariantsPlanning.For(new PlacementDefinition(row, col, span), columns),
                    Scope = LayoutSlotScope.HostSectionBoard,
                    Provenance = PlacementProvenance.Declared,
                    Inner = ResolveInnerContainer(node, columns, nestedBoards: null, interiors, context.Board),
                });
                col += span;
                allocated += span;
            }
        }

        return slots;
    }

    /// <summary>Effective board per route: the page board overrides the section board ([presentation/layout/assembled-slot-plane, «Доска на маршрут, жилец — узел графа»]).</summary>
    static IReadOnlyList<Slot> PlanBoard(
        DashboardDocument document,
        SpecLibrary? library,
        string sectionId,
        string? pageId,
        IReadOnlyDictionary<WiringNodeKey, WiringNode> nodes,
        Dictionary<string, IReadOnlyList<Slot>> nestedBoards,
        IReadOnlyDictionary<string, IReadOnlyList<Slot>> interiors)
    {
        var columns = document.Layout.Columns;
        var context = SectionLayoutCompactor.ResolveContext(document, sectionId, pageId);
        var compact = SectionLayoutCompactor.Compact(document, sectionId, library, pageId);
        var declared = new HashSet<string>(compact.Keys, StringComparer.OrdinalIgnoreCase);

        // The nested boards of this route's board ([presentation/layout/assembled-slot-plane]): nests/groups inner grids.
        PlanNestedBoards(document, context, columns, nodes, nestedBoards, interiors);

        IReadOnlyList<LayoutSlotDescriptor> descriptors;
        IReadOnlyDictionary<string, PlacementDefinition>? midOverrides = null;
        IReadOnlyDictionary<string, PlacementDefinition>? narrowOverrides = null;
        if (SectionLayoutCompactor.TryBuildLayoutPlan(context) is { } plan)
        {
            descriptors = LayoutSlotEngine.PlanHostSectionBoard(
                plan,
                columns,
                token => SectionLayoutCompactor.ResolveCardRef(context, token));
            if (context.Board?.MidEntries?.Value is { Count: > 0 } midEntries)
            {
                var midBoard = new LayoutBoardDefinition(midEntries, context.Board.ModuleScope, context.Board.GridColumns, null, null);
                midOverrides = SectionLayoutPlanner.Plan(midBoard, context.SectionCards, PlacementVariantsPlanning.MidColumns(columns), sectionId).AllCardPlacements;
            }
            if (context.Board?.NarrowEntries?.Value is { Count: > 0 } narrowEntries)
            {
                var narrowBoard = new LayoutBoardDefinition(narrowEntries, context.Board.ModuleScope, context.Board.GridColumns, null, null);
                narrowOverrides = SectionLayoutPlanner.Plan(narrowBoard, context.SectionCards, PlacementVariantsPlanning.NarrowColumns(columns), sectionId).AllCardPlacements;
            }
        }
        else
        {
            var cards = context.SectionCards
                .Select(card => (card.Id, ResolveDataFamily(card, library, document)))
                .ToList();
            descriptors = LayoutSlotEngine.PlanHostSectionBoardCards(cards, compact, columns);
        }

        return descriptors
            .Select(descriptor => ToSlot(
                descriptor,
                columns,
                nodes,
                provenance: declared.Contains(descriptor.Token)
                    ? PlacementProvenance.Declared
                    : PlacementProvenance.RecordedDefault,
                inner: ResolveDescriptorInner(descriptor, columns, nodes, nestedBoards, interiors, context.Board),
                midOverrides: midOverrides,
                narrowOverrides: narrowOverrides))
            .ToList();
    }

    /// <summary>Sectionless document: the fallback planning — family defaults recorded ([presentation/layout/assembled-slot-plane]).</summary>
    static IReadOnlyList<Slot> PlanSectionlessBoard(
        DashboardDocument document,
        SpecLibrary? library,
        IReadOnlyDictionary<WiringNodeKey, WiringNode> nodes,
        IReadOnlyDictionary<string, IReadOnlyList<Slot>> interiors)
    {
        var columns = document.Layout.Columns;
        var cards = document.Cards
            .Select(card => (card.Id, ResolveDataFamily(card, library, document)))
            .ToList();
        var declared = document.Cards
            .Where(card => card.Placement is not null)
            .Select(card => card.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var descriptors = LayoutSlotEngine.PlanHostSectionBoardCards(
            cards,
            new Dictionary<string, PlacementDefinition>(StringComparer.OrdinalIgnoreCase),
            columns);

        return descriptors
            .Select(descriptor => ToSlot(
                descriptor,
                columns,
                nodes,
                provenance: declared.Contains(descriptor.Token)
                    ? PlacementProvenance.Declared
                    : PlacementProvenance.RecordedDefault,
                inner: ResolveDescriptorInner(descriptor, columns, nodes, nestedBoards: null, interiors, board: null)))
            .ToList();
    }

    /// <summary>
    /// Toolbar per route: the page toolbar board when declared, the document-level toolbar otherwise;
    /// unplaced names get the recorded fallback row (the formula from DashboardPageController, [presentation/layout/assembled-slot-plane, slot-plane.defaults-are-recorded]).
    /// </summary>
    static IReadOnlyList<Slot> PlanToolbar(
        DashboardDocument document,
        string? sectionId,
        string? pageId,
        IReadOnlyDictionary<WiringNodeKey, WiringNode> nodes)
    {
        var columns = document.Layout.Columns;
        List<string> names;
        Dictionary<string, PlacementDefinition> placements;

        var board = PageToolbarResolver.ResolveActiveToolbarBoard(document, sectionId, pageId)
                    ?? document.ToolbarBoard?.Value;
        if (board is not null)
        {
            // The scope module's own grid drawing sets the tracks for its placements
            // ([presentation/layout/assembled-slot-plane, slot-plane.grid-drawn-with-empty-cells]); the document grid is the default.
            columns = board.GridColumns > 0 ? board.GridColumns : columns;
            names = board.Rows
                .SelectMany(row => row)
                .Select(cell => LayoutBoardCellParser.parseCell(cell, "Toolbar board", 1).Item1)
                .Where(token => token != "[]")
                .ToList();
            placements = new Dictionary<string, PlacementDefinition>(
                ToolbarLayoutCompactor.CompactVisible(document, names.ToHashSet(StringComparer.OrdinalIgnoreCase), board),
                StringComparer.OrdinalIgnoreCase);
        }
        else
        {
            names = document.DashboardFilters.ToList();
            placements = new Dictionary<string, PlacementDefinition>(
                ToolbarLayoutCompactor.Compact(document),
                StringComparer.OrdinalIgnoreCase);
        }

        // Recorded fallback row — the unplaced names (the render formula, moved to assembly).
        var unplaced = names.Where(name => !placements.ContainsKey(name)).ToList();
        if (unplaced.Count > 0)
        {
            var row = placements.Count == 0
                ? 1
                : placements.Values.Max(placement => placement.Row) + 1;
            var column = 1;
            foreach (var (name, span) in ToolbarLayoutCompactor.FallbackSpans(document, unplaced, columns))
            {
                placements[name] = new PlacementDefinition(row, column, span);
                column += span;
            }
        }

        var recorded = unplaced.ToHashSet(StringComparer.OrdinalIgnoreCase);

        // A derived filter stands on the toolbar as its grain and source controls — the list the render shows
        // (DeriveToolbarExpander). The plane carries the same two controls in place of the target, sharing its slot.
        ExpandDerivedTarget(document, sectionId, pageId, names, placements, recorded);

        return LayoutSlotEngine.PlanHostPageToolbar(names, placements)
            .Select(descriptor => ToSlot(
                descriptor,
                columns,
                nodes,
                provenance: recorded.Contains(descriptor.Token)
                    ? PlacementProvenance.RecordedDefault
                    : PlacementProvenance.Declared))
            .ToList();
    }

    /// <summary>
    /// Replaces the derived filter of the toolbar with its grain and source controls and splits the derived
    /// slot between them: a third of the span for the grain (a word), the rest for the source date. A slot too
    /// narrow for both leaves the second control without a column (0 = the grid flows it after the first).
    /// The controls keep the provenance of the derived slot.
    /// </summary>
    static void ExpandDerivedTarget(
        DashboardDocument document,
        string? sectionId,
        string? pageId,
        List<string> names,
        Dictionary<string, PlacementDefinition> placements,
        HashSet<string> recorded)
    {
        var derive = PageToolbarResolver.ResolveUsageDateDerive(document, sectionId, pageId);
        if (derive is null)
        {
            return;
        }

        var index = names.FindIndex(name =>
            string.Equals(name, derive.TargetFilter, StringComparison.OrdinalIgnoreCase));
        if (index < 0 || !placements.TryGetValue(names[index], out var slot))
        {
            return;
        }

        var filterIndex = document.Filters.ToDictionary(
            filter => filter.Name,
            filter => filter,
            StringComparer.OrdinalIgnoreCase);
        var controls = DeriveToolbarExpander.DeriveControls(derive, filterIndex);
        if (controls.Count == 0)
        {
            return;
        }

        var wasRecorded = recorded.Remove(names[index]);
        names.RemoveAt(index);
        placements.Remove(derive.TargetFilter);

        var column = slot.Col;
        var rest = slot.Span;
        for (var i = 0; i < controls.Count; i++)
        {
            var isLast = i == controls.Count - 1;
            var span = isLast
                ? Math.Max(1, rest)
                : Math.Clamp(slot.Span / (controls.Count + 1), 1, Math.Max(1, rest - 1));

            placements[controls[i]] = new PlacementDefinition(
                slot.Row,
                span <= rest ? column : 0,
                span);
            names.Insert(index + i, controls[i]);
            if (wasRecorded)
            {
                recorded.Add(controls[i]);
            }

            column += span;
            rest -= span;
        }
    }

    /// <summary>The interior of one card planned on its own, for a card whose board the viewer changed.</summary>
    public static IReadOnlyList<Slot> PlanInterior(
        DashboardDocument document,
        CardDefinition card,
        SpecLibrary? library = null) =>
        PlanInterior(document, card, document.WiringGraph.Nodes, library);

    /// <summary>Card interior: the declared board or the synthesized default ([presentation/layout/assembled-slot-plane]).</summary>
    static IReadOnlyList<Slot> PlanInterior(
        DashboardDocument document,
        CardDefinition card,
        IReadOnlyDictionary<WiringNodeKey, WiringNode> nodes,
        SpecLibrary? library = null)
    {
        var columns = document.Layout.Columns;
        var resolvedKind = CardResolver.ResolveKind(card, library, document.DashboardFilters);
        var legendSpec = LegendSlotSpec.Resolve(card, library, resolvedKind, document.DashboardFilters);
        var placements = CardInteriorLayoutCompactor.Compact(card, document.Filters, columns, legendSpec);
        var prepared = CardInteriorLayoutCompactor.PrepareInteriorBoard(card, legendSpec, columns);
        var primarySlotRef = CardDiagramSlotCatalog.ResolvePrimarySlotRef(card);
        var secondaryRefs = CardDiagramSlotCatalog.ResolveSlots(card).Keys
            .Where(slotRef => !string.Equals(slotRef, primarySlotRef, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var expandedInteriorBoard = card.InteriorBoard is not null ? prepared.Board : null;
        var declaredTokens = expandedInteriorBoard is { } interiorBoard
            ? InteriorDeclaredTokens(interiorBoard, card)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var synthesized = card.InteriorBoard is null;

        IReadOnlyDictionary<string, PlacementDefinition>? midOverrides = null;
        IReadOnlyDictionary<string, PlacementDefinition>? narrowOverrides = null;
        if (prepared.Board.MidEntries?.Value is { Count: > 0 } midEntries)
        {
            var midBoard = new LayoutBoardDefinition(midEntries, prepared.Board.ModuleScope, prepared.Board.GridColumns, null, null);
            midOverrides = LayoutBoardPlacer.Resolve(
                midBoard,
                PlacementVariantsPlanning.MidColumns(columns),
                $"Card '{card.Id}' interior mid",
                token => CardInteriorSlotResolver.Resolve(token, card, document.Filters));
        }

        if (prepared.Board.NarrowEntries?.Value is { Count: > 0 } narrowEntries)
        {
            var narrowBoard = new LayoutBoardDefinition(narrowEntries, prepared.Board.ModuleScope, prepared.Board.GridColumns, null, null);
            narrowOverrides = LayoutBoardPlacer.Resolve(
                narrowBoard,
                PlacementVariantsPlanning.NarrowColumns(columns),
                $"Card '{card.Id}' interior narrow",
                token => CardInteriorSlotResolver.Resolve(token, card, document.Filters));
        }

        // plugins/input/input-module: a previewed card is planned in its simplified form, whose only slot is the primary
        // one — its node is there even when the card never wired it.
        var interiorNodes = WithSynthesizedSlotNodes(nodes, card, placements);
        return LayoutSlotEngine.PlanCardInterior(placements, card.LocalFilters, secondaryRefs)
            .Select(descriptor =>
            {
                // The wiring convention for card-scoped slots/filters: bare names — the card
                // scope lives on the edges; the node id is the token as is (no composition).
                var nodeId = descriptor.Token;
                var isLegend = string.Equals(descriptor.Token, CardInteriorSlots.Legend, StringComparison.OrdinalIgnoreCase);
                var provenance = isLegend
                    ? (prepared.AuthoredLegend && !synthesized
                        ? PlacementProvenance.Declared
                        : PlacementProvenance.RecordedDefault)
                    : (synthesized || !declaredTokens.Contains(descriptor.Token)
                        ? PlacementProvenance.RecordedDefault
                        : PlacementProvenance.Declared);
                return ToSlot(
                    descriptor,
                    columns,
                    interiorNodes,
                    provenance,
                    nodeId,
                    midOverrides: midOverrides,
                    narrowOverrides: narrowOverrides);
            })
            .ToList();
    }

    /// <summary>
    /// The primary slot (<c>__diagram__</c>) and the legend slot (<c>legend</c>) are planned without wiring:
    /// their nodes are supplied for this planning only, the way the filter chrome supplies its <c>apply</c> node.
    /// The document graph is not changed.
    /// </summary>
    static IReadOnlyDictionary<WiringNodeKey, WiringNode> WithSynthesizedSlotNodes(
        IReadOnlyDictionary<WiringNodeKey, WiringNode> nodes,
        CardDefinition card,
        IReadOnlyDictionary<string, PlacementDefinition> placements)
    {
        Dictionary<WiringNodeKey, WiringNode>? withNodes = null;
        if (placements.ContainsKey(CardInteriorSlots.Diagram))
        {
            var key = WiringNodeIdModule.create(CardInteriorSlots.Diagram);
            if (!nodes.ContainsKey(key))
            {
                withNodes = new Dictionary<WiringNodeKey, WiringNode>(nodes)
                {
                    [key] = new WiringNode(key, WiringNodeKind.Slot, Some($"card:{card.Id}")),
                };
            }
        }

        if (placements.ContainsKey(CardInteriorSlots.Legend))
        {
            var key = WiringNodeIdModule.create(CardInteriorSlots.Legend);
            if (!nodes.ContainsKey(key))
            {
                withNodes ??= new Dictionary<WiringNodeKey, WiringNode>(nodes);
                withNodes[key] = new WiringNode(key, WiringNodeKind.Chrome, Some($"card:{card.Id}"));
            }
        }

        return withNodes ?? nodes;
    }

    /// <summary>Card local filter chrome: the declared board's cells ([presentation/layout/assembled-slot-plane]).</summary>
    static IReadOnlyList<Slot> PlanChrome(
        DashboardDocument document,
        CardDefinition card,
        IReadOnlyDictionary<WiringNodeKey, WiringNode> nodes)
    {
        var placements = CardLocalFilterChromeCompactor.Compact(card, document.Filters, document.Layout.Columns);
        var recorded = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            CardLocalFilterChromeCompactor.ApplySlotId,
        };

        return LayoutSlotEngine.PlanScoped(
                LayoutSlotScope.CardFilterChrome,
                placements,
                token => LayoutSlotContentKind.Filter)
            .Select(descriptor =>
            {
                var nodeId = descriptor.Token;
                var typedId = WiringNodeIdModule.create(nodeId);
                if (!nodes.TryGetValue(typedId, out var node))
                {
                    if (string.Equals(nodeId, CardLocalFilterChromeCompactor.ApplySlotId, StringComparison.OrdinalIgnoreCase))
                    {
                        node = new WiringNode(
                            typedId,
                            WiringNodeKind.Chrome,
                            Some($"card:{card.Id}"));
                    }
                    else
                    {
                        throw new DashSpecParseException(
                            $"Slot plane correspondence failed: no document-graph node for '{nodeId}' " +
                            $"(scope {descriptor.Scope}, kind {descriptor.ContentKind}).");
                    }
                }

                return new Slot
                {
                    Node = node,
                    Placement = PlacementVariantsPlanning.ForFixedMid(descriptor.Placement),
                    Scope = descriptor.Scope,
                    Provenance = recorded.Contains(descriptor.Token)
                        ? PlacementProvenance.RecordedDefault
                        : PlacementProvenance.Declared,
                };
            })
            .ToList();
    }

    static VisualRoute PlanInitialRoute(
        DashboardDocument document,
        string? entryId,
        string? initialSectionId,
        string? initialPageId = null)
    {
        // Sectionless documents are legitimate (the demo corpus): the implicit route, recorded.
        var sectionId = initialSectionId is { Length: > 0 }
            ? initialSectionId
            : document.Sections.FirstOrDefault()?.Id ?? "";

        var pageId = initialPageId is { Length: > 0 }
            ? initialPageId
            : sectionId.Length == 0
                ? ""
                : PageSectionScope
                    .FilterForSection(document.Pages?.Value, sectionId)
                    .FirstOrDefault()
                    ?.Id ?? "";

        return new VisualRoute
        {
            EntryId = entryId ?? "",
            SectionId = sectionId,
            PageId = pageId,
        };
    }

    /// <summary>
    /// The card's diagram family — from the resolved kind (preset cards resolve their kind
    /// through the library, [language/document/import-namespaces] composer path; the same call SectionLayoutCompactor makes).
    /// </summary>
    static string ResolveDataFamily(CardDefinition card, SpecLibrary? library, DashboardDocument document) =>
        DiagramKindRegistry.Resolve(CardResolver.ResolveKind(card, library, document.DashboardFilters)).DataFamily;

    static HashSet<string> InteriorDeclaredTokens(LayoutBoardDefinition board, CardDefinition card)
    {
        var tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in board.Rows)
        {
            foreach (var cell in row)
            {
                tokens.Add(LayoutBoardCellParser.parseCell(cell, $"Card '{card.Id}' interior", 1).Item1);
            }
        }

        return tokens;
    }

    static Slot ToSlot(
        LayoutSlotDescriptor descriptor,
        int wideColumns,
        IReadOnlyDictionary<WiringNodeKey, WiringNode> nodes,
        PlacementProvenance provenance,
        string? nodeId = null,
        bool fixedMid = false,
        Microsoft.FSharp.Core.FSharpOption<SlotContainer>? inner = null,
        IReadOnlyDictionary<string, PlacementDefinition>? midOverrides = null,
        IReadOnlyDictionary<string, PlacementDefinition>? narrowOverrides = null)
    {
        var id = nodeId ?? descriptor.Token;
        if (!nodes.TryGetValue(WiringNodeIdModule.create(id), out var node))
        {
            throw new DashSpecParseException(
                $"Slot plane correspondence failed: no document-graph node for '{id}' " +
                $"(scope {descriptor.Scope}, kind {descriptor.ContentKind}).");
        }

        var variants = fixedMid
            ? PlacementVariantsPlanning.ForFixedMid(descriptor.Placement)
            : PlacementVariantsPlanning.For(descriptor.Placement, wideColumns);

        if (midOverrides is not null && midOverrides.TryGetValue(id, out var midOverride))
        {
            variants = new PlacementVariants(variants.Wide, midOverride, variants.Narrow);
        }

        if (narrowOverrides is not null && narrowOverrides.TryGetValue(id, out var narrowOverride))
        {
            variants = new PlacementVariants(variants.Wide, variants.Mid, narrowOverride);
        }

        return new Slot
        {
            Node = node,
            Placement = variants,
            Scope = descriptor.Scope,
            Provenance = provenance,
            Inner = inner,
        };
    }

    static Microsoft.FSharp.Core.FSharpOption<SlotContainer>? ResolveDescriptorInner(
        LayoutSlotDescriptor descriptor,
        int columns,
        IReadOnlyDictionary<WiringNodeKey, WiringNode> nodes,
        IReadOnlyDictionary<string, IReadOnlyList<Slot>>? nestedBoards,
        IReadOnlyDictionary<string, IReadOnlyList<Slot>> interiors,
        LayoutBoardDefinition? board)
    {
        if (!nodes.TryGetValue(WiringNodeIdModule.create(descriptor.Token), out var node))
        {
            return null;
        }

        return ResolveInnerContainer(node, columns, nestedBoards, interiors, board);
    }

    static Microsoft.FSharp.Core.FSharpOption<SlotContainer>? ResolveInnerContainer(
        WiringNode node,
        int columns,
        IReadOnlyDictionary<string, IReadOnlyList<Slot>>? nestedBoards,
        IReadOnlyDictionary<string, IReadOnlyList<Slot>> interiors,
        LayoutBoardDefinition? board)
    {
        var nodeIdText = WiringNodeIdModule.value(node.Id);
        if (node.Kind == WiringNodeKind.Card &&
            interiors.TryGetValue(nodeIdText, out var interiorSlots))
        {
            var rows = interiorSlots.Count == 0 ? 1 : interiorSlots.Max(s => Math.Max(s.Placement.Wide.Row, 1));
            return Microsoft.FSharp.Core.FSharpOption<SlotContainer>.Some(new SlotContainer
            {
                Scope = LayoutSlotScope.CardInterior,
                Rows = rows,
                Columns = columns,
                Title = null,
                Slots = interiorSlots,
            });
        }

        if ((node.Kind == WiringNodeKind.Nest || node.Kind == WiringNodeKind.Group) &&
            nestedBoards is not null &&
            nestedBoards.TryGetValue(nodeIdText, out var innerSlots))
        {
            var groupTitle = node.Kind == WiringNodeKind.Group
                ? board?.Entries
                    .OfType<LayoutBoardEntry.GroupRow>()
                    .FirstOrDefault(g => string.Equals(g.Item.Id, nodeIdText, StringComparison.OrdinalIgnoreCase))
                    ?.Item.Title
                : null;
            var rows = innerSlots.Count == 0 ? 1 : innerSlots.Max(s => Math.Max(s.Placement.Wide.Row, 1));
            return Microsoft.FSharp.Core.FSharpOption<SlotContainer>.Some(new SlotContainer
            {
                Scope = LayoutSlotScope.HostSectionBoard,
                Rows = rows,
                Columns = columns,
                Title = groupTitle,
                Slots = innerSlots,
            });
        }

        return null;
    }

    static Microsoft.FSharp.Core.FSharpOption<string> Some(string value) =>
        Microsoft.FSharp.Core.FSharpOption<string>.Some(value);

    sealed class BoardRouteComparer : IEqualityComparer<BoardRoute>
    {
        public static readonly BoardRouteComparer Instance = new();

        public bool Equals(BoardRoute? left, BoardRoute? right)
        {
            if (ReferenceEquals(left, right))
            {
                return true;
            }

            if (left is null || right is null)
            {
                return false;
            }

            return string.Equals(OptionId(left.SectionId), OptionId(right.SectionId), StringComparison.OrdinalIgnoreCase)
                && string.Equals(OptionId(left.PageId), OptionId(right.PageId), StringComparison.OrdinalIgnoreCase);
        }

        public int GetHashCode(BoardRoute route) =>
            StringComparer.OrdinalIgnoreCase.GetHashCode(OptionId(route.SectionId))
                ^ StringComparer.OrdinalIgnoreCase.GetHashCode(OptionId(route.PageId));

        static string OptionId(Microsoft.FSharp.Core.FSharpOption<string> option) =>
            option is null ? "" : option.Value ?? "";
    }
}

using DashSpec.Abstractions.Plugins;
using System.Diagnostics.CodeAnalysis;
using DashSpec.Execution.Runtime;
using DashSpec.Execution.Compilation;
using DashSpec.Core.Interaction;
using DashSpec.Execution.Parsing;
using DashSpec.Abstractions.Viewer;
using DashSpec.Composition.Plugins;
using DashSpec.Surface.Blazor.Composition;
using DashSpec.Modeling.Core;
using DashSpec.Modeling.Parse.Card;
using DashSpec.Modeling.Parse.Layout;
using DashSpec.Surface.Blazor.Commands;
using DashSpec.Surface.Blazor.Services.Diagnostics;
using DashSpec.Surface.Blazor.Services.Loading;
using DashSpec.Viz;
using DashSpec.Viz.Platform;
using DashSpec.Surface.Blazor.Services.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace DashSpec.Surface.Blazor.Services.Presentation;

/// <summary>Page-level UI state for the dashboard home page.</summary>
public sealed class DashboardPageController : IDisposable
{
    private readonly IDashboardSession _session;
    private readonly IOnClickInteractionService _interactions;
    private readonly DashSpecActionDispatcher _actions;
    private readonly ICardViewState _cardViewState;
    private readonly ICardVizDisplayState _vizDisplayState;
    private readonly CatalogSourceState _catalogState;
    private readonly DashboardFilterUiState _filters;
    private readonly DashboardRefreshCoordinator _refresh;
    private readonly IDashboardCultureAmbient _cultureAmbient;
    private readonly IDevSpecReloadSignal? _reloadNotifier;
    private readonly LoadTrace _loadTrace;
    private readonly ILogger<DashboardPageController> _logger;
    private readonly NavigationManager _navigation;
    private readonly ICatalogUsageClient _catalogUsage;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ICardCellDrillState _cellDrill;
    private readonly ICardFoldState _cardFold;
    private readonly CardLocalFilterUiStore _cardLocalFilters;
    private readonly ReportFormatDefaultsAmbient _reportFormatDefaults;
    private readonly HashSet<string> _hiddenSectionIds = new(StringComparer.OrdinalIgnoreCase);

    public DashboardPageController(
        IDashboardSession session,
        IOnClickInteractionService interactions,
        DashSpecActionDispatcher actions,
        ICardViewState cardViewState,
        ICardVizDisplayState vizDisplayState,
        CatalogSourceState catalogState,
        DashboardFilterUiState filters,
        DashboardRefreshCoordinator refresh,
        IDashboardCultureAmbient cultureAmbient,
        IWebHostEnvironment environment,
        IDevSpecReloadSignal reloadNotifier,
        LoadTrace loadTrace,
        ILogger<DashboardPageController> logger,
        NavigationManager navigation,
        ICatalogUsageClient catalogUsage,
        IHttpContextAccessor httpContextAccessor,
        ICardCellDrillState cellDrill,
        ICardFoldState cardFold,
        CardLocalFilterUiStore cardLocalFilters,
        ReportFormatDefaultsAmbient reportFormatDefaults)
    {
        _session = session;
        _interactions = interactions;
        _actions = actions;
        _cardViewState = cardViewState;
        _vizDisplayState = vizDisplayState;
        _catalogState = catalogState;
        _filters = filters;
        _refresh = refresh;
        _cultureAmbient = cultureAmbient;
        _loadTrace = loadTrace;
        _logger = logger;
        _navigation = navigation;
        _catalogUsage = catalogUsage;
        _httpContextAccessor = httpContextAccessor;
        _cellDrill = cellDrill;
        _cardFold = cardFold;
        _cardLocalFilters = cardLocalFilters;
        _reportFormatDefaults = reportFormatDefaults;
        _refresh.StateChanged += OnRefreshStateChanged;
        if (environment.IsDevelopment())
        {
            _reloadNotifier = reloadNotifier;
            _reloadNotifier.Changed += OnDevSpecFileChanged;
        }
    }

    public event Action? Changed;

    public bool SyncBrowserUrl { get; set; }

    private bool _suppressUrlSync;

    /// <summary>Marshals UI updates to the Blazor renderer (set from the page component).</summary>
    public Func<Func<Task>, Task>? UiDispatcher
    {
        get => _refresh.UiDispatcher;
        set => _refresh.UiDispatcher = value;
    }

    public bool Loaded { get; private set; }

    /// <summary>Bumped after background distinct-value load so card filter widgets refresh.</summary>
    public int FieldOptionsRevision { get; private set; }
    public bool Busy => _refresh.Busy;
    public bool Switching { get; private set; }
    public string? Error { get; private set; }
    public string? CommandError { get; private set; }
    public string? LoadedSpecSource { get; private set; }
    public IReadOnlyList<CardRenderResult> Cards => _refresh.Cards;
    public DashboardFilterUiState FilterState => _filters;
    public Dictionary<string, DateOnly> DateFrom => _filters.DateFrom;
    public Dictionary<string, DateOnly> DateTo => _filters.DateTo;
    public Dictionary<string, HashSet<string>> SelectedFields => _filters.SelectedFields;

    public Dictionary<string, DateOnly> CardLocalDateFrom(string cardId) => _cardLocalFilters.DateFromBinding(cardId);

    public Dictionary<string, DateOnly> CardLocalDateTo(string cardId) => _cardLocalFilters.DateToBinding(cardId);

    public Dictionary<string, HashSet<string>> CardLocalSelectedFields(string cardId) =>
        _cardLocalFilters.SelectedFieldsBinding(cardId);

    public Dictionary<string, int> CardLocalTopLimits(string cardId) => _cardLocalFilters.TopLimitsBinding(cardId);
    public Dictionary<string, int> TopLimits => _filters.TopLimits;
    public FilterCardBindings FiltersToCards { get; private set; } = FilterCardBindings.Empty;
    public Dictionary<string, PlacementDefinition> SectionPlacements { get; private set; } =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Effective toolbar grid: a scope module's own grid drawing wins over the
    /// document grid (presentation/layout/assembled-slot-plane, grid drawn with empty cells) — the section plans variants and renders
    /// tracks against this count.</summary>
    public LayoutDefinition ToolbarLayout { get; private set; } = new(12);

    public Dictionary<string, PlacementVariants> ToolbarPlacements { get; private set; } =
        new(StringComparer.OrdinalIgnoreCase);
    public string? ActiveSectionId { get; private set; }

    public string ActivePhaseId { get; private set; } = "browse";

    public string? ActivePageId { get; private set; }

    public bool HasCatalog => CatalogEntries.Count > 1;

    /// <summary>How to read date/time labels for the active report (from <c>defaults</c> + display TZ).</summary>
    public ReportFormatReadingGuideModel FormatReadingGuide => ReportFormatReadingGuide.BuildModel(
        _session.Document.ResolvedFormatDefaults,
        _cultureAmbient.DisplayTimeZone);

    public IReadOnlyList<CatalogGroupDefinition> CatalogGroups =>
        _catalogState.Current.Document.Groups?.Value ?? [];

    public IReadOnlyList<SectionDefinition> VisibleSections =>
        _session.Document.Sections.Where(section => !_hiddenSectionIds.Contains(section.Id)).ToArray();

    public bool HasSections => VisibleSections.Count > 1;

    public bool HasPages => DisplayResolution.ShouldShowPagePicker(ActiveSectionPages());

    public IReadOnlyList<CatalogEntryDefinition> CatalogEntries =>
        _catalogState.Current.Document.Entries;

    public string? ActiveCatalogEntryId => _session.ActiveCatalogEntryId;

    public IDashboardSession Session => _session;

    public string ResolvedReportTitle =>
        !Loaded
            ? "DashSpec"
            : DisplayResolutionHost.ResolveReportHeaderTitle(DisplayContext);

    public string ResolveSectionLabel(SectionDefinition section) =>
        DisplayResolutionHost.ResolveSectionLabel(
            DisplayResolutionHost.CreateContext(_session, _catalogState.Current, section.Id));

    public string ResolvePageNavTitle(ReportPageDefinition page) =>
        DisplayResolutionHost.ResolvePageNavTitle(page);

    public string? ResolveDisplayTitle(string? template) =>
        DisplayResolutionHost.ResolveDisplayTitle(
            template,
            BuildFilterDisplayContext(),
            ActivePage()?.DisplayBindings?.Value);

    public FilterDisplayContext BuildFilterDisplayContext() =>
        new(
            _session.FilterIndex,
            DateFrom,
            DateTo,
            SelectedFields,
            TopLimits);

    private ResolutionContext DisplayContext =>
        DisplayResolutionHost.CreateContext(_session, _catalogState.Current, ActiveSectionId);

    public async Task InitializeAsync(
        CancellationToken cancellationToken = default,
        string? requestedCatalogEntryId = null,
        bool recordCatalogUsage = true)
    {
        using var trace = _loadTrace.Begin("ui:initialize");
        var fastLoad = new SpecLoadOptions { LoadFieldOptions = false };

        try
        {
            var entryToLoad = requestedCatalogEntryId;
            if (string.IsNullOrWhiteSpace(entryToLoad))
            {
                var clientId = _catalogUsage.GetOrCreateClientId(_httpContextAccessor.HttpContext);
                entryToLoad = _catalogUsage.ResolvePreferredEntryId(
                    clientId,
                    _catalogState.Current.Document.DefaultEntryId);
            }

            if (!string.IsNullOrWhiteSpace(entryToLoad))
            {
                try
                {
                    await _session.LoadCatalogEntryAsync(entryToLoad, cancellationToken, fastLoad).ConfigureAwait(false);
                }
                catch (Exception invalidEntry) when (invalidEntry is FileNotFoundException or KeyNotFoundException or InvalidOperationException)
                {
                    _logger.LogWarning(invalidEntry, "Requested catalog entry not found — falling back to default.");
                    await _session.LoadAsync(cancellationToken: cancellationToken, options: fastLoad).ConfigureAwait(false);
                }
            }
            else
            {
                await _session.LoadAsync(cancellationToken: cancellationToken, options: fastLoad).ConfigureAwait(false);
            }

            if (recordCatalogUsage)
            {
                RecordCatalogUsage();
            }

            var loadSw = System.Diagnostics.Stopwatch.StartNew();

            trace.Step("load_spec", loadSw.ElapsedMilliseconds, true, _session.LoadedSpecSource);

            LoadedSpecSource = _session.LoadedSpecSource;

            var stateSw = System.Diagnostics.Stopwatch.StartNew();
            await InitializeDashboardStateAsync().ConfigureAwait(false);
            ApplyCatalogInitialSection(_session.ActiveCatalogEntryId);
            stateSw.Stop();
            trace.Step("init_ui_state", stateSw.ElapsedMilliseconds, true);

            Loaded = true;
            Notify();

            _ = RefreshCardsInBackgroundAsync();
            trace.Succeed();
            _ = RefreshFieldOptionsInBackgroundAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Dashboard initialize failed");
            trace.Fail(ex.Message);
            Error = BuildLoadErrorMessage(ex);
            Loaded = false;
            Notify();
        }
    }

    public async Task LoadSpecTextAsync(
        string specText,
        string specFullPath,
        string sourceLabel = "embedded",
        CancellationToken cancellationToken = default)
    {
        using var trace = _loadTrace.Begin($"ui:embedded:{sourceLabel}");
        var fastLoad = new SpecLoadOptions { LoadFieldOptions = false };
        Switching = true;
        Loaded = false;
        Error = null;
        _refresh.CancelPendingApplies();
        Notify();

        try
        {
            await _session.LoadFromTextAsync(specText, specFullPath, sourceLabel, cancellationToken, fastLoad).ConfigureAwait(false);
            LoadedSpecSource = _session.LoadedSpecSource;
            await InitializeDashboardStateAsync().ConfigureAwait(false);
            Loaded = true;
            Notify();

            _ = RefreshCardsInBackgroundAsync();
            trace.Succeed();
            _ = RefreshFieldOptionsInBackgroundAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Embedded dashboard load failed ({SourceLabel})", sourceLabel);
            trace.Fail(ex.Message);
            Error = BuildLoadErrorMessage(ex);
            Loaded = false;
            Notify();
        }
        finally
        {
            Switching = false;
            Notify();
        }
    }

    private async Task RefreshCardsInBackgroundAsync()
    {
        using var trace = _loadTrace.Begin("ui:refresh_cards");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            await _refresh.RefreshAllAsync().ConfigureAwait(false);
            sw.Stop();
            trace.Step("render", sw.ElapsedMilliseconds, true, $"{_session.Document.Cards.Count} cards");
            trace.Succeed();
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogError(ex, "Card refresh failed");
            trace.Step("render", sw.ElapsedMilliseconds, false, error: ex.Message);
            trace.Fail(ex.Message);
        }
    }

    private async Task RefreshFieldOptionsInBackgroundAsync()
    {
        using var trace = _loadTrace.Begin("ui:field_options");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            await _session.RefreshFieldOptionsAsync().ConfigureAwait(false);
            sw.Stop();
            trace.Step("load", sw.ElapsedMilliseconds, true);
            trace.Succeed();
            FieldOptionsRevision++;
            Notify();
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogWarning(ex, "Background field options load failed");
            trace.Step("load", sw.ElapsedMilliseconds, false, error: ex.Message);
            trace.Fail(ex.Message);
        }
    }

    public async Task OnSpecUploadedAsync(InputFileChangeEventArgs e)
    {
        var file = e.File;
        if (file is null)
        {
            return;
        }

        Switching = true;
        Loaded = false;
        Error = null;
        _refresh.CancelPendingApplies();
        Notify();

        try
        {
            const long maxBytes = 2 * 1024 * 1024;
            await using var stream = file.OpenReadStream(maxBytes);
            await _session.LoadFromUploadAsync(stream, file.Name).ConfigureAwait(false);
            LoadedSpecSource = _session.LoadedSpecSource;
            await InitializeDashboardStateAsync().ConfigureAwait(false);
            Loaded = true;
            Notify();
            _ = RefreshCardsInBackgroundAsync();
        }
        catch (Exception ex)
        {
            Error = ex.Message;
            Loaded = false;
            Notify();
        }
        finally
        {
            Switching = false;
            Notify();
        }
    }

    public async Task HideSectionAsync(string? sectionId)
    {
        if (string.IsNullOrWhiteSpace(sectionId)
            || !_session.Document.Sections.Any(section => string.Equals(section.Id, sectionId, StringComparison.OrdinalIgnoreCase))
            || !_hiddenSectionIds.Add(sectionId))
        {
            return;
        }

        if (string.Equals(ActiveSectionId, sectionId, StringComparison.OrdinalIgnoreCase))
        {
            if (VisibleSections.FirstOrDefault() is { } nextSection)
            {
                await SelectSection(nextSection.Id);
                return;
            }

            ActiveSectionId = null;
            ActivePageId = null;
            RecomputeSectionPlacements();
            RecomputeToolbarPlacements();
        }

        Notify();
    }

    public async Task SelectSection(string sectionId)
    {
        if (_hiddenSectionIds.Contains(sectionId)
            || !VisibleSections.Any(section => string.Equals(section.Id, sectionId, StringComparison.OrdinalIgnoreCase))
            || string.Equals(ActiveSectionId, sectionId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        ActiveSectionId = sectionId;
        ResetActivePageForSection();
        RecomputeSectionPlacements();
        RecomputeToolbarPlacements();
        ApplyReportFormatDefaults();
        PushNavigationQueryToUrl(replace: false);
        Notify();
        await Task.CompletedTask;
    }

    public async Task SelectPageAsync(string pageId)
    {
        if (string.Equals(ActivePageId, pageId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        ActivePageId = pageId;
        ActivePhaseId = "browse";
        _refresh.ActivePhaseId = ActivePhaseId;
        SyncUsageDateFromActivePage();
        RecomputeSectionPlacements();
        RecomputeToolbarPlacements();
        PushNavigationQueryToUrl(replace: false);
        Notify();
        await ApplyFiltersAsync().ConfigureAwait(false);
    }

    public bool IsCardBodyFolded(string cardId) => _cardFold.IsCollapsed(cardId);

    public void ToggleCardBodyFold(string cardId)
    {
        var foldable = _session.Document.Cards.Select(c =>
            (c.Id, c.Chrome?.Value.Fold ?? CardFoldMode.None)).ToList();
        var policy = _session.Document.ResolvedCardsChrome.FoldPolicy;

        _cardFold.Toggle(cardId, policy, foldable);
        Notify();
    }

    /// <summary>presentation/card-click: the reaction answering the click — looked up from the clicked slot outward
    /// (CardClickResolution: the slot's own reaction, the card's, then the generic <c>on click</c>). Null when the click
    /// does not say where it came from or nothing answers it.</summary>
    private static IReadOnlyList<CardClickEffect>? ResolveClickEffects(CardRenderResult card, ClickOrigin? origin)
    {
        if (origin is null)
        {
            return null;
        }

        var effects = CardClickResolution.resolve(
            card.ClickHandlers ?? [],
            Microsoft.FSharp.Core.OptionModule.OfObj(card.ClickBehaviour),
            origin);

        return Microsoft.FSharp.Core.OptionModule.ToObj(effects)?.ToList();
    }

    public async Task ApplyCardClickNavigationAsync(
        CardRenderResult card,
        HeatmapCellContext context,
        CancellationToken cancellationToken = default)
    {
        if (card.ClickBehaviour is null && card.ClickHandlers is not { Count: > 0 })
        {
            return;
        }

        // presentation/card-click: the reaction comes from where the click did — the slot's own, then the card's,
        // then the generic `on click`.
        var clickEffects = ResolveClickEffects(card, context.Origin);

        if (clickEffects is null)
        {
            return;
        }

        var effects = _interactions.ExpandClickEffects(clickEffects).ToList();
        var cardDef = FindCardDefinition(card.Id);
        var interactionRefresh = CardClickRefreshPlanner.Plan(effects, cardDef);
        if (interactionRefresh is CardInteractionRefresh.CardInteriorSlots)
        {
            _filters.SyncToSession(_session, PlacedFilterCollector.CollectSessionScoped(_session.Document));
            var queryFilters = cardDef is not null
                ? _cardLocalFilters.ComposeQueryFilters(_session.Filters, cardDef, _session.FilterIndex)
                : _session.Filters;
            var anchorDates = HeatmapCellFilterResolver.ResolveAnchorDateFilterNames(
                cardDef?.LocalFilters,
                cardDef?.BoundFilters,
                _session.FilterIndex);
            var overlay = HeatmapCellFilterResolver.BuildOverlay(
                HeatmapCellFilterResolver.CollectDrillBinds(effects),
                context,
                _session.FilterIndex,
                queryFilters,
                cardDef?.PageId?.Value,
                anchorDates,
                HeatmapCellFilterResolver.ResolveDrillTarget(effects));

            // A drill may name a slot of another card (`drill table card.<card>.<slot>`): the overlay and the
            // refresh go to that card — it is the one whose slot shows the table.
            var drillTarget = HeatmapCellFilterResolver.ResolveDrillTarget(effects);
            var drillCardId = drillTarget is null
                ? card.Id
                : Microsoft.FSharp.Core.OptionModule.ToObj(drillTarget.CardId) ?? card.Id;
            _cellDrill.Set(drillCardId, overlay);
            await _refresh.RefreshCardInteriorSlotsAsync(drillCardId, cancellationToken).ConfigureAwait(false);
            return;
        }

        // Only clear sibling field filters when jumping away to a detail catalog entry
        // (unless <C-LMB> / AccumulateFilters is active). On the same board, sequential
        // clicks across different charts (e.g. Location -> Project -> Program -> User)
        // preserve previously set sibling filters.
        var hasCatalogGoto = effects.Any(effect => effect.TryGetGotoCatalogEntry?.Value is { });
        var fieldFiltersThisClick = effects
            .Where(effect => effect.TryGetFilterBind?.Value is { } bind &&
                             CardClickFilterScopeResolver.Resolve(cardDef, bind.Item1) is CardClickFilterScope.Session)
            .Select(effect => effect.TryGetFilterBind!.Value.Item1)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (hasCatalogGoto && fieldFiltersThisClick.Count > 0 && !context.AccumulateFilters)
        {
            foreach (var name in SelectedFields.Keys.ToList())
            {
                if (!fieldFiltersThisClick.Contains(name))
                {
                    SelectedFields.Remove(name);
                }
            }
        }

        var navigate = false;
        var cardLocalFilterApplied = false;
        GotoCatalogEntryEffect? catalogGoto = null;
        var clickSetFilters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var effect in effects)
        {
            if (effect.TryGetGotoCatalogEntry?.Value is { })
            {
                // When holding Ctrl/Cmd (<C-LMB>), accumulate filters on the current board
                // without jumping away to a detail catalog entry.
                if (!context.AccumulateFilters)
                {
                    catalogGoto = effect;
                }

                continue;
            }

            if (effect.TryGetFilterBind?.Value is { } filterBind)
            {
                var scope = ApplyFilterFromHeatmapCell(effect, context, cardDef);
                if (scope is CardClickFilterScope.Session)
                {
                    clickSetFilters.Add(filterBind.Item1);
                    navigate = true;
                }
                else if (scope is CardClickFilterScope.CardLocal)
                {
                    cardLocalFilterApplied = true;
                }

                continue;
            }

            if (effect.TryGetGotoSectionId?.Value is { } sectionId)
            {
                ActiveSectionId = sectionId;
                RecomputeSectionPlacements();
                RecomputeToolbarPlacements();
                navigate = true;
                continue;
            }

            if (effect.TryGetFocusPhaseId?.Value is { } phaseId)
            {
                ActivePhaseId = phaseId;
                _refresh.ActivePhaseId = ActivePhaseId;
                navigate = true;
                continue;
            }

            if (effect.TryGetGotoPageId?.Value is { } pageId)
            {
                ActivePageId = pageId;
                ActivePhaseId = "browse";
                _refresh.ActivePhaseId = ActivePhaseId;
                RecomputeSectionPlacements();
                navigate = true;
                continue;
            }

            if (effect.TryGetInvokeHandler?.Value is { } invoke)
            {
                await _actions.ExecuteAsync(
                    (string)invoke.Item1,
                    card,
                    (IReadOnlyDictionary<string, string>)invoke.Item2,
                    context,
                    cancellationToken).ConfigureAwait(false);
            }
        }

        if (catalogGoto is not null)
        {
            var carriedFilters = BuildCarriedFiltersForCatalogEntry(catalogGoto, clickSetFilters);
            await SelectCatalogEntryAsync(catalogGoto.EntryId, carriedFilters, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (!navigate)
        {
            if (cardLocalFilterApplied)
            {
                await _refresh.RefreshCardLocalAsync(card.Id, cancellationToken).ConfigureAwait(false);
            }

            return;
        }

        PushNavigationQueryToUrl(replace: false);
        Notify();
        await ApplyFiltersAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task ApplyCardClickNavigationAsync((CardRenderResult Card, HeatmapCellContext Context) args) =>
        ApplyCardClickNavigationAsync(args.Card, args.Context);

    /// <summary>Drill UX (presentation/card-click/sourced-clicks): the ✕ on a loaded drill slot — drop the card's cell
    /// overlay and re-render the interior slots; the drill target returns to its
    /// awaiting-click hint.</summary>
    public Task ClearCardCellDrillAsync(CardRenderResult card) =>
        ClearCardCellDrillAsync(card, CancellationToken.None);

    public async Task ClearCardCellDrillAsync(CardRenderResult card, CancellationToken cancellationToken)
    {
        _cellDrill.Clear(card.Id);
        await _refresh.RefreshCardInteriorSlotsAsync(card.Id, cancellationToken).ConfigureAwait(false);
    }

    public Task ExecuteCardActionAsync(CardActionRequest request) =>
        ExecuteCardActionAsync(request, CancellationToken.None);

    public async Task ExecuteCardActionAsync(
        CardActionRequest request,
        CancellationToken cancellationToken = default)
    {

        var card = _refresh.Cards.FirstOrDefault(c =>
            string.Equals(c.Id, request.CardId, StringComparison.OrdinalIgnoreCase));
        if (card is null)
        {
            return;
        }

        if (CardVizDisplayToggle.TryApply(request, card, _vizDisplayState))
        {
            // Viz-only session overrides: ICardVizDisplayState.Changed → card/viz components; skip full page Notify.
            return;
        }

                var outcome = await _actions.ExecuteAsync(
            request.ActionId,
            card,
            request.Args,
            clickContext: null,
            cancellationToken).ConfigureAwait(false);

        if (outcome.Kind is DashSpecActionOutcomeKind.RefreshCard &&
            !string.IsNullOrWhiteSpace(outcome.RefreshCardId))
        {
            await _refresh.RefreshSingleCardAsync(outcome.RefreshCardId, cancellationToken).ConfigureAwait(false);
        }
    }

    public string? GetCardActiveView(string cardId)
    {
        var stored = _cardViewState.GetActiveView(cardId);
        if (!string.IsNullOrWhiteSpace(stored))
        {
            return stored;
        }

        var card = _session.Document.Cards.FirstOrDefault(c =>
            string.Equals(c.Id, cardId, StringComparison.OrdinalIgnoreCase));
        return card is null ? null : CardViewSwitchApplier.ResolveDefaultViewId(card.ExtensionBlocks);
    }

    private CardClickFilterScope? ApplyFilterFromHeatmapCell(
        SetFilterFromFieldEffect effect,
        HeatmapCellContext context,
        CardDefinition? sourceCard)
    {
        var filters = sourceCard is not null
            ? _cardLocalFilters.ComposeQueryFilters(_session.Filters, sourceCard, _session.FilterIndex)
            : _session.Filters;
        return HeatmapCellFilterResolver.ApplyToUi(
            effect,
            context,
            sourceCard,
            _session.FilterIndex,
            filters,
            (name, from, to) =>
            {
                DateFrom[name] = from;
                DateTo[name] = to;
            },
            (name, value) =>
            {
                if (context.AccumulateFilters &&
                    _session.FilterIndex.TryGetValue(name, out var filterDef) &&
                    !filterDef.IsSingleSelectField &&
                    SelectedFields.TryGetValue(name, out var existing) &&
                    existing.Count > 0)
                {
                    var next = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
                    if (!next.Remove(value))
                    {
                        next.Add(value);
                    }

                    SelectedFields[name] = next;
                    return;
                }

                SelectedFields[name] = new HashSet<string>([value], StringComparer.OrdinalIgnoreCase);
            },
            (name, from, to) =>
            {
                if (sourceCard is not null)
                {
                    _cardLocalFilters.SetDate(sourceCard.Id, name, from, to);
                }
            },
            (name, value) =>
            {
                if (sourceCard is null)
                {
                    return;
                }

                var selectedFields = _cardLocalFilters.SelectedFieldsBinding(sourceCard.Id);
                if (context.AccumulateFilters &&
                    _session.FilterIndex.TryGetValue(name, out var filterDef) &&
                    !filterDef.IsSingleSelectField &&
                    selectedFields.TryGetValue(name, out var existing) &&
                    existing.Count > 0)
                {
                    var next = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
                    if (!next.Remove(value))
                    {
                        next.Add(value);
                    }

                    _cardLocalFilters.SetField(sourceCard.Id, name, next);
                    return;
                }

                _cardLocalFilters.SetField(
                    sourceCard.Id,
                    name,
                    new HashSet<string>([value], StringComparer.OrdinalIgnoreCase));
            });
    }

    private FilterUiSnapshot? BuildCarriedFiltersForCatalogEntry(
        GotoCatalogEntryEffect gotoEntry,
        IReadOnlySet<string> clickSetFilters)
    {
        var snapshot = _filters.Capture();
        var preserveFilterNames = gotoEntry.PreserveFilterNames?.Value;
        if (preserveFilterNames is null)
        {
            return clickSetFilters.Count == 0
                ? null
                : snapshot.NarrowTo(clickSetFilters);
        }

        if (preserveFilterNames.Count == 0)
        {
            return snapshot;
        }

        var names = clickSetFilters
            .Concat(preserveFilterNames)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return snapshot.NarrowTo(names);
    }

    public IReadOnlyList<string> VisibleToolbarFilters()
    {
        var visible = VisibleToolbarFilterNames();
        return visible
            .OrderBy(name => ToolbarPlacements.TryGetValue(name, out var placement) ? placement.Wide.Row : int.MaxValue)
            .ThenBy(name => ToolbarPlacements.TryGetValue(name, out var placement) ? placement.Wide.Col : int.MaxValue)
            .ThenBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Phase P1 (presentation/layout/assembled-slot-plane): the toolbar slice projected through the session-visible
    /// filter set — placements come from the plane (defaults recorded at assembly); the
    /// section places these as given, no planner call on render. The (0,0,1) fallback
    /// mirrors the old per-render planner for a filter absent from the slice.</summary>
    public IReadOnlyList<DashSpec.Modeling.Parse.Layout.Slot> VisibleToolbarSlots =>
        VisibleToolbarFilters()
            .Select(name => new DashSpec.Modeling.Parse.Layout.Slot
            {
                Node = new DashSpec.Modeling.Core.WiringNode(
                    DashSpec.Modeling.Core.WiringNodeIdModule.create(name),
                    DashSpec.Modeling.Core.WiringNodeKind.Filter,
                    Microsoft.FSharp.Core.FSharpOption<string>.Some("report")),
                Placement = ToolbarPlacements.TryGetValue(name, out var placement)
                    ? placement
                    : PlacementVariantsPlanning.For(new PlacementDefinition(0, 0, 1), ToolbarLayout.Columns),
                Scope = DashSpec.Modeling.Parse.Layout.LayoutSlotScope.HostPageToolbar,
                Provenance = DashSpec.Modeling.Parse.Layout.PlacementProvenance.Declared,
            })
            .ToList();

    public async Task SelectCatalogEntryAsync(string entryId)
    {
        await SelectCatalogEntryAsync(entryId, carriedFilters: null, CancellationToken.None).ConfigureAwait(false);
    }

    public async Task SelectCatalogEntryAsync(
        string entryId,
        FilterUiSnapshot? carriedFilters,
        CancellationToken cancellationToken = default)
    {
        if (string.Equals(_session.ActiveCatalogEntryId, entryId, StringComparison.OrdinalIgnoreCase))
        {
            if (carriedFilters is null)
            {
                return;
            }

            _filters.ApplySnapshot(carriedFilters, _session.FilterIndex);
            _filters.SyncToSession(_session, PlacedFilterCollector.CollectSessionScoped(_session.Document));
            Notify();
            await ApplyFiltersAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        Switching = true;
        Error = null;
        _refresh.CancelPendingApplies();
        Notify();

        try
        {
            await _session.LoadCatalogEntryAsync(entryId).ConfigureAwait(false);
            LoadedSpecSource = _session.LoadedSpecSource;
            await InitializeDashboardStateAsync().ConfigureAwait(false);
            ApplyCatalogInitialSection(entryId);
            if (carriedFilters is not null)
            {
                _filters.ApplySnapshot(carriedFilters, _session.FilterIndex);
                _filters.SyncToSession(_session, PlacedFilterCollector.CollectSessionScoped(_session.Document));
            }

            if (!Loaded)
            {
                Loaded = true;
            }

            PushNavigationQueryToUrl(replace: false);
            Notify();
            RecordCatalogUsage();
            _ = RefreshCardsInBackgroundAsync();
            if (carriedFilters is not null)
            {
                await ApplyFiltersAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            Error = ex.Message;
            Loaded = false;
            Notify();
        }
        finally
        {
            Switching = false;
            Notify();
        }
    }

    public CardRenderResult? FindVisibleCard(string cardId) =>
        VisibleCards().FirstOrDefault(card =>
            string.Equals(card.Id, cardId, StringComparison.OrdinalIgnoreCase));

    /// <summary>The assembled interior slice for a card (presentation/layout/assembled-slot-plane, phase P1); render reads it, no planning.</summary>
    public IReadOnlyList<DashSpec.Modeling.Parse.Layout.Slot>? InteriorSlotsFor(string cardId) =>
        _session.SlotPlane?.CardInteriors.TryGetValue(cardId, out var slots) == true ? slots : null;

    /// <summary>The interior with the sides the viewer chose for slot roles; null when none applies to the card.</summary>
    public IReadOnlyList<DashSpec.Modeling.Parse.Layout.Slot>? ViewerInteriorSlotsFor(string cardId) =>
        _session.ViewerInteriorFor(cardId);

    /// <summary>The assembled local filter chrome slice for a card (presentation/layout/assembled-slot-plane, phase P1); render reads it, no planning.</summary>
    public IReadOnlyList<DashSpec.Modeling.Parse.Layout.Slot>? FilterChromeSlotsFor(string cardId) =>
        _session.SlotPlane?.CardFilterChrome.TryGetValue(cardId, out var slots) == true ? slots : null;

    public string ResolveLayoutCardRef(string token)
    {
        if (string.IsNullOrWhiteSpace(ActiveSectionId))
        {
            return token;
        }

        var context = SectionLayoutCompactor.ResolveContext(_session.Document, ActiveSectionId, ActivePageId);
        return SectionLayoutCompactor.ResolveCardRef(context, token);
    }

    /// <summary>The active route's board: the page board overrides the section board (presentation/layout/assembled-slot-plane).</summary>
    LayoutBoardDefinition? ActiveRouteBoard()
    {
        if (string.IsNullOrWhiteSpace(ActiveSectionId))
        {
            return null;
        }

        var section = _session.Document.Sections.FirstOrDefault(t =>
            string.Equals(t.Id, ActiveSectionId, StringComparison.OrdinalIgnoreCase));
        if (section is null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(ActivePageId))
        {
            var page = PageSectionScope
                .FilterForSection(_session.Document.Pages?.Value, section.Id)
                .FirstOrDefault(p => string.Equals(p.Id, ActivePageId, StringComparison.OrdinalIgnoreCase));
            if (page?.LayoutBoard?.Value is { } pageBoard)
            {
                return pageBoard;
            }
        }

        return section.LayoutBoard?.Value;
    }

    public IReadOnlyList<DashSpec.Modeling.Parse.Layout.Slot> HostSectionBoardSlots()
    {
        // Phase P1 (presentation/layout/assembled-slot-plane): the render reads the assembled plane — no per-render planning.
        // The board slice for the active route is precomputed at the bootstrap;
        // the visibility overlay (FindVisibleCard) stays session-side.
        var plane = _session.SlotPlane;
        if (plane is null)
        {
            return [];
        }

        return plane.Boards.TryGetValue(PlaneRoute(ActiveSectionId, ActivePageId), out var slots) ? slots : [];
    }

    /// <summary>Route of the active board slice (presentation/layout/assembled-slot-plane): pages own boards and filter cards.</summary>
    static DashSpec.Modeling.Parse.Layout.BoardRoute PlaneRoute(string? sectionId, string? pageId = null) =>
        new()
        {
            SectionId = ToOption(sectionId),
            PageId = ToOption(pageId),
        };

    [return: NotNullIfNotNull(nameof(value))]
    static Microsoft.FSharp.Core.FSharpOption<string>? ToOption(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : Microsoft.FSharp.Core.FSharpOption<string>.Some(value);

    public IEnumerable<CardRenderResult> VisibleCards()
    {
        IEnumerable<CardRenderResult> cards;
        if (_session.Document.Sections.Count == 0 || string.IsNullOrWhiteSpace(ActiveSectionId))
        {
            cards = _refresh.Cards;
        }
        else
        {
            var section = _session.Document.Sections.Single(t =>
                string.Equals(t.Id, ActiveSectionId, StringComparison.OrdinalIgnoreCase));

            cards = _refresh.Cards.Where(card =>
                section.CardIds.Contains(card.Id, StringComparer.OrdinalIgnoreCase));
        }

        return cards.Where(card =>
        {
            var definition = _session.Document.Cards.FirstOrDefault(c =>
                string.Equals(c.Id, card.Id, StringComparison.OrdinalIgnoreCase));
            if (definition is null)
            {
                return true;
            }

            return CardVisibilityEvaluator.Evaluate(definition, SelectedFields, ActivePhaseId)
                is CardVisibilityOutcome.Visible or CardVisibilityOutcome.Placeholder;
        })
        .Where(card =>
        {
            if (string.IsNullOrWhiteSpace(ActivePageId))
            {
                return true;
            }

            var definition = FindCardDefinition(card.Id);
            return definition is null ||
                   string.Equals(definition.PageId?.Value, ActivePageId, StringComparison.OrdinalIgnoreCase);
        });
    }

    public IReadOnlyList<ReportPageDefinition> ActiveSectionPages() => ResolveActiveSectionPages();

    public CardDefinition? FindCardDefinition(string cardId) =>
        _session.Document.Cards.FirstOrDefault(c =>
            string.Equals(c.Id, cardId, StringComparison.OrdinalIgnoreCase));

    public void OnDashboardFieldChanged((string Name, HashSet<string> Values) args)
    {
        SelectedFields[args.Name] = args.Values;
        if (string.Equals(args.Name, "user_name", StringComparison.OrdinalIgnoreCase))
        {
            ActivePhaseId = CardVisibilityEvaluator.FilterHasSelection(args.Name, SelectedFields)
                ? "detail"
                : "browse";
            _refresh.ActivePhaseId = ActivePhaseId;
        }

        NormalizeGrainDates(args.Name);
        _refresh.ScheduleDashboardApply();
    }

    public void OnDashboardDayChanged(string name)
    {
        if (!DateFrom.TryGetValue(name, out var day) || !SqlDateTimeRange.IsQueryable(day))
        {
            return;
        }

        DateTo[name] = day;
        _refresh.ScheduleDashboardApply();
    }

    public void OnCardDayChanged((string CardId, string FilterName) args)
    {
        if (_cardLocalFilters.DateFromBinding(args.CardId).TryGetValue(args.FilterName, out var day))
        {
            if (!SqlDateTimeRange.IsQueryable(day))
            {
                return;
            }

            _cardLocalFilters.SetDate(args.CardId, args.FilterName, day, day);
        }

        if (!IsCardLocalManualApply(args.CardId))
        {
            _refresh.ScheduleCardApply(args.CardId);
        }
    }

    public void OnCardFieldChanged((string CardId, string FilterName, HashSet<string> Values) args)
    {
        _cardLocalFilters.SetField(args.CardId, args.FilterName, args.Values);
        NormalizeGrainDates(args.FilterName);
        if (!IsCardLocalManualApply(args.CardId))
        {
            _refresh.ScheduleCardApply(args.CardId);
        }
    }

    public void OnDashboardRangeChanged()
    {
        SnapAllGrainAnchoredDates();
        _refresh.ScheduleDashboardApply();
    }

    public void OnDashboardTopChanged((string Name, int Value) args)
    {
        TopLimits[args.Name] = args.Value;
        _refresh.ScheduleDashboardApply();
    }

    public void ScheduleDashboardApplyAsync() => _refresh.ScheduleDashboardApply();

    public void ScheduleCardApplyAsync(string cardId) => _refresh.ScheduleCardApply(cardId);

    public IReadOnlyList<string> VisibleToolbarFilterNamesForCommands() => VisibleToolbarFilterNames();

    public IReadOnlyList<ReportPageDefinition> ActiveSectionPagesForCommands() => ActiveSectionPages();

    public System.Globalization.CultureInfo ResolveCommandCulture() =>
        FormatCulturePresets.ResolveCulture(
            _session.Document.ResolvedFormatDefaults,
            _cultureAmbient.Culture);

    public IReadOnlyList<DashboardCardCommandTarget> BuildSwitchableCards() =>
        DashboardCardCommandTargetsBuilder.Build(
            VisibleCards()
                .Select(card => FindCardDefinition(card.Id))
                .Where(definition => definition is not null)
                .Cast<CardDefinition>());

    public IReadOnlyList<DashboardCardCommandTarget> BuildVizToolbarCards() =>
        VisibleCards()
            .Where(CardVizDisplayToggle.CanToggle)
            .Select(card => new DashboardCardCommandTarget(card.Id, card.Title, []))
            .ToList();

    public async Task ApplyCommandDirectivesAsync(
        string? pendingCatalogEntryId,
        string? pendingPageId,
        string? pendingCardId,
        string? pendingViewId,
        string? pendingCardActionId,
        string? pendingHostRoute,
        string? error = null)
    {
        if (!string.IsNullOrEmpty(error))
        {
            _logger.LogWarning("Filter command failed: {Error}", error);
            CommandError = error;
            Notify();
            return;
        }

        CommandError = null;

        if (pendingCatalogEntryId is not null)
        {
            await SelectCatalogEntryAsync(pendingCatalogEntryId).ConfigureAwait(false);
            return;
        }

        if (pendingPageId is not null)
        {
            await SelectPageAsync(pendingPageId).ConfigureAwait(false);
            return;
        }

        if (pendingHostRoute is not null)
        {
            _navigation.NavigateTo(pendingHostRoute);
            return;
        }

        if (pendingCardId is not null && pendingViewId is not null)
        {
            _cardViewState.SetActiveView(pendingCardId, pendingViewId);
            CommandError = null;
            Notify();
            await _refresh.RefreshSingleCardAsync(pendingCardId, CancellationToken.None).ConfigureAwait(false);
            return;
        }

        if (pendingCardId is not null && pendingCardActionId is not null)
        {
            var card = _refresh.Cards.FirstOrDefault(c =>
                string.Equals(c.Id, pendingCardId, StringComparison.OrdinalIgnoreCase));
            if (card is not null &&
                CardVizDisplayToggle.TryApply(
                    new CardActionRequest(pendingCardId, pendingCardActionId, new Dictionary<string, string>()),
                    card,
                    _vizDisplayState))
            {
                CommandError = null;
                Notify();
                return;
            }
        }

        _filters.SyncToSession(_session, PlacedFilterCollector.CollectSessionScoped(_session.Document));
        SyncUsageDateFromActivePage();
        CommandError = null;
        Notify();
        await ApplyFiltersAsync().ConfigureAwait(false);
    }

    public Task ApplyFiltersAsync() => ApplyFiltersAsync(CancellationToken.None);

    public Task ApplyFiltersAsync(CancellationToken cancellationToken)
    {
        _refresh.ActivePhaseId = ActivePhaseId;
        return _refresh.RefreshDashboardAsync(cancellationToken);
    }

    public Task ApplyCardFiltersAsync(string cardId) =>
        _refresh.RefreshCardLocalAsync(cardId);

    public IReadOnlyList<string> DashboardBoundForCard(CardRenderResult card)
    {
        var definition = FindCardDefinition(card.Id);
        if (definition?.Chrome?.Value.BoundFilters is CardBoundFilterChrome.Hidden or CardBoundFilterChrome.ToolbarOnly)
        {
            return [];
        }

        var visibleToolbar = VisibleToolbarFilterNames().ToHashSet(StringComparer.OrdinalIgnoreCase);
        return (card.BoundFilters ?? [])
            .Where(name => _session.Document.DashboardFilters.Contains(name, StringComparer.OrdinalIgnoreCase))
            .Where(name => !visibleToolbar.Contains(name))
            .ToList();
    }

    public string FiltersSectionClass()
    {
        var chrome = _session.Document.FiltersChrome;
        var filtersClass = chrome.IsBarLayout ? "filters filters-bar" : "filters filters-card";
        if (chrome.IsStickyCard)
        {
            filtersClass += " filters-sticky-card";
        }

        return filtersClass;
    }

    public string FiltersGridClass()
    {
        var chrome = _session.Document.FiltersChrome;
        if (chrome.IsBarLayout)
        {
            var row = chrome.IsStickyLine
                ? "filters-toolbar-row filters-toolbar-sticky filters-grid-layout"
                : "filters-toolbar-row filters-grid-layout";
            return row;
        }

        return chrome.IsStickyLine
            ? "filters-grid filters-grid-sticky filters-grid-layout"
            : "filters-grid filters-grid-layout";
    }

    public string FiltersGridStyle() =>
        DashboardLayoutHelper.CardsGridStyle(_session.Document.Layout);

    private void RecordCatalogUsage()
    {
        var entryId = _session.ActiveCatalogEntryId;
        if (string.IsNullOrWhiteSpace(entryId))
        {
            return;
        }

        try
        {
            var clientId = _catalogUsage.GetOrCreateClientId(_httpContextAccessor.HttpContext);
            _catalogUsage.RecordSelection(clientId, entryId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Catalog usage ledger write failed (remark 31, non-fatal).");
        }
    }

    public void Dispose()
    {
        _reportFormatDefaults.Clear();
        _refresh.StateChanged -= OnRefreshStateChanged;
        if (_reloadNotifier is not null)
        {
            _reloadNotifier.Changed -= OnDevSpecFileChanged;
        }

        _refresh.Dispose();
    }

    private void OnRefreshStateChanged() => Notify();

    private void OnDevSpecFileChanged() => _ = ReloadFromDiskAsync();

    private string? ResolveReloadCatalogEntryId()
    {
        var entryId = _session.ActiveCatalogEntryId;
        if (string.IsNullOrWhiteSpace(entryId))
        {
            return null;
        }

        if (CatalogEntries.Any(entry => string.Equals(entry.Id, entryId, StringComparison.OrdinalIgnoreCase)))
        {
            return entryId;
        }

        return _catalogState.Current.Document.DefaultEntryId;
    }

    private void TryReloadCatalogFromDisk()
    {
        var path = _catalogState.Current.FullPath;
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            var document = CatalogReader.ParseFile(path);
            _catalogState.Replace(new CatalogBootstrap(document, path));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to reload catalog from {Path}", path);
        }
    }

    private async Task ReloadFromDiskAsync()
    {
        if (UiDispatcher is null)
        {
            return;
        }

        await UiDispatcher(async () =>
        {
            Switching = true;
            Notify();
            try
            {
                TryReloadCatalogFromDisk();
                var entryId = ResolveReloadCatalogEntryId();
                if (!string.IsNullOrWhiteSpace(entryId))
                {
                    await _session.LoadCatalogEntryAsync(entryId).ConfigureAwait(false);
                }
                else
                {
                    await _session.LoadAsync(_session.CurrentSpecReference).ConfigureAwait(false);
                }
                LoadedSpecSource = _session.LoadedSpecSource;
                await InitializeDashboardStateAsync().ConfigureAwait(false);
                ApplyCatalogInitialSection(_session.ActiveCatalogEntryId);
                Error = null;
                Loaded = true;
                Notify();
                _ = RefreshCardsInBackgroundAsync();
            }
            catch (Exception ex)
            {
                Error = ex.Message;
                Loaded = false;
            }
            finally
            {
                Switching = false;
                Notify();
            }
        }).ConfigureAwait(false);
    }

    private async Task InitializeDashboardStateAsync()
    {
        _hiddenSectionIds.Clear();
        // Phase P1 (presentation/layout/assembled-slot-plane): the initial route is the recorded default from the plane.
        ActiveSectionId = _session.SlotPlane?.InitialRoute.SectionId
            ?? _session.Document.Sections.FirstOrDefault()?.Id;
        ActivePhaseId = "browse";
        _refresh.ActivePhaseId = ActivePhaseId;
        ResetActivePageForSection();
        RecomputeSectionPlacements();
        RecomputeToolbarPlacements();
        ApplyReportFormatDefaults();
        FiltersToCards = FilterBinding.MapFiltersToCards(_session.Document, _session.SpecLibrary);
        _refresh.FiltersToCards = FiltersToCards;

        _cardViewState.ClearAll();
        _vizDisplayState.ClearAll();
        _cardFold.Clear();
        _filters.LoadFromSession(_session, PlacedFilterCollector.CollectSessionScoped(_session.Document), ActivePageId);
        _cardLocalFilters.SeedFromDocument(_session);
        SnapAllGrainAnchoredDates();
        _refresh.SeedAllCardSkeletons();

        await Task.CompletedTask;
    }

    private void ApplyCatalogInitialSection(string? entryId)
    {
        if (string.IsNullOrWhiteSpace(entryId))
        {
            return;
        }

        var entry = _catalogState.Current.Document.Entries.FirstOrDefault(e =>
            string.Equals(e.Id, entryId, StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrWhiteSpace(entry?.InitialSectionId?.Value))
        {
            return;
        }

        var section = _session.Document.Sections.FirstOrDefault(t =>
            string.Equals(t.Id, entry.InitialSectionId.Value, StringComparison.OrdinalIgnoreCase));
        if (section is null)
        {
            return;
        }

        ActiveSectionId = section.Id;
        ResetActivePageForSection();
        RecomputeSectionPlacements();
    }

    private void ApplyReportFormatDefaults() =>
        _reportFormatDefaults.Apply(_session.Document.ResolvedFormatDefaults);

    private bool IsCardLocalManualApply(string cardId) =>
        _session.Document.Cards.Any(card =>
            string.Equals(card.Id, cardId, StringComparison.OrdinalIgnoreCase) &&
            card.LocalFiltersManualApply);

    private void NormalizeGrainDates(string filterName)
    {
        if (GrainFilterPresentation.IsGrainHostFilter(filterName, _session.FilterIndex))
        {
            GrainFilterPresentation.SnapAnchoredDates(
                filterName,
                _session.FilterIndex,
                SelectedFields,
                DateFrom,
                DateTo,
                ResolvePeriodReferenceDate());
        }
        else
        {
            GrainFilterPresentation.NormalizeAnchoredDates(
                filterName,
                _session.FilterIndex,
                SelectedFields,
                DateFrom,
                DateTo);
        }
    }

    private void SnapAllGrainAnchoredDates()
    {
        var reference = ResolvePeriodReferenceDate();
        foreach (var grainHost in _session.FilterIndex.Values
                     .Select(filter => filter.GrainFilterName?.Value)
                     .Where(name => !string.IsNullOrWhiteSpace(name))
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            GrainFilterPresentation.SnapAnchoredDates(
                grainHost!,
                _session.FilterIndex,
                SelectedFields,
                DateFrom,
                DateTo,
                reference);
        }
    }

    private DateOnly ResolvePeriodReferenceDate()
    {
        foreach (var filterName in _session.Document.DashboardFilters)
        {
            if (!_session.FilterIndex.TryGetValue(filterName, out var filter) ||
                filter.Kind is not FilterKind.Date ||
                filter.IsDayWidget)
            {
                continue;
            }

            if (DateTo.TryGetValue(filterName, out var to))
            {
                return to;
            }
        }

        return DateOnly.FromDateTime(DateTime.UtcNow);
    }

    private void RecomputeToolbarPlacements()
    {
        // Phase P1 (presentation/layout/assembled-slot-plane): the toolbar slice is precomputed — the fallback row was recorded
        // at assembly (RecordedDefault), not recomputed here. The visibility overlay
        // (which filters are rendered) stays session-side until the Bound flag (P2).
        ToolbarPlacements = new Dictionary<string, PlacementVariants>(StringComparer.OrdinalIgnoreCase);
        ToolbarLayout = ResolveToolbarLayout();
        if (_session.SlotPlane is not { } plane)
        {
            return;
        }

        if (plane.Toolbars.TryGetValue(PlaneRoute(ActiveSectionId, ActivePageId), out var slots))
        {
            foreach (var slot in slots)
            {
                ToolbarPlacements[DashSpec.Modeling.Core.WiringNodeIdModule.value(slot.Node.Id)] = slot.Placement;
            }
        }
    }

    private LayoutDefinition ResolveToolbarLayout()
    {
        var document = _session.Document;
        var board = PageToolbarResolver.ResolveActiveToolbarBoard(document, ActiveSectionId, ActivePageId)
                    ?? document.ToolbarBoard?.Value;
        var columns = board is { GridColumns: > 0 } ? board.GridColumns : document.Layout.Columns;
        return new LayoutDefinition(columns);
    }

    private IReadOnlyList<string> VisibleToolbarFilterNames()
    {
        var pageToolbar = PageToolbarResolver.ResolveActiveToolbarBoard(
            _session.Document,
            ActiveSectionId,
            ActivePageId);

        var visible = ToolbarFilterVisibility.ResolveVisibleFilters(
            _session.Document,
            ActiveSectionId,
            ActivePageId,
            FiltersToCards);

        if (pageToolbar is not null)
        {
            var allowed = pageToolbar.Rows
                .SelectMany(row => row)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            visible = visible
                .Where(name => allowed.Contains(name))
                .OrderBy(name =>
                {
                    var index = 0;
                    foreach (var row in pageToolbar.Rows)
                    {
                        foreach (var token in row)
                        {
                            if (string.Equals(token, name, StringComparison.OrdinalIgnoreCase))
                            {
                                return index;
                            }

                            index++;
                        }
                    }

                    return int.MaxValue;
                })
                .ToList();
        }

        var derive = PageToolbarResolver.ResolveUsageDateDerive(
            _session.Document,
            ActiveSectionId,
            ActivePageId);
        return DeriveToolbarExpander.Expand(visible, derive, _session.FilterIndex);
    }

    private void SyncDisplayContext()
    {
        try
        {
            _refresh.DisplayContext = DisplayResolutionHost.CreateContext(
                _session,
                _catalogState.Current,
                ActiveSectionId);
        }
        catch (InvalidOperationException)
        {
            _refresh.DisplayContext = null;
        }

        _refresh.PageDisplayBindings = ActivePage()?.DisplayBindings?.Value;
        _refresh.FilterDisplayFactory = BuildFilterDisplayContext;
    }

    private ReportPageDefinition? ActivePage() =>
        ResolveActiveSectionPages()
            .FirstOrDefault(page =>
                string.Equals(page.Id, ActivePageId, StringComparison.OrdinalIgnoreCase));

    private void RecomputeSectionPlacements()
    {
        SyncDisplayContext();
        // Phase P1 (presentation/layout/assembled-slot-plane): the plane carries the board slice — no per-render planning.
        SectionPlacements = new Dictionary<string, PlacementDefinition>(StringComparer.OrdinalIgnoreCase);
        if (_session.SlotPlane is not { } plane)
        {
            return;
        }

        if (plane.Boards.TryGetValue(PlaneRoute(ActiveSectionId, ActivePageId), out var slots))
        {
            foreach (var slot in slots)
            {
                SectionPlacements[DashSpec.Modeling.Core.WiringNodeIdModule.value(slot.Node.Id)] = slot.Placement.Wide;
            }
        }
    }

    private void ResetActivePageForSection()
    {
        // Phase P1 (presentation/layout/assembled-slot-plane): the recorded initial page for the initial section; other sections keep
        // the first-page default until the nav bands carry per-section routes (P2).
        var recorded = _session.SlotPlane?.InitialRoute;
        ActivePageId = recorded is not null
            && string.Equals(recorded.SectionId, ActiveSectionId, StringComparison.OrdinalIgnoreCase)
            && recorded.PageId is { Length: > 0 }
            ? recorded.PageId
            : ResolveActiveSectionPages().FirstOrDefault()?.Id;
        SyncUsageDateFromActivePage();
    }

    private void SyncUsageDateFromActivePage()
    {
        var derive = PageToolbarResolver.ResolveUsageDateDerive(
            _session.Document,
            ActiveSectionId,
            ActivePageId);
        if (derive is null)
        {
            return;
        }

        if (!DateFrom.TryGetValue(derive.SourceFilter, out var anchor))
        {
            return;
        }

        var grain = PeriodAnchorResolver.TryReadGrain(_session.Filters, derive.GrainFilterName?.Value);
        var from = PeriodAnchorResolver.ResolveAnchor(anchor, grain);
        var to = PeriodAnchorResolver.ResolvePeriodEnd(from, grain);
        DateFrom[derive.TargetFilter] = from;
        DateTo[derive.TargetFilter] = to;
        // presentation/filter/derive-from-source-grain: display-only. The derived bounds land in the UI
        // mirror above, never in the session filter state — the stored value belongs to the page that
        // holds it, and a page without its own derive rule reads that stored value (scope page).
    }

    private IReadOnlyList<ReportPageDefinition> ResolveActiveSectionPages()
    {
        if ((_session.Document.Pages?.Value ?? []).Count == 0)
        {
            return [];
        }

        var sectionCardIds = ResolveActiveSectionCardIds();
        if (sectionCardIds.Count == 0)
        {
            return _session.Document.Pages?.Value ?? [];
        }

        var pageIds = _session.Document.Cards
            .Where(card => sectionCardIds.Contains(card.Id) && !string.IsNullOrWhiteSpace(card.PageId?.Value))
            .Select(card => card.PageId?.Value!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return (_session.Document.Pages?.Value ?? [])
            .Where(page =>
                (string.IsNullOrWhiteSpace(ActiveSectionId) ||
                 PageSectionScope.PageBelongsToSection(page, ActiveSectionId)) &&
                pageIds.Contains(page.Id))
            .ToList();
    }

    private HashSet<string> ResolveActiveSectionCardIds()
    {
        if (_session.Document.Sections.Count == 0 || string.IsNullOrWhiteSpace(ActiveSectionId))
        {
            return _session.Document.Cards
                .Select(card => card.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        var section = _session.Document.Sections.FirstOrDefault(t =>
            string.Equals(t.Id, ActiveSectionId, StringComparison.OrdinalIgnoreCase));
        return section is null
            ? []
            : section.CardIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private IEnumerable<string> PlacedFilterNames() =>
        PlacedFilterCollector.Collect(_session.Document);

    private string BuildLoadErrorMessage(Exception ex)
    {
        if (ex.Message.Contains('\n', StringComparison.Ordinal))
        {
            return ex.Message;
        }

        try
        {
            var collected = DashboardValidationCollector.Collect(_session.Document);
            if (collected.Count > 0)
            {
                return string.Join('\n', collected);
            }
        }
        catch (InvalidOperationException)
        {
            // session not loaded
        }

        return ex.Message;
    }

    public async Task ApplyLocationQueryAsync(string? requestedEntry, string? requestedSection, string? requestedPage)
    {
        if (!Loaded || _suppressUrlSync)
        {
            return;
        }

        _suppressUrlSync = true;
        try
        {
            if (!string.IsNullOrWhiteSpace(requestedEntry) &&
                !string.Equals(requestedEntry, ActiveCatalogEntryId, StringComparison.OrdinalIgnoreCase) &&
                CatalogEntries.Any(e => string.Equals(e.Id, requestedEntry, StringComparison.OrdinalIgnoreCase)))
            {
                await SelectCatalogEntryAsync(requestedEntry).ConfigureAwait(false);
            }

            else if (string.IsNullOrWhiteSpace(requestedEntry) &&
                     !string.IsNullOrWhiteSpace( _catalogState.Current.Document.DefaultEntryId) &&
                     !string.Equals(ActiveCatalogEntryId, _catalogState.Current.Document.DefaultEntryId, StringComparison.OrdinalIgnoreCase))
            {
                await SelectCatalogEntryAsync(_catalogState.Current.Document.DefaultEntryId).ConfigureAwait(false);
            }

            if (!string.IsNullOrWhiteSpace(requestedSection) &&
                !string.Equals(requestedSection, ActiveSectionId, StringComparison.OrdinalIgnoreCase) &&
                _session.Document.Sections.Any(t => string.Equals(t.Id, requestedSection, StringComparison.OrdinalIgnoreCase)))
            {
                await SelectSection(requestedSection).ConfigureAwait(false);
            }
            else if (string.IsNullOrWhiteSpace(requestedSection))
            {
                var defaultSectionId = _session.SlotPlane?.InitialRoute.SectionId ?? _session.Document.Sections.FirstOrDefault()?.Id;
                var entry = _catalogState.Current.Document.Entries.FirstOrDefault(e =>
                    string.Equals(e.Id, ActiveCatalogEntryId, StringComparison.OrdinalIgnoreCase));
                if (!string.IsNullOrWhiteSpace(entry?.InitialSectionId?.Value))
                {
                    defaultSectionId = entry.InitialSectionId.Value;
                }

                if (!string.IsNullOrWhiteSpace(defaultSectionId) &&
                    !string.Equals(defaultSectionId, ActiveSectionId, StringComparison.OrdinalIgnoreCase) &&
                    _session.Document.Sections.Any(t => string.Equals(t.Id, defaultSectionId, StringComparison.OrdinalIgnoreCase)))
                {
                    await SelectSection(defaultSectionId).ConfigureAwait(false);
                }
            }

            if (!string.IsNullOrWhiteSpace(requestedPage) &&
                !string.Equals(requestedPage, ActivePageId, StringComparison.OrdinalIgnoreCase) &&
                ActiveSectionPages().Any(p => string.Equals(p.Id, requestedPage, StringComparison.OrdinalIgnoreCase)))
            {
                await SelectPageAsync(requestedPage).ConfigureAwait(false);
            }
            else if (string.IsNullOrWhiteSpace(requestedPage))
            {
                var defaultPageId = ActiveSectionPages().FirstOrDefault()?.Id;
                if (!string.IsNullOrWhiteSpace(defaultPageId) &&
                    !string.Equals(defaultPageId, ActivePageId, StringComparison.OrdinalIgnoreCase))
                {
                    await SelectPageAsync(defaultPageId).ConfigureAwait(false);
                }
            }
        }
        finally
        {
            _suppressUrlSync = false;
        }
    }

    public void PushNavigationQueryToUrl(bool replace)
    {
        if (!SyncBrowserUrl || _suppressUrlSync)
        {
            return;
        }

        if (!Uri.TryCreate(_navigation.Uri, UriKind.Absolute, out var navUri))
        {
            return;
        }

        var path = navUri.GetComponents(UriComponents.Path, UriFormat.Unescaped).TrimEnd('/');
        if (path.Length > 0)
        {
            return;
        }

        var pairs = new List<KeyValuePair<string, string?>>();
        var qs = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(navUri.Query);
        foreach (var kv in qs)
        {
            if (!string.Equals(kv.Key, "report", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(kv.Key, "section", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(kv.Key, "page", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var v in kv.Value)
                {
                    pairs.Add(new(kv.Key, v));
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(ActiveCatalogEntryId))
        {
            pairs.Add(new("report", ActiveCatalogEntryId));
        }

        if (!string.IsNullOrWhiteSpace(ActiveSectionId))
        {
            pairs.Add(new("section", ActiveSectionId));
        }

        if (!string.IsNullOrWhiteSpace(ActivePageId) && HasPages)
        {
            pairs.Add(new("page", ActivePageId));
        }

        var targetPath = navUri.GetComponents(UriComponents.Path, UriFormat.Unescaped);
        if (string.IsNullOrEmpty(targetPath))
        {
            targetPath = "/";
        }

        var rebuilt = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(targetPath, pairs);
        var currentRelative = navUri.PathAndQuery;
        if (string.Equals(currentRelative, rebuilt, StringComparison.Ordinal))
        {
            return;
        }

        _suppressUrlSync = true;
        try
        {
            _navigation.NavigateTo(rebuilt, replace);
        }
        finally
        {
            _suppressUrlSync = false;
        }
    }

    private void Notify() => Changed?.Invoke();
}

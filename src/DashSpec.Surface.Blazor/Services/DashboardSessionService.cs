using DashSpec.Abstractions.Connectors;
using DashSpec.Abstractions.Hosting;
using DashSpec.Abstractions.Plugins;
using DashSpec.Execution.Parsing;
using DashSpec.Execution.Runtime;
using DashSpec.Execution.Runtime.Platform;
using DashSpec.Modeling.Parse.Layout;
using DashSpec.Modeling.Parse.Presentation;
using DashSpec.Surface.Blazor.Services.Loading;
using Microsoft.FSharp.Core;
using IDashboardSpecLoader = DashSpec.Surface.Blazor.Services.Loading.IDashboardSpecLoader;
using DashSpec.Surface.Blazor.Services.Presentation;
using DashSpec.Viz;
using DashSpec.Viz.Platform;

namespace DashSpec.Surface.Blazor.Services;

public sealed class DashboardSessionService(
    IDashboardSpecLoader specLoader,
    IReportConnectorResolver runtimeConnectorResolver,
    ICardRenderer cardRenderService,
    ICardViewState cardViewState,
    CatalogSourceState catalogState,
    IWebHostEnvironment environment,
    IHostPathResolver pathResolver,
    CardLocalFilterUiStore cardLocalFilters,
    ViewerPreferences viewerPreferences,
    CardPreviewMode previewMode) : IDashboardSession
{
    private DashboardDocument? _document;
    private IDataSourceConnector? _connector;
    private IReadOnlyDictionary<string, FilterDefinition>? _filterIndex;
    private FilterState? _filters;
    private SpecLibrary? _specLibrary;
    private string? _specDirectory;
    private string? _runtimeConfigPath;
    private string? _activeCatalogEntryId;
    private string? _currentSpecReference;
    private FieldOptionsCatalog _fieldOptions = FieldOptionsCatalog.Empty;

    /// <summary>Assembled slot plane (presentation/layout/assembled-slot-plane): the render reads it and places.</summary>
    public SlotPlane? SlotPlane { get; private set; }

    public SpecLibrary? SpecLibrary => _specLibrary;

    public DashboardDocument Document => _document ?? throw new InvalidOperationException("Dashboard not loaded.");
    public FilterState Filters => _filters ?? throw new InvalidOperationException("Dashboard not loaded.");
    public string ActiveConnectorId => _connector?.Id ?? throw new InvalidOperationException("Dashboard not loaded.");
    public string? LoadedSpecSource { get; private set; }
    public string? ActiveCatalogEntryId => _activeCatalogEntryId;
    public string? CurrentSpecReference => _currentSpecReference;

    public IReadOnlyDictionary<string, FilterDefinition> FilterIndex =>
        _filterIndex ?? throw new InvalidOperationException("Dashboard not loaded.");

    public async Task LoadAsync(
        string? specRelativePath = null,
        CancellationToken cancellationToken = default,
        ReportLoadOptions? options = null)
    {
        if (string.IsNullOrWhiteSpace(specRelativePath) &&
            string.IsNullOrWhiteSpace(_activeCatalogEntryId))
        {
            await LoadCatalogEntryAsync(catalogState.Current.Document.DefaultEntryId, cancellationToken, options)
                .ConfigureAwait(false);
            return;
        }

        var relative = specRelativePath ?? _currentSpecReference;
        if (string.IsNullOrWhiteSpace(relative))
        {
            throw new InvalidOperationException("Dashboard spec reference is not configured.");
        }

        relative = relative.Replace('\\', '/');
        var path = pathResolver.ResolveSpecPath(environment.ContentRootPath, relative);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("DashSpec file not found.", path);
        }

        _currentSpecReference = relative;
        var text = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
        await LoadFromTextAsync(text, path, Path.GetFileName(path), cancellationToken, options).ConfigureAwait(false);
    }

    public async Task LoadCatalogEntryAsync(
        string entryId,
        CancellationToken cancellationToken = default,
        ReportLoadOptions? options = null)
    {
        var specFullPath = catalogState.Current.ResolveEntrySpecFullPath(entryId);
        _activeCatalogEntryId = entryId;
        _currentSpecReference = pathResolver.ToHostSpecReference(environment.ContentRootPath, specFullPath);
        var text = await File.ReadAllTextAsync(specFullPath, cancellationToken).ConfigureAwait(false);
        await LoadFromTextAsync(text, specFullPath, Path.GetFileName(specFullPath), cancellationToken, options)
            .ConfigureAwait(false);
    }

    public async Task LoadFromUploadAsync(
        Stream stream,
        string fileName,
        CancellationToken cancellationToken = default,
        ReportLoadOptions? options = null)
    {
        using var reader = new StreamReader(stream);
        var text = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);

        var uploadsDir = Path.Combine(environment.ContentRootPath, "uploads");
        Directory.CreateDirectory(uploadsDir);

        var safeName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(safeName))
        {
            safeName = "upload.ds";
        }

        if (!safeName.EndsWith(".ds", StringComparison.OrdinalIgnoreCase))
        {
            safeName += ".ds";
        }

        var savedPath = Path.Combine(uploadsDir, safeName);
        await File.WriteAllTextAsync(savedPath, text, cancellationToken).ConfigureAwait(false);
        await LoadFromTextAsync(text, savedPath, safeName, cancellationToken, options).ConfigureAwait(false);
    }


    Task IReportSession.LoadCatalogEntryAsync(string entryId, CancellationToken cancellationToken, DashSpec.Execution.Runtime.ReportLoadOptions? options) =>
        LoadCatalogEntryAsync(entryId, cancellationToken, options as SpecLoadOptions);

    Task IReportSession.LoadFromUploadAsync(Stream stream, string fileName, CancellationToken cancellationToken, DashSpec.Execution.Runtime.ReportLoadOptions? options) =>
        LoadFromUploadAsync(stream, fileName, cancellationToken, options as SpecLoadOptions);
    public async Task RefreshFieldOptionsAsync(CancellationToken cancellationToken = default)
    {
        if (_document is null || _connector is null)
        {
            return;
        }

        var loaded = await specLoader
            .LoadFieldOptionsAsync(_document, _connector, cancellationToken, runtimeConfigPath: _runtimeConfigPath)
            .ConfigureAwait(false);
        _fieldOptions = loaded;
    }

    public IReadOnlyList<string> GetFieldOptions(string filterName) =>
        _fieldOptions.ForFilter(filterName);

    public void ApplyDateFilter(string name, DateOnly from, DateOnly to) =>
        Filters.SetDate(name, from, to);

    public void ApplyFieldFilter(string name, IEnumerable<string> values) =>
        Filters.SetField(name, values.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList());

    public void ApplyTopFilter(string name, int limit) =>
        Filters.SetTop(name, limit);

    public Task<CardRenderResult> RenderCardAsync(CardDefinition card, CancellationToken cancellationToken = default)
    {
        var effectiveCard = DocumentFlowBinder.MaterializeCard(ResolveEffectiveCard(card), Document);
        var queryFilters = cardLocalFilters.ComposeQueryFilters(Filters, card, FilterIndex);
        var providerId = FlowCardExecution.ResolveProviderId(effectiveCard);
        var connector = runtimeConnectorResolver.Resolve(
            _runtimeConfigPath ?? throw new InvalidOperationException("Dashboard not loaded."),
            providerId);
        return cardRenderService.RenderAsync(
            effectiveCard,
            Document,
            queryFilters,
            FilterIndex,
            _specLibrary,
            connector,
            _specDirectory,
            cancellationToken);
    }

    public Task<IReadOnlyDictionary<string, CardSlotRenderResult>> RenderInteriorSlotsAsync(
        CardDefinition card,
        CancellationToken cancellationToken = default)
    {
        var effectiveCard = DocumentFlowBinder.MaterializeCard(ResolveEffectiveCard(card), Document);
        var queryFilters = cardLocalFilters.ComposeQueryFilters(Filters, card, FilterIndex);
        var providerId = FlowCardExecution.ResolveProviderId(effectiveCard);
        var connector = runtimeConnectorResolver.Resolve(
            _runtimeConfigPath ?? throw new InvalidOperationException("Dashboard not loaded."),
            providerId);
        return cardRenderService.RenderInteriorSlotsAsync(
            effectiveCard,
            Document,
            queryFilters,
            FilterIndex,
            _specLibrary,
            connector,
            _specDirectory,
            cancellationToken);
    }

    private string? ActiveViewOf(CardDefinition card) =>
        cardViewState.GetActiveView(card.Id) ?? CardViewSwitchApplier.ResolveDefaultViewId(card.ExtensionBlocks);

    /// <summary>
    /// The card as this session shows it: in a preview, in its simplified form with the diagram of the previewed kind
    /// (plugins/input/input-module, input.preview-shows-the-kind-view); otherwise in its active view.
    /// </summary>
    private CardDefinition ShownCard(CardDefinition card) =>
        CardPreviewApplier.TryApply(card, previewMode.Kinds, ActiveViewOf(card), _specLibrary, Document.DashboardFilters)
        ?? CardViewSwitchApplier.Apply(card, ActiveViewOf(card));

    private CardDefinition ResolveEffectiveCard(CardDefinition card) =>
        ApplyViewerPreferences(ShownCard(card));

    public CardDefinition ApplyViewerPreferences(CardDefinition card)
    {
        var (kind, family) = ViewerTargets(card);
        var effective = viewerPreferences.Resolve(card, _specLibrary, kind, family);
        var block = new PresentationBlock(
            FSharpOption<string>.None,
            new Dictionary<string, string>(effective.Properties, StringComparer.OrdinalIgnoreCase));
        return card.WithPresentation(FSharpOption<PresentationBlock>.Some(block));
    }

    private readonly Dictionary<string, (string Key, IReadOnlyList<DashSpec.Modeling.Parse.Layout.Slot>? Slots)> _viewerInteriors =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>What the interior plan depends on: the viewer's saved layer (slot sides, legend side/hidden) and the previewed kinds.</summary>
    private string InteriorKey() =>
        string.Join('|', viewerPreferences.All()
            .OrderBy(layer => layer.Target, StringComparer.OrdinalIgnoreCase)
            .Select(layer =>
                layer.Target + ":" +
                string.Join(',', layer.Values
                    .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(pair => $"{pair.Key}={pair.Value}")))) +
        "#" + string.Join(',', previewMode.Kinds);

    public IReadOnlyList<DashSpec.Modeling.Parse.Layout.Slot>? ViewerInteriorFor(string cardId)
    {
        var key = InteriorKey();
        if (_viewerInteriors.TryGetValue(cardId, out var cached) && cached.Key == key)
        {
            return cached.Slots;
        }

        var card = Document.Cards.FirstOrDefault(c => string.Equals(c.Id, cardId, StringComparison.OrdinalIgnoreCase));
        if (card is not null)
        {
            var (kind, family) = ViewerTargets(card);
            var legend = viewerPreferences.Resolve(card, _specLibrary, kind, family).Get("legend");
            if (legend is { Value: "hidden" or "none" } &&
                legend.Source is PresentationSource.ViewerFamily or PresentationSource.ViewerKind &&
                card.InteriorBoard is not null &&
                FSharpOption<DashSpec.Modeling.Parse.Layout.LayoutBoardDefinition>.get_IsSome(card.InteriorBoard))
            {
                card = card.WithInteriorBoard(FSharpOption<DashSpec.Modeling.Parse.Layout.LayoutBoardDefinition>.Some(
                    LegendSlotLayout.RemoveToken(card.InteriorBoard.Value)));
            }
        }

        // The stage presentation is the card's own presentation with the viewer layer applied; a previewed
        // card is planned as shown — simplified; a role slot is reseated to the viewer's chosen side.
        var withViewerLayer = card is null ? null : ApplyViewerPreferences(card);
        var simplified = withViewerLayer is null
            ? null
            : CardPreviewApplier.TryApply(withViewerLayer, previewMode.Kinds, ActiveViewOf(card!), _specLibrary, Document.DashboardFilters);
        var planned = simplified
                      ?? (withViewerLayer is null
                          ? null
                          : SlotPositionPlanner.Reseat(withViewerLayer, viewerPreferences.SideOf) ?? withViewerLayer);
        var slots = planned is null ? null : SlotPlaneBuilder.PlanInterior(Document, planned, _specLibrary);
        _viewerInteriors[cardId] = (key, slots);
        return slots;
    }

    /// <summary>
    /// The kind and family whose viewer layers apply to the card as it is shown — the same card the render draws
    /// (<see cref="ShownCard"/>). The caller may pass the document card: a layer change then finds the cards the
    /// preview simplifies to that kind and the cards whose `views` switch draws it.
    /// </summary>
    public (string Kind, string Family) ViewerTargets(CardDefinition card)
    {
        var kind = CardResolver.ResolveKind(ShownCard(card), _specLibrary, Document.DashboardFilters);
        return (kind, DiagramKindRegistry.Resolve(kind).DataFamily.ToString().ToLowerInvariant());
    }

    public async Task LoadFromTextAsync(
        string text,
        string specFullPath,
        string sourceLabel,
        CancellationToken cancellationToken = default,
        ReportLoadOptions? options = null)
    {
        var loaded = await specLoader
            .LoadFromTextAsync(text, specFullPath, sourceLabel, cancellationToken, options)
            .ConfigureAwait(false);

        _document = loaded.Document;
        _specLibrary = loaded.Library;
        _connector = loaded.Connector;
        _filterIndex = loaded.FilterIndex;
        _filters = loaded.Filters;
        _fieldOptions = loaded.FieldOptions;
        _specDirectory = loaded.SpecDirectory;
        _runtimeConfigPath = loaded.RuntimeConfigPath;
        SlotPlane = loaded.SlotPlane;
        _viewerInteriors.Clear();
        LoadedSpecSource = loaded.SourceLabel;
    }
}

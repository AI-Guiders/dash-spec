using System.Reflection;
using DashSpec.Abstractions.Plugins;

namespace DashSpec.Composition.Plugins;

public sealed class DashSpecContributorRegistry : IDashSpecContributorRegistry
{
    private readonly List<LoadedPluginEntry> _plugins = [];
    private readonly Dictionary<string, DiagramKindContributorDescriptor> _diagramKinds =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ExtensionBlockContributorDescriptor> _extensionBlocks =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, InteractionHandlerDescriptor> _interactionHandlers =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ActionHandlerDescriptor> _actionHandlers =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, VizRendererDescriptor> _vizRenderers =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ClickSourceContributorDescriptor> _clickSources =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, PhraseTemplateDescriptor> _phraseTemplates =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _presentationProperties = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<(string LogicalPath, string Content)> _embeddedUnits = [];
    private readonly Dictionary<string, ScopeContributorDescriptor> _scopeContributors =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, FilterWidgetContributorDescriptor> _filterWidgets =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, CardChromeContributorDescriptor> _cardChrome =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly List<IDashSpecEndpointContributor> _endpointContributors = [];
    private readonly List<DashSpecCommandDescriptor> _commands = [];
    private readonly Dictionary<string, RuleCheckerContributorDescriptor> _ruleCheckers =
        new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, RuleCheckerContributorDescriptor> RuleCheckers => _ruleCheckers;

private readonly Dictionary<string, Type> _vizComponents = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Type> _vizToolbars = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Type> _cardChromeComponents = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Type> _PluginComponents = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Type> _filterWidgetComponents = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Type> _headComponents = [];
    private readonly List<Type> _scriptsComponents = [];
    private readonly List<ControlCenterSectionDescriptor> _controlCenterSections = [];
    private readonly List<DashSpec.Abstractions.Viewer.ViewerPropertyDeclaration> _viewerProperties = [];
    private readonly Dictionary<string, string> _viewerPropertyProviders = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Assemblies that contribute routable components to the viewer.
    /// <para>
    /// Every loaded plugin's assembly lands here, and so does the assembly of every registered
    /// component. This is what makes a plugin-owned <c>@page</c> a first-class route: the host
    /// hands this set to the Blazor router, so a vertical plugin can ship a page of its own
    /// without the host or the surface naming a plugin type (host/host/ui-copy-ssot, host/surface-blazor/as-plugins-bff).
    /// </para>
    /// <para>
    /// The set is the single source of truth: the host's server-side endpoint and the client-side
    /// <c>&lt;Router&gt;</c> both read it, so they cannot drift apart. Adding a new kind of
    /// component registration therefore needs no change here — track the component's assembly
    /// and the set follows.
    /// </para>
    /// </summary>
    private readonly HashSet<Assembly> _componentAssemblies = [];

    /// <summary>Assemblies contributing routable components (see <see cref="_componentAssemblies"/>).</summary>
    public IReadOnlyCollection<Assembly> ComponentAssemblies => _componentAssemblies;

    public IReadOnlyList<IDashSpecEndpointContributor> EndpointContributors => _endpointContributors;

    public IReadOnlyList<DashSpecCommandDescriptor> CommandDescriptors => _commands;

    public IReadOnlyList<Type> HeadComponents => _headComponents;

    public IReadOnlyList<Type> ScriptsComponents => _scriptsComponents;

    public IReadOnlyList<ControlCenterSectionDescriptor> ControlCenterSections => _controlCenterSections;

    public IReadOnlyList<(string LogicalPath, string Content)> EmbeddedUnits => _embeddedUnits;

    public bool ContainsPlugin(string pluginId) =>
        _plugins.Any(x => string.Equals(x.Id, pluginId, StringComparison.OrdinalIgnoreCase));

    public void RegisterPlugin(IDashSpecPlugin plugin)
    {
        if (ContainsPlugin(plugin.Id))
        {
            throw new InvalidOperationException($"Duplicate plugin id '{plugin.Id}'.");
        }

        _plugins.Add(new LoadedPluginEntry(plugin.Id, plugin.DisplayName, plugin.Tier));

        // A plugin's own assembly is routable: if it ships an @page component, the router must
        // know the assembly (surfaces as plugins: host/surface-blazor/as-plugins-bff). Tracked before contributions so a
        // plugin that registers nothing is still routable.
        TrackComponentAssembly(plugin.GetType());

        foreach (var property in plugin.PresentationProperties)
        {
            if (!string.IsNullOrWhiteSpace(property))
            {
                _presentationProperties.Add(property.Trim());
            }
        }

        const string stdlibPrefix = "stdlib/";
        var pluginAssembly = plugin.GetType().Assembly;
        foreach (var resourceName in pluginAssembly.GetManifestResourceNames())
        {
            if (!resourceName.StartsWith(stdlibPrefix, StringComparison.OrdinalIgnoreCase) ||
                !resourceName.EndsWith(".ds", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            using var stream = pluginAssembly.GetManifestResourceStream(resourceName);
            if (stream is null)
            {
                continue;
            }

            using var reader = new StreamReader(stream);

            // A logical path always uses forward slashes, whatever the resource name carries from the OS.
            _embeddedUnits.Add((resourceName.Replace('\\', '/'), reader.ReadToEnd()));
        }

        if (plugin.HeadComponent is { } headType)
        {
            RegisterHeadComponent(headType);
        }

        if (plugin.ScriptsComponent is { } scriptsType)
        {
            RegisterScriptsComponent(scriptsType);
        }

        plugin.RegisterContributors(this);

        if (plugin is IDashSpecEndpointContributor endpointContributor)
        {
            _endpointContributors.Add(endpointContributor);
        }
    }

    public void AddDiagramKind(DiagramKindContributorDescriptor descriptor)
    {
        if (!_diagramKinds.TryAdd(descriptor.KindId, descriptor))
        {
            throw new InvalidOperationException(
                $"Duplicate diagram kind '{descriptor.KindId}' from plugin '{descriptor.PluginId}'.");
        }

        TrackPlugin(descriptor.PluginId, diagramKind: descriptor.KindId);
    }

    public void AddExtensionBlock(ExtensionBlockContributorDescriptor descriptor)
    {
        if (!_extensionBlocks.TryAdd(descriptor.BlockKeyword, descriptor))
        {
            throw new InvalidOperationException(
                $"Duplicate extension block '{descriptor.BlockKeyword}' from plugin '{descriptor.PluginId}'.");
        }

        TrackPlugin(descriptor.PluginId, extensionBlock: descriptor.BlockKeyword);
    }

    public void AddInteractionHandler(InteractionHandlerDescriptor descriptor)
    {
        if (!_interactionHandlers.TryAdd(descriptor.HandlerId, descriptor))
        {
            throw new InvalidOperationException(
                $"Duplicate interaction handler '{descriptor.HandlerId}' from plugin '{descriptor.PluginId}'.");
        }

        TrackPlugin(descriptor.PluginId, interactionHandler: descriptor.HandlerId);
    }

    public void AddActionHandler(ActionHandlerDescriptor descriptor)
    {
        if (!_actionHandlers.TryAdd(descriptor.ActionId, descriptor))
        {
            throw new InvalidOperationException(
                $"Duplicate action handler '{descriptor.ActionId}' from plugin '{descriptor.PluginId}'.");
        }

        TrackPlugin(descriptor.PluginId, actionHandler: descriptor.ActionId);
    }

    public void AddVizRenderer(VizRendererDescriptor descriptor)
    {
        if (!_vizRenderers.TryAdd(descriptor.RendererId, descriptor))
        {
            throw new InvalidOperationException(
                $"Duplicate viz renderer '{descriptor.RendererId}' from plugin '{descriptor.PluginId}'.");
        }

        TrackPlugin(descriptor.PluginId);
    }

    /// <summary>Declares a click source a plugin's diagram family renders (presentation/card-click/sourced-clicks).</summary>
    public void AddClickSource(ClickSourceContributorDescriptor descriptor)
    {
        if (!_clickSources.TryAdd(descriptor.SourceId, descriptor))
        {
            throw new InvalidOperationException(
                $"Duplicate click source '{descriptor.SourceId}' from plugin '{descriptor.PluginId}'.");
        }

        TrackPlugin(descriptor.PluginId, clickSource: descriptor.SourceId);
    }

    public void AddPhraseTemplate(PhraseTemplateDescriptor descriptor)
    {
        var key = $"{descriptor.Scope}::{descriptor.Pattern}";
        if (!_phraseTemplates.TryAdd(key, descriptor))
        {
            throw new InvalidOperationException(
                $"Duplicate phrase template '{descriptor.Pattern}' in scope '{descriptor.Scope}' from plugin '{descriptor.PluginId}'.");
        }

        TrackPlugin(descriptor.PluginId, phraseTemplate: descriptor.Pattern);
    }

    public void AddScopeContributor(ScopeContributorDescriptor descriptor)
    {
        if (!_scopeContributors.TryAdd(descriptor.ScopeId, descriptor))
        {
            throw new InvalidOperationException(
                $"Duplicate scope '{descriptor.ScopeId}' from plugin '{descriptor.PluginId}'.");
        }

        TrackPlugin(descriptor.PluginId);
    }

    public void AddFilterWidget(FilterWidgetContributorDescriptor descriptor)
    {
        if (!_filterWidgets.TryAdd(descriptor.WidgetId, descriptor))
        {
            throw new InvalidOperationException(
                $"Duplicate filter widget '{descriptor.WidgetId}' from plugin '{descriptor.PluginId}'.");
        }

        TrackPlugin(descriptor.PluginId, filterWidget: descriptor.WidgetId);
    }

    public void RegisterFilterWidgetComponent(string widgetId, Type componentType)
    {
        if (string.IsNullOrWhiteSpace(widgetId))
        {
            throw new ArgumentException("Widget id is required.", nameof(widgetId));
        }

        // IComponent validation lives in the surface registries (plugins/composition/dsc-cli-composition-root): the kernel collects Type maps only.
        if (!_filterWidgetComponents.TryAdd(widgetId, componentType))
        {
            throw new InvalidOperationException($"Duplicate filter widget component registration for '{widgetId}'.");
        }

        TrackComponentAssembly(componentType);
    }

    public IReadOnlyDictionary<string, Type> FilterWidgetComponents => _filterWidgetComponents;

    public void AddCardChrome(CardChromeContributorDescriptor descriptor)
    {
        if (!_cardChrome.TryAdd(descriptor.BlockKeyword, descriptor))
        {
            throw new InvalidOperationException(
                $"Duplicate card chrome block '{descriptor.BlockKeyword}' from plugin '{descriptor.PluginId}'.");
        }

        TrackPlugin(descriptor.PluginId, cardChrome: descriptor.BlockKeyword);
    }

    public void AddControlCenterSection(ControlCenterSectionDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);

        if (descriptor.ComponentType is null && string.IsNullOrWhiteSpace(descriptor.ModuleLogicalPath))
        {
            throw new ArgumentException(
                "A Control Center section is either a component or a built-in module.",
                nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.PluginId) || !ContainsPlugin(descriptor.PluginId))
        {
            throw new InvalidOperationException(
                $"Control Center section '{descriptor.Id}' must be contributed by a registered plugin.");
        }

        if (string.IsNullOrWhiteSpace(descriptor.Id))
        {
            throw new ArgumentException("Section id is required.", nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.Title))
        {
            throw new ArgumentException("Section title is required.", nameof(descriptor));
        }

        if (_controlCenterSections.Any(x => string.Equals(x.Id, descriptor.Id, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException(
                $"Duplicate Control Center section id '{descriptor.Id}' from plugin '{descriptor.PluginId}'.");
        }

        var parameters = descriptor.Parameters?.ToDictionary(
            static pair => pair.Key,
            static pair => pair.Value,
            StringComparer.Ordinal);
        _controlCenterSections.Add(descriptor with { Parameters = parameters });
        if (descriptor.ComponentType is { } componentType)
        {
            TrackComponentAssembly(componentType);
        }

        TrackPlugin(descriptor.PluginId);
    }

    public IReadOnlyList<DashSpec.Abstractions.Viewer.ViewerPropertyDeclaration> ViewerProperties => _viewerProperties;

    public IReadOnlyDictionary<string, string> ViewerPropertyProviders => _viewerPropertyProviders;

    public void AddViewerProperty(string pluginId, DashSpec.Abstractions.Viewer.ViewerPropertyDeclaration declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);

        if (string.IsNullOrWhiteSpace(pluginId) || !ContainsPlugin(pluginId))
        {
            throw new InvalidOperationException(
                $"Viewer property '{declaration.Name}' must be declared by a registered plugin.");
        }

        if (string.IsNullOrWhiteSpace(declaration.Name))
        {
            throw new ArgumentException("Viewer property name is required.", nameof(declaration));
        }

        if (_viewerPropertyProviders.TryGetValue(declaration.Name, out var owner))
        {
            throw new InvalidOperationException(
                $"Viewer property '{declaration.Name}' is already declared by plugin '{owner}' (plugin '{pluginId}' tried to declare it again).");
        }

        _viewerProperties.Add(declaration);
        _viewerPropertyProviders[declaration.Name] = pluginId;
        TrackPlugin(pluginId);
    }

    public void AddCommand(DashSpecCommandDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        if (string.IsNullOrWhiteSpace(descriptor.CommandId))
        {
            throw new ArgumentException("CommandId is required.", nameof(descriptor));
        }

        if (_commands.Any(x => string.Equals(x.CommandId, descriptor.CommandId, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException(
                $"Duplicate command id '{descriptor.CommandId}' from plugin '{descriptor.PluginId}'.");
        }

        _commands.Add(descriptor);
        TrackPlugin(descriptor.PluginId);
    }

    public void AddRuleChecker(RuleCheckerContributorDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        if (string.IsNullOrWhiteSpace(descriptor.CheckerId))
        {
            throw new ArgumentException("CheckerId is required.", nameof(descriptor));
        }

        if (!_ruleCheckers.TryAdd(descriptor.CheckerId, descriptor))
        {
            throw new InvalidOperationException(
                $"Duplicate rule checker '{descriptor.CheckerId}' from plugin '{descriptor.PluginId}'.");
        }

        TrackPlugin(descriptor.PluginId);
    }

    public void RegisterCardVizComponent(string rendererId, Type componentType)
    {
        if (string.IsNullOrWhiteSpace(rendererId))
        {
            throw new ArgumentException("Renderer id is required.", nameof(rendererId));
        }

        // IComponent validation lives in the surface registries (plugins/composition/dsc-cli-composition-root): the kernel collects Type maps only.
        if (!_vizComponents.TryAdd(rendererId, componentType))
        {
            throw new InvalidOperationException($"Duplicate viz component registration for '{rendererId}'.");
        }

        TrackComponentAssembly(componentType);
    }

    public void RegisterVizCardToolbar(string rendererId, Type toolbarComponentType)
    {
        if (string.IsNullOrWhiteSpace(rendererId))
        {
            throw new ArgumentException("Renderer id is required.", nameof(rendererId));
        }

        // IComponent validation lives in the surface registries (plugins/composition/dsc-cli-composition-root): the kernel collects Type maps only.
        if (!_vizToolbars.TryAdd(rendererId, toolbarComponentType))
        {
            throw new InvalidOperationException($"Duplicate viz toolbar registration for '{rendererId}'.");
        }

        TrackComponentAssembly(toolbarComponentType);
    }

    public void RegisterCardChromeComponent(string pluginId, Type componentType)
    {
        if (string.IsNullOrWhiteSpace(pluginId))
        {
            throw new ArgumentException("Plugin id is required.", nameof(pluginId));
        }

        // IComponent validation lives in the surface registries (plugins/composition/dsc-cli-composition-root): the kernel collects Type maps only.
        if (!_cardChromeComponents.TryAdd(pluginId, componentType))
        {
            throw new InvalidOperationException($"Duplicate card chrome component registration for '{pluginId}'.");
        }

        TrackComponentAssembly(componentType);
    }

    public void RegisterPluginComponent(string slotId, Type componentType)
    {
        if (string.IsNullOrWhiteSpace(slotId))
        {
            throw new ArgumentException("Slot id is required.", nameof(slotId));
        }

        // IComponent validation lives in the surface registries (plugins/composition/dsc-cli-composition-root): the kernel collects Type maps only.
        if (_PluginComponents.TryGetValue(slotId, out var existing))
        {
            // Several viz plugins share one slot component; identical re-registration is fine.
            if (existing != componentType)
            {
                throw new InvalidOperationException(
                    $"Slot '{slotId}' already has component '{existing.FullName}'; cannot register '{componentType.FullName}'.");
            }

            return;
        }

        _PluginComponents[slotId] = componentType;

        TrackComponentAssembly(componentType);
    }

    public void RegisterHeadComponent(Type componentType)
    {
        ArgumentNullException.ThrowIfNull(componentType);
        if (!_headComponents.Contains(componentType))
        {
            _headComponents.Add(componentType);
        }

        TrackComponentAssembly(componentType);
    }

    public void RegisterScriptsComponent(Type componentType)
    {
        ArgumentNullException.ThrowIfNull(componentType);
        if (!_scriptsComponents.Contains(componentType))
        {
            _scriptsComponents.Add(componentType);
        }

        TrackComponentAssembly(componentType);
    }

    /// <summary>Remembers an assembly as a contributor of routable components (see <see cref="ComponentAssemblies"/>).</summary>
    private void TrackComponentAssembly(Type componentType) =>
        _componentAssemblies.Add(componentType.Assembly);

    public IReadOnlyDictionary<string, Type> VizComponents => _vizComponents;

    public IReadOnlyDictionary<string, Type> VizToolbars => _vizToolbars;

    public IReadOnlyDictionary<string, CardChromeContributorDescriptor> CardChromeBlocks => _cardChrome;

    public IReadOnlyDictionary<string, Type> CardChromeComponents => _cardChromeComponents;

    public IReadOnlyDictionary<string, Type> PluginComponents => _PluginComponents;

    public bool TryGetPluginComponent(string slotId, out Type componentType) =>
        _PluginComponents.TryGetValue(slotId, out componentType!);

    public IReadOnlyDictionary<string, FilterWidgetContributorDescriptor> FilterWidgets => _filterWidgets;

    public IReadOnlyList<PhraseTemplateDescriptor> PhraseTemplates =>
        _phraseTemplates.Values.ToList();

    public IReadOnlySet<string> ExtensionBlockKeywords =>
        _extensionBlocks.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, ExtensionBlockContributorDescriptor> ExtensionBlocks => _extensionBlocks;

    public IReadOnlyDictionary<string, DiagramKindContributorDescriptor> DiagramKinds => _diagramKinds;

    public IReadOnlyDictionary<string, InteractionHandlerDescriptor> InteractionHandlers => _interactionHandlers;

    /// <summary>Click sources rendered by plugin diagram families (presentation/card-click/sourced-clicks).</summary>
    public IReadOnlyDictionary<string, ClickSourceContributorDescriptor> ClickSources => _clickSources;

    /// <summary>Plugin-declared presentation properties (union over active plugins).</summary>
    public IReadOnlySet<string> PresentationProperties => _presentationProperties;

    public IReadOnlyDictionary<string, ActionHandlerDescriptor> ActionHandlers => _actionHandlers;

    public DashSpecPluginCapabilities BuildCapabilities(string bundle) =>
        new()
        {
            Bundle = bundle,
            DiagramKinds = _diagramKinds.Keys.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
            ExtensionBlocks = _extensionBlocks.Keys.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
            InteractionHandlers = _interactionHandlers.Keys.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
            ActionHandlers = _actionHandlers.Keys.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
            VizRenderers = _vizRenderers.Keys.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
            PhraseScopes = _scopeContributors.Keys.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
            PhraseTemplates = _phraseTemplates.Values
                .Select(x => $"{x.Scope}: {x.Pattern} -> {x.HandlerId}")
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            FilterWidgets = _filterWidgets.Keys.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
            CardChromeBlocks = _cardChrome.Keys.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
            Commands = _commands
                .Select(x => new DashSpecCommandCapability
                {
                    PluginId = x.PluginId,
                    CommandId = x.CommandId,
                    Path = x.Path,
                    Help = x.Help,
                    ArgTail = x.ArgTail,
                    PathAliases = x.PathAliases?.ToList() ?? [],
                    Group = x.Group,
                })
                .ToList(),
            Plugins = _plugins
                .Select(entry => new LoadedPluginCapability
                {
                    Id = entry.Id,
                    DisplayName = entry.DisplayName,
                    Tier = entry.Tier.ToString(),
                    DiagramKinds = entry.DiagramKinds.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
                    ExtensionBlocks = entry.ExtensionBlocks.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
                    InteractionHandlers = entry.InteractionHandlers.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
                    ActionHandlers = entry.ActionHandlers.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
                    PhraseTemplates = entry.PhraseTemplates.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
                    FilterWidgets = entry.FilterWidgets.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
                    CardChromeBlocks = entry.CardChromeBlocks.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
                })
                .ToList(),
        };

    private void TrackPlugin(
        string pluginId,
        string? diagramKind = null,
        string? extensionBlock = null,
        string? interactionHandler = null,
        string? actionHandler = null,
        string? phraseTemplate = null,
        string? filterWidget = null,
        string? cardChrome = null,
        string? clickSource = null)
    {
        var entry = _plugins.FirstOrDefault(x => string.Equals(x.Id, pluginId, StringComparison.OrdinalIgnoreCase));
        if (entry is null)
        {
            return;
        }

        if (diagramKind is not null)
        {
            entry.DiagramKinds.Add(diagramKind);
        }

        if (extensionBlock is not null)
        {
            entry.ExtensionBlocks.Add(extensionBlock);
        }

        if (interactionHandler is not null)
        {
            entry.InteractionHandlers.Add(interactionHandler);
        }

        if (actionHandler is not null)
        {
            entry.ActionHandlers.Add(actionHandler);
        }

        if (phraseTemplate is not null)
        {
            entry.PhraseTemplates.Add(phraseTemplate);
        }

        if (filterWidget is not null)
        {
            entry.FilterWidgets.Add(filterWidget);
        }

        if (cardChrome is not null)
        {
            entry.CardChromeBlocks.Add(cardChrome);
        }

        if (clickSource is not null)
        {
            entry.ClickSources.Add(clickSource);
        }
    }

    private sealed class LoadedPluginEntry(string id, string displayName, PluginTier tier)
    {
        public string Id { get; } = id;

        public string DisplayName { get; } = displayName;

        public PluginTier Tier { get; } = tier;

        public HashSet<string> DiagramKinds { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> ExtensionBlocks { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> InteractionHandlers { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> ActionHandlers { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> ClickSources { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> PhraseTemplates { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> FilterWidgets { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> CardChromeBlocks { get; } = new(StringComparer.OrdinalIgnoreCase);
    }
}

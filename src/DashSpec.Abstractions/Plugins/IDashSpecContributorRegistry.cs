namespace DashSpec.Abstractions.Plugins;

public interface IDashSpecContributorRegistry
{
    void AddDiagramKind(DiagramKindContributorDescriptor descriptor);

    void AddExtensionBlock(ExtensionBlockContributorDescriptor descriptor);

    void AddInteractionHandler(InteractionHandlerDescriptor descriptor);

    void AddActionHandler(ActionHandlerDescriptor descriptor);

    void AddVizRenderer(VizRendererDescriptor descriptor);

    /// <summary>Declares a click source a plugin's diagram family renders (ADR-0107).</summary>
    void AddClickSource(ClickSourceContributorDescriptor descriptor);

    void AddPhraseTemplate(PhraseTemplateDescriptor descriptor);

    void AddScopeContributor(ScopeContributorDescriptor descriptor);

    void AddFilterWidget(FilterWidgetContributorDescriptor descriptor);

    void RegisterFilterWidgetComponent(string widgetId, Type componentType);

    /// <summary>
    /// Registers the component the host renders for a well-known slot
    /// (<see cref="DashSpecPluginComponents"/>). Registering the same type twice is a no-op.
    /// </summary>
    void RegisterPluginComponent(string slotId, Type componentType);

    /// <summary>
    /// Registers a plugin-owned card chrome component, rendered in the card head toolbar for every card.
    /// The component decides whether it applies and owns its own copy (ADR-0077).
    /// </summary>
    void RegisterCardChromeComponent(string pluginId, Type componentType);

    void RegisterHeadComponent(Type componentType);

    void RegisterScriptsComponent(Type componentType);

    void AddCardChrome(CardChromeContributorDescriptor descriptor);

    void RegisterCardVizComponent(string rendererId, Type componentType);

    void RegisterVizCardToolbar(string rendererId, Type toolbarComponentType);

    void AddCommand(DashSpecCommandDescriptor descriptor);

    void AddRuleChecker(RuleCheckerContributorDescriptor descriptor);

    void AddUnitKind(UnitKindContributorDescriptor descriptor);

    IReadOnlyList<ControlCenterSectionDescriptor> ControlCenterSections { get; }

    void AddControlCenterSection(ControlCenterSectionDescriptor descriptor);

    /// <summary>Presentation properties the viewer may override, as declared by their providers.</summary>
    IReadOnlyList<DashSpec.Abstractions.Viewer.ViewerPropertyDeclaration> ViewerProperties { get; }

    /// <summary>Property name to the id of the plugin that declared it.</summary>
    IReadOnlyDictionary<string, string> ViewerPropertyProviders { get; }

    /// <summary>A provider declares a presentation property: its name, value type and accepted values.</summary>
    void AddViewerProperty(string pluginId, DashSpec.Abstractions.Viewer.ViewerPropertyDeclaration declaration);
}

public sealed record RuleCheckerContributorDescriptor(
    string PluginId,
    string CheckerId,
    string Code,
    Action<object> Validate);

public sealed record UnitKindContributorDescriptor(
    string PluginId,
    string KindKeyword,
    Func<string, string?, object> Project);

public sealed record VizCardToolbarDescriptor(string RendererId, Type ComponentType);

/// <summary>Filter widget role contract (ADR-0118): the role + candidate domain
/// declare WHAT the widget provides (selector over values/dates/numbers); the skin
/// mode declares who paints it — cascade (stack paints via cascade/variables) or own
/// (the widget ships structural css only... legacy `own` widgets still carry skin css,
/// marked for migration).</summary>
public sealed record FilterWidgetContributorDescriptor(
    string PluginId,
    string WidgetId,
    IReadOnlyList<string> FilterKinds,
    string Role = "selector",
    string Domain = "values",
    string Skin = "cascade");

public enum CardChromeRenderKind
{
    Buttons,
    ViewSwitch,
}

public sealed record CardChromeContributorDescriptor(
    string PluginId,
    string BlockKeyword,
    CardChromeRenderKind RenderKind,
    string? ActionId = null);

public sealed record DiagramKindContributorDescriptor(
    string PluginId,
    string KindId,
    string DataFamily,
    bool SupportsTopLimit,
    IReadOnlyList<string> BindingProperties);

public sealed record ExtensionBlockContributorDescriptor(
    string PluginId,
    string BlockKeyword,
    IReadOnlyList<string> AllowedScopes,
    IReadOnlyList<string> PropertyNames);

public sealed record InteractionHandlerDescriptor(
    string PluginId,
    string HandlerId,
    string DisplayName);

/// <summary>Click source rendered by a plugin's diagram family (ADR-0107): the `on &lt;source&gt; click` vocabulary.</summary>
public sealed record ClickSourceContributorDescriptor(
    string PluginId,
    string SourceId);

public sealed record ActionHandlerDescriptor(
    string PluginId,
    string ActionId,
    string DisplayName);

public sealed record VizRendererDescriptor(
    string PluginId,
    string RendererId,
    string DataFamily);

/// <summary>A component and its navigation metadata contributed to the Control Center.</summary>
public sealed record ControlCenterSectionDescriptor(
    string PluginId,
    string Id,
    string Title,
    string Description,
    Type ComponentType,
    IReadOnlyDictionary<string, object>? Parameters = null);

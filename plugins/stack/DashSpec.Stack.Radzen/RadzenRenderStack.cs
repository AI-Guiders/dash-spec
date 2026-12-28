using DashSpec.Abstractions.Viz;
using DashSpec.Stack.Radzen.Components;

namespace DashSpec.Stack.Radzen;

/// <summary>
/// Complete UI controls specification for the Radzen render stack (presentation/render-stack/stack-choice-and-theme-token, presentation/filter/widget-role-contract).
/// </summary>
public sealed class RadzenStackControlsSpecification : IRenderStackControlsSpecification
{
    public Type ViewSwitchComponent => typeof(RadzenCardViewSwitch);

    public Type ButtonComponent => typeof(RadzenCardButton);

    public Type NumberInputComponent => typeof(RadzenNumberInput);

    public Type ChoiceInputComponent => typeof(RadzenChoiceInput);

    public Type FlagInputComponent => typeof(RadzenFlagInput);

    public Type SidebarComponent => typeof(RadzenSidebar);

    public Type SectionBarComponent => typeof(RadzenSectionBar);

    public bool UsesSidebarNavigation => true;

    public Type FilterSelectorComponent => typeof(RadzenSelectorValues);

    public Type FilterDateInputComponent => typeof(RadzenDateInput);

    public Type FilterRangeInputComponent => typeof(RadzenRangeDateInput);
}

/// <summary>
/// Radzen render stack (presentation/render-stack/stack-choice-and-theme-token): the visual language of the surface — controls by role, themes
/// and assets. Which families it draws and what it hands to guests is declared by the renderer
/// plugin of the same name (Viz.Radzen), not here.
/// </summary>
public sealed class RadzenRenderStack : IRenderStack
{
    public string Name => "radzen";

    public IReadOnlyList<ViewerTheme> Themes { get; } =
        RadzenColorSchemes.All
            .Select(t => new ViewerTheme(t.Token, t.Label))
            .ToList();

    public string DefaultThemeToken => RadzenColorSchemes.DefaultToken;

    public Type? HeadComponent => typeof(RadzenStackHead);

    public Type? ScriptsComponent => typeof(RadzenStackScripts);

    public IRenderStackControlsSpecification Controls { get; } = new RadzenStackControlsSpecification();
}

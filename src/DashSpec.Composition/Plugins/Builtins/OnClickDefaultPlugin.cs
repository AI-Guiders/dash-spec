using DashSpec.Abstractions.Plugins;
using DashSpec.Viz;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DashSpec.Composition.Plugins.Builtins;

public sealed class OnClickDefaultPlugin : IDashSpecPlugin
{
    public string Id => "on_click_default";

    public string DisplayName => "Default card click interactions";

    public PluginTier Tier => PluginTier.Core;

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void RegisterContributors(IDashSpecContributorRegistry registry)
    {
        registry.AddInteractionHandler(new InteractionHandlerDescriptor(
            Id,
            "selection_list",
            "Selection list from tooltip"));

        registry.AddInteractionHandler(new InteractionHandlerDescriptor(
            Id,
            "drill_down",
            "Apply filter context and navigate (set/goto wiring)"));

        registry.AddPhraseTemplate(new PhraseTemplateDescriptor(
            Id,
            "drill_down",
            PhraseScopes.OnClick,
            "drill to {section} with {target} from {from}",
            [
                new PhraseSlotDescriptor("section", PhraseSlotKind.Ident),
                new PhraseSlotDescriptor("target", PhraseSlotKind.Ident),
                new PhraseSlotDescriptor("from", PhraseSlotKind.Ident),
            ]));
    }
}

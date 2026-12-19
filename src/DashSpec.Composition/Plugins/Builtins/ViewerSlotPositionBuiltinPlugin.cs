using DashSpec.Abstractions.Plugins;
using DashSpec.Abstractions.Viewer;
using DashSpec.Modeling.Parse.Card;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DashSpec.Composition.Plugins.Builtins;

/// <summary>
/// The side of the card a slot with a role stands on (presentation/layout/slot-position-by-viewer).
/// One setting offered to every role the language knows; the layer belongs to the role, not to a slot name.
/// </summary>
public sealed class ViewerSlotPositionBuiltinPlugin : IDashSpecPlugin
{
    public string Id => "viewer_slot_position";

    public string DisplayName => "Viewer slot position";

    public PluginTier Tier => PluginTier.Core;

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void RegisterContributors(IDashSpecContributorRegistry registry) =>
        registry.AddViewerProperty(
            Id,
            ViewerPropertyDeclaration.Choice("position", "left", "right", "top", "bottom")
                .WithAppliesTo([.. DashSpec.Modeling.Parse.Card.SlotRoles.roleWords.Select(SlotRoleTargets.For)]));
}

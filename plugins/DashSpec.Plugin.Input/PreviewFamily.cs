using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Parse;
using DashSpec.Modeling.Parse.Diagram;
using Microsoft.FSharp.Collections;

namespace DashSpec.Plugin.Input;

/// <summary>
/// Payload of the preview family: the diagram kinds whose card the preview shows — the first one of them the
/// report has (<c>pie, donut, doughnut</c> are one diagram to the viewer).
/// </summary>
public sealed record PreviewCardPayload(IReadOnlyList<string> Kinds);

/// <summary>
/// The preview family (plugins/input/input-module): a card that shows a real card of the default report — the first
/// one of the kinds it names — so the viewer sees what a setting does to the report itself.
/// </summary>
public static class PreviewFamily
{
    public const string Id = "preview";
    public const string KindId = "preview";

    public static FamilyKey<PreviewCardPayload> Key { get; } = new(Id);

    /// <summary>Declares the family in the language and its builder in the pipeline; declaring it again is harmless.</summary>
    public static void Declare()
    {
        // kind: the diagram kinds the preview shows — a list in brackets.
        DataFamilyRegistry.declare(new DataFamilyDescriptor(
            Id,
            FSharpList<PropertySchemas.PropertySpec>.Cons(
                new PropertySchemas.PropertySpec("kind", PropertySchemas.PropertyValueType.BracketList),
                FSharpList<PropertySchemas.PropertySpec>.Empty),
            false,
            true));
        DataFamilyBuilders.Declare(Id, BuildAsync);
    }

    private static Task<PreviewCardPayload> BuildAsync(FamilyBuildContext context)
    {
        var card = context.Card;
        var kinds = card.Diagram.Properties.TryGetValue("kind", out var named)
            ? named.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : [];

        if (kinds.Length == 0)
        {
            throw new InvalidOperationException(
                $"Card '{card.Id}' is a preview and needs the kind of diagram it shows: kind = <diagram kind or family>.");
        }

        return Task.FromResult(new PreviewCardPayload(kinds));
    }
}

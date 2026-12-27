using DashSpec.Abstractions.Viewer;
using DashSpec.Composition.Plugins;
using DashSpec.Composition.Plugins.Builtins;
using DashSpec.Execution.Parsing;
using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Parse.Card;
using DashSpec.Modeling.Parse.DataSource;
using DashSpec.Modeling.Parse.Diagram;
using DiagramKindRegistry = DashSpec.Modeling.Parse.Diagram.DiagramKindRegistry;
using Xunit;

namespace DashSpec.Architecture.Tests;

/// <summary>
/// presentation/viewer/local-overrides: a property the core offers to the viewer is one a renderer applies —
/// every declaration changes the effective presentation of every kind it applies to, and every value the viewer can
/// pick is named in the viewer's language.
/// </summary>
public sealed class ViewerDeclarationsAreAppliedTests
{
    private static IReadOnlyList<ViewerPropertyDeclaration> Declarations()
    {
        var registry = new DashSpecContributorRegistry();
        registry.RegisterPlugin(new ViewerPresentationBuiltinPlugin());
        return registry.ViewerProperties;
    }

    private static CardDefinition Card(string kind) => new()
    {
        Id = "c",
        Title = "C",
        Diagram = new DiagramDefinition(kind, new Dictionary<string, string>(), null),
        DataSource = DataSourceDefinitionFactory.Create(DataSourceKind.View, "dbo.t"),
    };

    private static object Effective(CardDefinition card, string family) => family switch
    {
        "chart" => CardChromeResolver.ResolveChartPresentation(card, null),
        "table" => CardChromeResolver.ResolveTablePresentation(card, null),
        "matrix" => MatrixPresentation.FromCard(card, null),
        _ => throw new InvalidOperationException($"family '{family}' has no presentation the viewer could change"),
    };

    private static CardDefinition Viewed(CardDefinition card, Dictionary<string, string> viewerLayer)
    {
        var effective = PresentationResolver.Resolve(card, null, viewerFamily: viewerLayer);
        var block = new DashSpec.Modeling.Parse.Presentation.PresentationBlock(
            null,
            new Dictionary<string, string>(effective.Properties, StringComparer.OrdinalIgnoreCase));
        return card.WithPresentation(Microsoft.FSharp.Core.FSharpOption<DashSpec.Modeling.Parse.Presentation.PresentationBlock>.Some(block));
    }

    private static IEnumerable<string> Candidates(ViewerPropertyDeclaration declaration) => declaration.Input switch
    {
        ViewerInputKind.Number => new[] { declaration.Min!.Value, declaration.Max!.Value, (declaration.Min.Value + declaration.Max.Value) / 2 }
            .Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        _ => declaration.Options,
    };

    private static IEnumerable<(ViewerPropertyDeclaration Declaration, string Kind, string Family)> Applications() =>
        Declarations().SelectMany(declaration => DiagramKindRegistry.knownKinds()
            .Select(kind => (kind, spec: DiagramKindRegistry.tryResolve(kind)))
            .Where(found => found.spec.Item1 && declaration.AppliesToDiagram(found.kind, found.spec.Item2.DataFamily))
            .Select(found => (declaration, found.kind, found.spec.Item2.DataFamily)));

    [Fact]
    public void Core_offers_the_settings_its_renderers_apply()
    {
        var offered = Declarations().ToDictionary(d => d.Name, d => d.AppliesTo.Order(StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);

        Assert.Equal(
            new[]
            {
                "align", "cell_size", "color_scale", "column_filters", "column_size", "density", "frozen_columns", "grid_lines", "grouping",
                "legend", "markers", "orientation", "page_size", "stacked", "tile_density", "visible_rows", "width",
            },
            offered.Keys.Order(StringComparer.Ordinal).ToArray());
        Assert.Equal(["app"], offered["tile_density"]);
        Assert.Equal(["area", "bar", "line"], offered["stacked"]);
        Assert.Equal(["heatmap"], offered["visible_rows"]);
        Assert.Equal(["bar", "histogram"], offered["orientation"]);
        Assert.Equal(["chart"], offered["legend"]);
        Assert.Equal(["line", "scatter"], offered["markers"]);
        Assert.Equal(["heatmap"], offered["color_scale"]);
        Assert.Equal(["heatmap"], offered["cell_size"]);
    }

    [Fact]
    public void Every_declaration_changes_the_effective_presentation_of_each_kind_it_applies_to()
    {
        foreach (var (declaration, kind, family) in Applications())
        {
            var baseline = Effective(Card(kind), family);
            var changed = Candidates(declaration).Any(value =>
            {
                var viewed = Viewed(
                    Card(kind),
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [declaration.Name] = value });
                return !Equals(baseline, Effective(viewed, family));
            });

            Assert.True(changed, $"{kind}.{declaration.Name}: no value the viewer can pick changes what the card draws");
        }
    }

    [Fact]
    public void Every_choice_the_viewer_can_pick_is_named_in_both_languages()
    {
        foreach (var (declaration, kind, family) in Applications().Where(a => a.Declaration.Input == ViewerInputKind.Choice))
        {
            foreach (var value in declaration.Options)
            {
                foreach (var language in new[] { "ru-RU", "en-US" })
                {
                    Assert.True(
                        ViewerPropertyLabels.TryOptionLabel(kind, family, declaration.Name, value, language) is not null,
                        $"no name for {kind}.{declaration.Name} = {value} ({language})");
                }
            }
        }
    }

    [Fact]
    public void Every_setting_is_named_for_each_kind_it_applies_to_in_both_languages()
    {
        foreach (var (declaration, kind, family) in Applications())
        {
            foreach (var language in new[] { "ru-RU", "en-US" })
            {
                Assert.NotEqual(
                    declaration.Name,
                    ViewerPropertyLabels.LabelFor(kind, family, declaration.Name, language));
            }
        }
    }
}

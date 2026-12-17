using DashSpec.Abstractions.Viewer;
using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>dash/presentation/viewer-local-overrides: the layer reaches the card's effective presentation.</summary>
public sealed class ViewerCardOverlayTests
{
    private static readonly IReadOnlyList<ViewerPropertyDeclaration> Declarations =
    [
        ViewerPropertyDeclaration.Integer("visible_rows", 1, 200),
        ViewerPropertyDeclaration.Integer("height", 50, 2000),
    ];

    private static CardDefinition Heatmap(PresentationBlock? presentation = null, Dictionary<string, string>? diagram = null) =>
        CardTestData.Create(
            "peak",
            "Peak",
            new DiagramDefinition("heatmap", diagram ?? new Dictionary<string, string>(), null),
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "dbo.t"),
            BoundFilters: [],
            LocalFilters: [],
            Presentation: presentation);

    private static Dictionary<string, string> Layer(params (string k, string v)[] items) =>
        items.ToDictionary(i => i.k, i => i.v, StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void Viewer_value_beats_the_authored_presentation_block()
    {
        var card = Heatmap(new PresentationBlock(null, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["visible_rows"] = "6" }));

        var effective = ViewerCardOverlay.Apply(card, Layer(("visible_rows", "25")), Declarations);

        Assert.Equal(25, MatrixPresentation.FromCard(effective).VisibleRows);
    }

    [Fact]
    public void Viewer_value_beats_a_diagram_level_authored_value()
    {
        var card = Heatmap(diagram: new Dictionary<string, string> { ["visible_rows"] = "4" });

        var effective = ViewerCardOverlay.Apply(card, Layer(("visible_rows", "30")), Declarations);

        Assert.Equal(30, MatrixPresentation.FromCard(effective).VisibleRows);
    }

    [Fact]
    public void Without_a_layer_the_card_is_returned_unchanged()
    {
        var card = Heatmap();

        Assert.Same(card, ViewerCardOverlay.Apply(card, Layer(), Declarations));
    }

    [Fact]
    public void Rejected_value_leaves_the_authored_one()
    {
        var card = Heatmap(new PresentationBlock(null, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["visible_rows"] = "6" }));

        var effective = ViewerCardOverlay.Apply(card, Layer(("visible_rows", "-3")), Declarations);

        Assert.Equal(6, MatrixPresentation.FromCard(effective).VisibleRows);
    }

    [Fact]
    public void The_preset_reference_and_other_authored_values_survive()
    {
        var card = Heatmap(new PresentationBlock("compact", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["height"] = "300" }));

        var effective = ViewerCardOverlay.Apply(card, Layer(("visible_rows", "9")), Declarations);

        Assert.Equal("compact", effective.Presentation!.Value.UsePreset?.Value);
        Assert.Equal(300, MatrixPresentation.FromCard(effective).HeightPx);
        Assert.Equal(9, MatrixPresentation.FromCard(effective).VisibleRows);
    }

    [Fact]
    public void The_original_card_is_never_modified()
    {
        var card = Heatmap(new PresentationBlock(null, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["visible_rows"] = "6" }));

        _ = ViewerCardOverlay.Apply(card, Layer(("visible_rows", "25")), Declarations);

        Assert.Equal(6, MatrixPresentation.FromCard(card).VisibleRows);
    }

    [Fact]
    public void Data_is_untouched_by_the_layer()
    {
        var card = Heatmap();

        var effective = ViewerCardOverlay.Apply(card, Layer(("visible_rows", "25"), ("bind", "x")), Declarations);

        Assert.Equal(card.DataSource, effective.DataSource);
        Assert.Equal(card.BoundFilters, effective.BoundFilters);
        Assert.Equal(card.Diagram, effective.Diagram);
    }
}

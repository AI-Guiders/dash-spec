using DashSpec.Execution.Parsing;
using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Parse.Card;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>
/// plugins/input/input-module (input.preview-shows-the-kind-view): a preview shows the same report card in its
/// simplified form, with the diagram of the previewed kind — built the way the view switch builds a card.
/// </summary>
public sealed class CardPreviewApplierTests
{
    private static readonly SpecLibrary Library = SpecLibraryLoader.Parse(
    [
        "[diagram.peak_line]",
        "kind = \"line\"",
        "[diagram.peak_heat]",
        "kind = \"heatmap\"",
    ]);

    private static CardDefinition PeakCard() =>
        CardTestData.Create(
            "peak",
            "Peak",
            new DiagramDefinition(string.Empty, new Dictionary<string, string>(), Microsoft.FSharp.Core.FSharpOption<string>.None),
            DataSourceDefinitionFactory.Create(DataSourceKind.View, "dbo.v"),
            [],
            ["host_name"],
            InteriorBoard: LayoutBoardDefinition.FromCardRows([["drill"]]),
            DiagramSlots: new Dictionary<string, CardDiagramSlot>(StringComparer.OrdinalIgnoreCase)
            {
                ["drill"] = new CardDiagramSlot(
                    "drill",
                    new DiagramDefinition("table", new Dictionary<string, string>(), Microsoft.FSharp.Core.FSharpOption<string>.None),
                    DataSourceDefinitionFactory.Create(DataSourceKind.View, "dbo.d"),
                    [],
                    null,
                    null,
                    null,
                    null,
                    [],
                    null),
            },
            ExtensionBlocks:
            [
                new ExtensionBlockNode(
                    "views",
                    new Dictionary<string, string> { ["default"] = "heatmap" },
                    [
                        new ExtensionBlockNode("line", new Dictionary<string, string> { ["diagram"] = "peak_line" }, []),
                        new ExtensionBlockNode("heatmap", new Dictionary<string, string> { ["diagram"] = "peak_heat" }, []),
                    ]),
            ]);

    [Fact]
    public void The_view_of_the_kind_becomes_the_card_and_the_card_is_simplified()
    {
        var preview = CardPreviewApplier.TryApply(PeakCard(), ["line"], activeViewId: "heatmap", Library, []);

        Assert.NotNull(preview);
        Assert.Equal("peak_line", preview!.Diagram.UsePreset?.Value);
        Assert.Equal("line", CardResolver.ResolveKind(preview, Library, []));

        // The same card — and only its diagram.
        Assert.Equal("peak", preview.Id);
        Assert.Equal("Peak", preview.Title);
        Assert.Equal("dbo.v", preview.DataSource.Value);
        Assert.Empty(preview.DiagramSlots);
        Assert.Null(preview.InteriorBoard);
        Assert.Null(preview.DiagramSlotRef?.Value);
        Assert.Empty(preview.ExtensionBlocks);
        Assert.Empty(preview.LocalFilters);
        Assert.Null(preview.ClickBehaviour);
        Assert.Empty(preview.ClickHandlers);
    }

    [Fact]
    public void The_default_view_is_used_when_the_viewer_selected_none()
    {
        var preview = CardPreviewApplier.TryApply(PeakCard(), ["line"], activeViewId: null, Library, []);

        Assert.Equal("peak_line", preview?.Diagram.UsePreset?.Value);
    }

    [Fact]
    public void A_card_whose_own_diagram_is_of_the_kind_is_simplified_as_it_is()
    {
        var card = CardTestData.Create(
            "util",
            "Util",
            new DiagramDefinition("bar", new Dictionary<string, string>(), Microsoft.FSharp.Core.FSharpOption<string>.None),
            DataSourceDefinitionFactory.Create(DataSourceKind.View, "dbo.v"));

        var preview = CardPreviewApplier.TryApply(card, ["BAR"], activeViewId: null, Library, []);

        Assert.NotNull(preview);
        Assert.Equal("bar", preview!.Diagram.Kind);
        Assert.Equal("util", preview.Id);
    }

    [Fact]
    public void A_card_of_another_kind_is_left_alone()
    {
        Assert.Null(CardPreviewApplier.TryApply(PeakCard(), ["table"], activeViewId: null, Library, []));
        Assert.Null(CardPreviewApplier.TryApply(PeakCard(), [], activeViewId: null, Library, []));
    }
}

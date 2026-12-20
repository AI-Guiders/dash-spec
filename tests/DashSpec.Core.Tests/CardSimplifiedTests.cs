using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Core;
using DashSpec.Modeling.Parse.Layout;
using Xunit;

namespace DashSpec.Core.Tests;

public sealed class CardSimplifiedTests
{
    [Fact]
    public void Simplified_keeps_the_diagram_and_drops_everything_around_it()
    {
        var card = CardTestData.Create(
            "peak",
            "Peak",
            new DiagramDefinition("line", new Dictionary<string, string>(), Microsoft.FSharp.Core.FSharpOption<string>.None),
            DashSpec.Execution.Parsing.DataSourceDefinitionFactory.Create(DataSourceKind.View, "dbo.v"),
            BoundFilters: ["period"],
            LocalFilters: ["host_name"],
            LocalFiltersManualApply: true,
            LocalFiltersApplySplitIndex: 1,
            LocalFiltersChromeBoard: LayoutBoardDefinition.FromCardRows([["apply"]]),
            InteriorBoard: LayoutBoardDefinition.FromCardRows([["drill"]]),
            DiagramSlotRef: "drill",
            DiagramSlots: new Dictionary<string, DashSpec.Modeling.Parse.Card.CardDiagramSlot>(StringComparer.OrdinalIgnoreCase),
            ExtensionBlocks: [new ExtensionBlockNode("views", new Dictionary<string, string>(), [])]);

        var simplified = card.Simplified;

        Assert.Equal("peak", simplified.Id);
        Assert.Equal("Peak", simplified.Title);
        Assert.Same(card.Diagram, simplified.Diagram);
        Assert.Equal("dbo.v", simplified.DataSource.Value);
        Assert.Equal(["period"], simplified.BoundFilters);
        Assert.Empty(simplified.LocalFilters);
        Assert.False(simplified.LocalFiltersManualApply);
        Assert.Null(simplified.LocalFiltersApplySplitIndex);
        Assert.Null(simplified.LocalFiltersChromeBoard);
        Assert.Null(simplified.InteriorBoard);
        Assert.Null(simplified.DiagramSlotRef);
        Assert.Empty(simplified.DiagramSlots);
        Assert.Empty(simplified.ExtensionBlocks);
        Assert.Null(simplified.Visibility);
    }

    [Fact]
    public void A_simplified_card_is_planned_as_one_primary_slot_even_when_the_card_never_wired_it()
    {
        var document = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard preview_plan_test
              import types from Fixtures.QueryRowTypes
              connect
                use flow fixture_flow
              end connect
              report
                title = "T"
                card peak as "Peak"
                diagram ref main table
                columns = user_sam
                end table
                data flow
                fixture_src [rows] -> [rows] main
                end data flow
                end card
              end report
            end dashboard
            """);

        var card = document.Cards.Single();
        // The only slot in the document is a named one: nothing ever wired `__diagram__`.
        Assert.DoesNotContain(document.WiringGraph.Nodes.Keys, id => WiringNodeIdModule.value(id) == "__diagram__");
        var simplified = card
            .WithDiagram(new DiagramDefinition("table", new Dictionary<string, string>(), Microsoft.FSharp.Core.FSharpOption<string>.None))
            .Simplified;

        var slots = SlotPlaneBuilder.PlanInterior(document, simplified);

        var slot = Assert.Single(slots);
        Assert.Equal("__diagram__", WiringNodeIdModule.value(slot.Node.Id));
        Assert.Equal(DashSpec.Modeling.Core.WiringNodeKind.Slot, slot.Node.Kind);
        Assert.Equal(LayoutSlotScope.CardInterior, slot.Scope);
        Assert.Equal(document.Layout.Columns, slot.Placement.Wide.Span);
    }
}
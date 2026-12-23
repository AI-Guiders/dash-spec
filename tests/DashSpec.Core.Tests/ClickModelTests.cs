using DashSpec.Modeling.Core;
using Microsoft.FSharp.Core;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>
/// presentation/card-click: the types a click comes from — the surface (the diagram as a whole or a renderer's
/// element), the port of a click edge (<c>click</c>, <c>click.diagram</c>, <c>click.&lt;element&gt;</c> with an
/// optional field) and the origin (card, slot, surface).
/// </summary>
public class ClickModelTests
{
    [Fact]
    public void A_diagram_click_needs_no_set_and_an_element_click_does()
    {
        Assert.False(ClickSurfaceModule.needsSet(ClickSurface.Diagram));
        Assert.True(ClickSurfaceModule.needsSet(ClickSurfaceModule.element("cell")));
        Assert.Equal("diagram", ClickSurfaceModule.word(ClickSurface.Diagram));
        Assert.Equal("category item", ClickSurfaceModule.word(ClickSurfaceModule.element("category item")));
    }

    [Fact]
    public void A_click_port_writes_the_surface_and_its_field()
    {
        Assert.Equal("click", ClickPort.write(null, null));
        Assert.Equal("click.diagram", ClickPort.write(FSharpOption<ClickSurface>.Some(ClickSurface.Diagram), null));
        Assert.Equal(
            "click.cell",
            ClickPort.write(FSharpOption<ClickSurface>.Some(ClickSurfaceModule.element("cell")), null));
        Assert.Equal(
            "click.category_item",
            ClickPort.write(FSharpOption<ClickSurface>.Some(ClickSurfaceModule.element("category item")), null));
        Assert.Equal(
            "click.cell.value",
            ClickPort.write(
                FSharpOption<ClickSurface>.Some(ClickSurfaceModule.element("cell")),
                FSharpOption<string>.Some("value")));
    }

    [Fact]
    public void A_click_port_reads_back_to_the_same_surface_and_field()
    {
        var diagram = OptionModule.ToObj(ClickPort.parse("click.diagram"));
        Assert.NotNull(diagram);
        Assert.Equal(ClickSurface.Diagram, diagram.Item1);
        Assert.Null(OptionModule.ToObj(diagram.Item2));

        var cell = OptionModule.ToObj(ClickPort.parse("click.cell"));
        Assert.NotNull(cell);
        Assert.Equal("cell", ClickSurfaceModule.word(cell.Item1));
        Assert.Null(OptionModule.ToObj(cell.Item2));

        var field = OptionModule.ToObj(ClickPort.parse("click.category_item.value"));
        Assert.NotNull(field);
        Assert.Equal("category_item", ClickSurfaceModule.word(field.Item1));
        Assert.Equal("value", OptionModule.ToObj(field.Item2));
    }

    [Fact]
    public void A_port_that_is_not_a_click_port_is_not_read()
    {
        Assert.Null(OptionModule.ToObj(ClickPort.parse("rows")));
        Assert.Null(OptionModule.ToObj(ClickPort.parse("click.cell.x.y")));
        Assert.Null(OptionModule.ToObj(ClickPort.parse("click.cell.unknown_field")));
    }

    [Fact]
    public void A_click_origin_keeps_its_card_and_slot_whatever_was_clicked()
    {
        var origin = ClickOriginModule.create("total", "__diagram__", ClickSurface.Diagram);
        var withCell = ClickOriginModule.withSurface(origin, ClickSurfaceModule.element("cell"));

        Assert.Equal("total", WiringNodeIdModule.value(withCell.Card));
        Assert.Equal("__diagram__", WiringNodeIdModule.value(withCell.Slot));
        Assert.Equal("cell", ClickSurfaceModule.word(withCell.Surface));
        Assert.Equal(
            "total.__diagram__",
            WiringNodeIdModule.value(ClickOriginModule.slotNodeId(origin.Card, origin.Slot)));
    }
}

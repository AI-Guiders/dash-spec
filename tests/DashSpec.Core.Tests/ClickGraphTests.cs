using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Core;
using DashSpec.Modeling.Parse.Card;
using DashSpec.Modeling.Parse.Document;
using Microsoft.FSharp.Core;
using Xunit;
using DashSpecParseException = DashSpec.Execution.Runtime.DashSpecParseException;

namespace DashSpec.Core.Tests;

/// <summary>
/// presentation/card-click / data/dataflow/report-scope-routing-and-events: a click is an event edge of the wiring
/// graph going out of a slot — written as <c>on &lt;source&gt; click</c> or as the card's <c>action flow</c>
/// (<c>&lt;slot&gt; [click] -&gt; [&lt;payload&gt;] &lt;slot&gt;</c>). The surface says what was clicked: the diagram as a
/// whole (<c>diagram</c>) or a renderer's element (which carries coordinates, so its drill needs a <c>set</c>).
/// </summary>
public class ClickGraphTests
{
    private const string DetailCard = """
        card detail as "Detail"
          view
            diagram number
              value = a
            end number
          end view
          diagram ref detail
            payload users user_table
            payload days day_table
          data flow
            fixture_src [rows] -> [rows] __diagram__
            fixture_src [rows] -> [rows] detail.users
            fixture_src [rows] -> [rows] detail.days
          end data flow
          layout
            [ __diagram__ ]
            [ detail ]
          end layout
        end card
        """;

    /// <summary>The dashboard filter the tests bind from a click, declared the way the sibling click tests declare it.</summary>
    private const string DateFilter = """
        standalone
        defaults
          filter.usage_date.range = -7d..today
        end defaults
        filter usage_date
          bind date
            column = usage_date
          end bind
          show
            label = "Date"
          end show
        end filter
        toolbar usage_date
        end standalone
        """;

    private static DashboardDocument Parse(string clickSection, string detail = DetailCard, string reportHead = "") =>
        DashSpecTestRowTypes.ParseDashboard($$"""
            module section t
              report
              title = "T"
              {{reportHead}}
              card total as "Total"
              {{clickSection}}
              diagram number
              value = a
              end number
              data flow { fixture_src [rows] -> [rows] __diagram__ }
              end card
              {{detail}}
              end report
            end section t
            """);

    /// <summary>The detail card itself as the clicked card (it declares its own switch slot <c>detail</c>).</summary>
    private static DashboardDocument ParseDetail(string clickSection) =>
        DashSpecTestRowTypes.ParseDashboard($$"""
            module section t
              report
              title = "T"
              {{DetailCard.Replace("card detail as \"Detail\"", "card detail as \"Detail\"\n" + clickSection)}}
              end report
            end section t
            """);

    private static CardDefinition Card(DashboardDocument document, string id) =>
        document.Cards.Single(card => string.Equals(card.Id, id, StringComparison.OrdinalIgnoreCase));

    private static DrillTarget? TargetOf(CardClickEffect effect) =>
        OptionModule.ToObj(effect.TryGetDrillTarget);

    private static string? Word(ClickSurface? surface) => surface is null ? null : ClickSurfaceModule.word(surface);

    private static string? SlotOf(CardClickHandler handler) =>
        handler.Slot is { } slot ? WiringNodeIdModule.value(slot.Value) : null;

    [Fact]
    public void Action_flow_diagram_click_drills_into_a_payload_of_another_card_without_a_set()
    {
        var document = Parse("""
              action flow
                __diagram__ [click] -> [users] card.detail.detail
              end action flow
            """);

        var handler = Assert.Single(Card(document, "total").ClickHandlers);
        Assert.Equal("diagram", Word(handler.Surface));
        Assert.Equal("__diagram__", SlotOf(handler));

        var effect = Assert.Single(handler.Effects);
        var target = TargetOf(effect);
        Assert.NotNull(target);
        Assert.Equal("detail", target.SlotId);
        Assert.Equal(FSharpOption<string>.Some("users"), target.PayloadId);
        Assert.Equal(FSharpOption<string>.Some("detail"), target.CardId);
        Assert.Empty(OptionModule.ToObj(effect.TryGetDrillBinds) ?? []);
        Assert.Equal(CardInteractionRefresh.CardInteriorSlots, CardClickRefreshPlanner.Plan([effect]));
    }

    [Fact]
    public void Action_flow_element_click_drill_is_written_as_on_element_click_with_its_set()
    {
        var ex = Assert.Throws<DashSpecParseException>(() =>
            Parse("""
                  action flow
                    __diagram__ [click.cell] -> [users] card.detail.detail
                  end action flow
                """));
        Assert.Contains("write it as 'on <element> click' with its set", ex.Message);
    }

    [Fact]
    public void Action_flow_link_requires_a_click_port()
    {
        var ex = Assert.Throws<DashSpecParseException>(() =>
            Parse("""
                  action flow
                    __diagram__ -> [users] card.detail.detail
                  end action flow
                """));
        Assert.Contains("belongs in data flow, not action flow", ex.Message);
    }

    [Fact]
    public void Action_flow_link_names_a_slot_or_a_filter()
    {
        var ex = Assert.Throws<DashSpecParseException>(() =>
            Parse("""
                  action flow
                    __diagram__ [click] -> ghost
                  end action flow
                """));
        Assert.Contains("names neither a slot nor a filter", ex.Message);
    }

    [Fact]
    public void Action_flow_field_port_sets_a_filter()
    {
        var document = Parse("""
              action flow
                __diagram__ [click.value] -> [value] usage_date
              end action flow
            """, DetailCard, DateFilter);

        var effect = Assert.Single(Card(document, "total").ClickHandlers[0].Effects);
        Assert.Equal("usage_date", effect.TryGetFilterBind?.Value.Item1);
        Assert.Equal("value", effect.TryGetFilterBind?.Value.Item2);
    }

    [Fact]
    public void On_diagram_click_drills_into_another_card_without_a_set()
    {
        var document = Parse("""
              on diagram click
                drill table card.detail.detail.users
              end click
            """);

        var handler = Assert.Single(Card(document, "total").ClickHandlers);
        Assert.Equal("diagram", Word(handler.Surface));
        Assert.Null(SlotOf(handler));

        var target = TargetOf(Assert.Single(handler.Effects));
        Assert.NotNull(target);
        Assert.Equal(FSharpOption<string>.Some("detail"), target.CardId);
        Assert.Equal("detail", target.SlotId);
        Assert.Equal(FSharpOption<string>.Some("users"), target.PayloadId);
    }

    [Fact]
    public void On_diagram_click_drills_into_own_payload_without_a_set()
    {
        var document = ParseDetail("""
              on diagram click
                drill table detail.days
              end click
            """);

        var detail = Card(document, "detail");
        var handler = Assert.Single(detail.ClickHandlers);
        Assert.Equal("diagram", Word(handler.Surface));
        Assert.Null(SlotOf(handler));

        var target = TargetOf(Assert.Single(handler.Effects));
        Assert.NotNull(target);
        Assert.Null(OptionModule.ToObj(target.CardId));
        Assert.Equal("detail", target.SlotId);
        Assert.Equal(FSharpOption<string>.Some("days"), target.PayloadId);
    }

    [Fact]
    public void The_target_card_knows_the_slot_another_card_drills_into()
    {
        var document = Parse("""
              action flow
                __diagram__ [click] -> [users] card.detail.detail
              end action flow
            """);
        var detail = Card(document, "detail");
        var total = Card(document, "total");

        // Alone the detail card declares no click: only the whole dashboard shows what fills its slot.
        Assert.False(CardDrillSlotTargets.Resolve(detail).IsTarget("detail"));

        var targets = CardDrillSlotTargets.Resolve(document, detail);
        Assert.True(targets.IsTarget("detail"));
        Assert.Equal(new[] { "diagram" }, targets.SurfacesOf("detail").Select(Word));
        Assert.False(CardDrillSlotTargets.Resolve(document, total).IsTarget("detail"));
    }

    [Fact]
    public void A_slot_of_the_clicked_card_is_not_a_target_of_another_card()
    {
        var document = ParseDetail("""
              on diagram click
                drill table detail.users
              end click
            """);

        // detail fills its own slot; any other card has no target `detail`.
        Assert.True(CardDrillSlotTargets.Resolve(document, Card(document, "detail")).IsTarget("detail"));
        var detailTargets = CardDrillSlotTargets.Resolve(Card(document, "detail"));
        Assert.True(detailTargets.IsTarget("detail"));
        Assert.Equal(new[] { "diagram" }, detailTargets.SurfacesOf("detail").Select(Word));
    }

    [Fact]
    public void A_card_whose_only_diagram_is_a_switch_slot_needs_no_separate_diagram()
    {
        // A drill card (presentation/card-interior/switch-slot-payloads): its whole content is one switch slot —
        // the card must not need a dummy diagram beside it.
        var document = DashSpecTestRowTypes.ParseDashboard("""
            module section t
              report
              title = "T"
              card drill as "Drill"
                diagram ref detail
                  payload util_max util_table
                data flow
                  fixture_src [rows] -> [rows] detail.util_max
                end data flow
              end card
              end report
            end section t
            """);

        var card = Assert.Single(document.Cards);
        var slot = Assert.Single(card.DiagramSlots.Values);
        Assert.Equal("detail", slot.SlotRef);
        Assert.Equal("util_max", Assert.Single(slot.Payloads).Name);
    }

    [Fact]
    public void A_click_is_an_event_edge_from_the_clicked_slot_to_the_slot_it_opens()
    {
        var document = Parse("""
              action flow
                __diagram__ [click] -> [users] card.detail.detail
              end action flow
            """);
        var graph = DocumentWiringGraphBuilder.build(document);

        var edge = Assert.Single(
            graph.Edges,
            e => e.Kind == WiringEdgeKind.Event
                 && WiringNodeIdModule.value(e.From) == "total.__diagram__"
                 && WiringNodeIdModule.value(e.To) == "detail.detail");

        Assert.Equal("click.diagram", PortNameModule.value(edge.FromPort!.Value));
        Assert.Equal("users", PortNameModule.value(edge.ToPort!.Value));
        Assert.Empty(WiringGraphModule.validate(graph));
    }

    [Fact]
    public void An_on_element_click_lowers_its_binds_and_its_drill_to_event_edges()
    {
        var document = Parse("""
              on cell click
                drill table card.detail.detail.users
                set usage_date from value
              end click
            """, DetailCard, DateFilter);
        var graph = DocumentWiringGraphBuilder.build(document);

        var drill = Assert.Single(
            graph.Edges,
            e => e.Kind == WiringEdgeKind.Event
                 && WiringNodeIdModule.value(e.From) == "total.__diagram__"
                 && WiringNodeIdModule.value(e.To) == "detail.detail");
        Assert.Equal("click.cell", PortNameModule.value(drill.FromPort!.Value));
        Assert.Equal("users", PortNameModule.value(drill.ToPort!.Value));

        var bind = Assert.Single(
            graph.Edges,
            e => e.Kind == WiringEdgeKind.Event
                 && WiringNodeIdModule.value(e.From) == "total.__diagram__"
                 && WiringNodeIdModule.value(e.To) == "usage_date");
        Assert.Equal("click.cell.value", PortNameModule.value(bind.FromPort!.Value));
    }

    [Fact]
    public void A_reaction_on_the_slot_answers_before_the_card_reaction()
    {
        var document = Parse("""
              on diagram click
                drill table card.detail.detail.users
              end click
              action flow
                __diagram__ [click] -> [days] card.detail.detail
              end action flow
            """);

        var card = Card(document, "total");
        var origin = ClickOriginModule.create("total", "__diagram__", ClickSurface.Diagram);

        // The slot's own reaction comes first.
        var resolved = OptionModule.ToObj(CardClickResolution.resolve(card.ClickHandlers, null, origin));
        Assert.NotNull(resolved);
        var effect = Assert.Single(resolved!);
        Assert.Equal(FSharpOption<string>.Some("days"), TargetOf(effect)!.PayloadId);

        // Another slot of the same card falls through to the card reaction.
        var onCard = ClickOriginModule.create("total", "elsewhere", ClickSurface.Diagram);
        var fromCard = OptionModule.ToObj(CardClickResolution.resolve(card.ClickHandlers, null, onCard));
        Assert.NotNull(fromCard);
        Assert.Equal(FSharpOption<string>.Some("users"), TargetOf(Assert.Single(fromCard!))!.PayloadId);

        // A surface nothing answers yields no reaction (no generic `on click` here).
        var cell = ClickOriginModule.create("total", "__diagram__", ClickSurfaceModule.element("cell"));
        Assert.Null(OptionModule.ToObj(CardClickResolution.resolve(card.ClickHandlers, null, cell)));
    }
}

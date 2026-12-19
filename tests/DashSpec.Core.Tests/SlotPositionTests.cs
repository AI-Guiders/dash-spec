using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Parse.Layout;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>presentation/layout/slot-position-by-viewer: the side a role slot stands on, from the author's board.</summary>
public sealed class SlotPositionTests
{
    private static LayoutBoardDefinition Board(params string[][] rows) =>
        LayoutBoardDefinition.FromCardRows([.. rows.Select(r => (IReadOnlyList<string>)r)]);

    private static string[][] Rows(LayoutBoardDefinition board) =>
        [.. board.Rows.Select(r => r.ToArray())];

    private static LayoutBoardDefinition Move(LayoutBoardDefinition board, SlotSide side) =>
        SlotPosition.Apply(board, primary: "heatmap", slot: "drill", side);

    [Fact]
    public void Right_puts_the_slot_after_the_primary_in_its_row_and_keeps_its_weight()
    {
        var board = Board(["filter"], ["drill:1", "heatmap:3"]);

        Assert.Equal([["filter"], ["heatmap:3", "drill:1"]], Rows(Move(board, SlotSide.Right)));
    }

    [Fact]
    public void Left_puts_the_slot_before_the_primary()
    {
        var board = Board(["heatmap:3", "drill:1"]);

        Assert.Equal([["drill:1", "heatmap:3"]], Rows(Move(board, SlotSide.Left)));
    }

    [Fact]
    public void Top_and_bottom_give_the_slot_a_row_of_its_own_across_the_width()
    {
        var board = Board(["filter"], ["heatmap:3", "drill:1"]);

        Assert.Equal([["filter"], ["drill"], ["heatmap:3"]], Rows(Move(board, SlotSide.Top)));
        Assert.Equal([["filter"], ["heatmap:3"], ["drill"]], Rows(Move(board, SlotSide.Bottom)));
    }

    [Fact]
    public void A_row_left_empty_by_the_move_is_dropped()
    {
        var board = Board(["heatmap"], ["drill"]);

        Assert.Equal([["heatmap", "drill"]], Rows(Move(board, SlotSide.Right)));
    }

    [Fact]
    public void Every_side_makes_a_different_board()
    {
        var board = Board(["heatmap:3", "drill:1"]);

        var all = new[] { SlotSide.Left, SlotSide.Right, SlotSide.Top, SlotSide.Bottom }
            .Select(side => string.Join("|", Rows(Move(board, side)).Select(r => string.Join(",", r))))
            .ToArray();

        Assert.Equal(4, all.Distinct().Count());
    }

    [Fact]
    public void The_primary_may_be_named_diagram_or_through_the_primary_alias()
    {
        var byAlias = SlotPosition.Apply(Board(["drill:1", "@primary:3"]), primary: "heatmap", slot: "drill", SlotSide.Right);
        var byWord = SlotPosition.Apply(Board(["drill:1", "diagram:3"]), primary: "diagram", slot: "drill", SlotSide.Right);

        Assert.Equal([["@primary:3", "drill:1"]], Rows(byAlias));
        Assert.Equal([["diagram:3", "drill:1"]], Rows(byWord));
    }

    [Fact]
    public void A_board_without_the_slot_or_the_primary_is_returned_as_it_is()
    {
        var board = Board(["heatmap:3", "other:1"]);

        Assert.Same(board, SlotPosition.Apply(board, "heatmap", "drill", SlotSide.Left));
        var withoutPrimary = Board(["drill"], ["x"]);
        Assert.Same(withoutPrimary, SlotPosition.Apply(withoutPrimary, "heatmap", "drill", SlotSide.Left));
    }

    private const string TwoSlotCard = """
        module section demo
        import roles from DashSpec.Std
          report
          title = "demo"
          card peak as "Peak"
          diagram heatmap
          x = a
          y = value
          value = c
          end heatmap
          diagram ref drill cell_table
          data flow
          fixture_src [rows] -> [rows] __diagram__
          fixture_src [rows] -> [rows] drill
          end data flow
          layout
            [ diagram:3 drill:1 ]
          end layout
          end card
          end report
        end section
        """;

    [Fact]
    public void A_viewer_side_for_a_role_moves_the_slots_that_carry_that_role()
    {
        var card = DashSpecTestRowTypes.ParseDashboard(TwoSlotCard).Cards[0];

        var moved = SlotPositionPlanner.Reseat(card, role => role == "drill" ? SlotSide.Bottom : null);

        Assert.NotNull(moved);
        var rows = moved!.InteriorBoard!.Value.Rows.Select(r => string.Join(",", r)).ToArray();
        Assert.Equal(["diagram:3", "drill"], rows);
    }

    [Fact]
    public void Nothing_to_move_gives_no_new_card()
    {
        var card = DashSpecTestRowTypes.ParseDashboard(TwoSlotCard).Cards[0];

        Assert.Null(SlotPositionPlanner.Reseat(card, _ => null));
        Assert.Null(SlotPositionPlanner.Reseat(card, role => role == "detail" ? SlotSide.Left : null));
    }
    [Fact]
    public void The_sides_are_read_from_words()
    {
        Assert.Equal(SlotSide.Left, SlotPosition.ParseSide("left"));
        Assert.Equal(SlotSide.Bottom, SlotPosition.ParseSide(" Bottom "));
        Assert.Null(SlotPosition.ParseSide("middle"));
        Assert.Null(SlotPosition.ParseSide(null));
    }
}

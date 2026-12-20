using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Parse.Layout;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>
/// presentation/layout/form-field-slots: two-column table row slots (| Label | Control |) and list row slots,
/// planned on the 12-track grid with contiguous row numbering in every viewport class.
/// </summary>
public sealed class FormRowSlotPlanTests
{
    [Fact]
    public void Table_shape_splits_row_into_label_and_control_on_wide_and_mid_and_stacks_on_narrow()
    {
        var rows = FormRowSlotPlan.Plan([false, false], tableShape: true);

        Assert.Equal(2, rows.Count);

        var first = rows[0];
        var firstLabel = Assert.IsType<PlacementVariants>(first.LabelPlacement);
        Assert.Null(first.RejectedPlacement);

        Assert.Equal((1, 1, 5), (firstLabel.Wide.Row, firstLabel.Wide.Col, firstLabel.Wide.Span));
        Assert.Equal((1, 1, 5), (firstLabel.Mid.Row, firstLabel.Mid.Col, firstLabel.Mid.Span));
        Assert.Equal((1, 1, 1), (firstLabel.Narrow.Row, firstLabel.Narrow.Col, firstLabel.Narrow.Span));

        Assert.Equal((1, 6, 7), (first.ControlPlacement.Wide.Row, first.ControlPlacement.Wide.Col, first.ControlPlacement.Wide.Span));
        Assert.Equal((1, 6, 7), (first.ControlPlacement.Mid.Row, first.ControlPlacement.Mid.Col, first.ControlPlacement.Mid.Span));
        Assert.Equal((2, 1, 1), (first.ControlPlacement.Narrow.Row, first.ControlPlacement.Narrow.Col, first.ControlPlacement.Narrow.Span));

        var second = rows[1];
        var secondLabel = Assert.IsType<PlacementVariants>(second.LabelPlacement);
        Assert.Equal(2, secondLabel.Wide.Row);
        Assert.Equal(2, second.ControlPlacement.Wide.Row);
        Assert.Equal(3, secondLabel.Narrow.Row);
        Assert.Equal(4, second.ControlPlacement.Narrow.Row);
    }

    [Fact]
    public void Rejected_message_takes_a_full_width_row_without_skipping_row_numbers()
    {
        var rows = FormRowSlotPlan.Plan([true, false], tableShape: true);

        Assert.Equal(2, rows.Count);
        var rejected = Assert.IsType<PlacementVariants>(rows[0].RejectedPlacement);

        Assert.Equal((2, 1, 12), (rejected.Wide.Row, rejected.Wide.Col, rejected.Wide.Span));
        Assert.Equal((2, 1, 12), (rejected.Mid.Row, rejected.Mid.Col, rejected.Mid.Span));
        Assert.Equal((3, 1, 1), (rejected.Narrow.Row, rejected.Narrow.Col, rejected.Narrow.Span));

        // Next field continues right after the rejected row — no empty grid rows in any class.
        var secondLabel = Assert.IsType<PlacementVariants>(rows[1].LabelPlacement);
        Assert.Equal(3, secondLabel.Wide.Row);
        Assert.Equal(3, rows[1].ControlPlacement.Wide.Row);
        Assert.Equal(4, secondLabel.Narrow.Row);
        Assert.Equal(5, rows[1].ControlPlacement.Narrow.Row);
    }

    [Fact]
    public void List_shape_places_captioned_control_across_the_full_row()
    {
        var rows = FormRowSlotPlan.Plan([true, false], tableShape: false);

        Assert.Equal(2, rows.Count);
        Assert.Null(rows[0].LabelPlacement);
        Assert.Equal((1, 1, 12), (rows[0].ControlPlacement.Wide.Row, rows[0].ControlPlacement.Wide.Col, rows[0].ControlPlacement.Wide.Span));
        Assert.Equal((1, 1, 1), (rows[0].ControlPlacement.Narrow.Row, rows[0].ControlPlacement.Narrow.Col, rows[0].ControlPlacement.Narrow.Span));

        var rejected = Assert.IsType<PlacementVariants>(rows[0].RejectedPlacement);
        Assert.Equal((2, 1, 12), (rejected.Wide.Row, rejected.Wide.Col, rejected.Wide.Span));
        Assert.Equal((2, 1, 1), (rejected.Narrow.Row, rejected.Narrow.Col, rejected.Narrow.Span));

        Assert.Equal(3, rows[1].ControlPlacement.Wide.Row);
        Assert.Equal(3, rows[1].ControlPlacement.Narrow.Row);
    }

    [Fact]
    public void Form_grid_style_emits_twelve_fluid_tracks_for_wide_and_mid_and_one_for_narrow()
    {
        var css = PlacementGridCss.FormGridStyle();

        Assert.Contains("--tracks:repeat(12, minmax(0,1fr));", css);
        Assert.Contains("--tracks-mid:repeat(12, minmax(0,1fr));", css);
        Assert.Contains("--tracks-narrow:repeat(1, minmax(0,1fr));", css);
    }

    [Fact]
    public void Weighted_section_board_resolves_card_tokens_in_slot_plane()
    {
        var document = DashSpecTestRowTypes.ParseDashboard("""
            module dashboard weighted_tab_test
              import types from Fixtures.QueryRowTypes
              connect
                use flow fixture_flow
              end connect
              report
                title = "T"
                section s1
                  cards
                    left_card
                    right_card
                  end cards
                  layout
                    [ left_card:5 right_card:7 ]
                    mid
                      [ left_card ]
                      [ right_card ]
                    end mid
                  end layout
                end section
                card left_card as "Left"
                  diagram table
                    columns = user_sam
                  end table
                  data flow { fixture_src [rows] -> [rows] __diagram__ }
                end card
                card right_card as "Right"
                  diagram table
                    columns = user_sam
                  end table
                  data flow { fixture_src [rows] -> [rows] __diagram__ }
                end card
              end report
            end dashboard
            """);

        var plane = SlotPlaneBuilder.Build(document);
        var route = new BoardRoute { TabId = Microsoft.FSharp.Core.FSharpOption<string>.Some("s1"), PageId = null };
        var slots = plane.Boards[route];

        Assert.Equal(2, slots.Count);
        Assert.Equal(5, slots[0].Placement.Wide.Span);
        Assert.Equal(7, slots[1].Placement.Wide.Span);
        Assert.Equal(6, slots[0].Placement.Mid.Span);
        Assert.Equal(6, slots[1].Placement.Mid.Span);
    }
}
